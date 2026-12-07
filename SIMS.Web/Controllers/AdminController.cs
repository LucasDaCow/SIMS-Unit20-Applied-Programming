using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SIMS.Infrastructure.Data;
using System.Text;

namespace SIMS.Web.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AdminController : Controller
    {
        private readonly AppDbContext _context;
        private readonly IWebHostEnvironment _environment;
        private readonly string _accountFilePath;

        public AdminController(AppDbContext context, IWebHostEnvironment environment)
        {
            _context = context;
            _environment = environment;
            _accountFilePath = Path.Combine(environment.ContentRootPath, "portal_accounts_v3.json");
        }

        private string GetPortalLoginUrl()
        {
            string? tunnelEnvironmentUrl = Environment.GetEnvironmentVariable("VS_TUNNEL_URL");
            if (!string.IsNullOrWhiteSpace(tunnelEnvironmentUrl))
                return $"{tunnelEnvironmentUrl.TrimEnd('/')}/Auth/Login";

            string forwardedHost = Request.Headers["X-Forwarded-Host"].FirstOrDefault() ?? "";
            if (!string.IsNullOrWhiteSpace(forwardedHost) && !forwardedHost.Contains("localhost", StringComparison.OrdinalIgnoreCase))
            {
                string forwardedScheme = Request.Headers["X-Forwarded-Proto"].FirstOrDefault() ?? "https";
                return $"{forwardedScheme}://{forwardedHost.TrimEnd('/')}/Auth/Login";
            }

            string currentHost = Request.Host.Host;
            if (!currentHost.Equals("localhost", StringComparison.OrdinalIgnoreCase) &&
                !currentHost.Equals("127.0.0.1", StringComparison.OrdinalIgnoreCase))
            {
                return $"{Request.Scheme}://{Request.Host}/Auth/Login";
            }

            return "https://3shnm2nt-5127.asse.devtunnels.ms/Auth/Login";
        }

        private string GenerateRandomPassword(string prefix = "Access")
        {
            return $"{prefix}@{Random.Shared.Next(1000, 9999)}";
        }

        private string ResolveMajorName(string? importedMajor, string fallbackMajor)
        {
            if (string.IsNullOrWhiteSpace(importedMajor)) return fallbackMajor;
            string value = importedMajor.Trim();

            foreach (var major in AcademicMetaStore.FourMajors)
            {
                if (major.Contains(value, StringComparison.OrdinalIgnoreCase) ||
                    value.Contains(major.Split(' ')[0], StringComparison.OrdinalIgnoreCase))
                {
                    return major;
                }
            }
            return fallbackMajor;
        }

        private async Task NormalizeAllStudentCodesAndFixedClassesAsync(AcademicMetaContainer metadata, List<PortalAccount> accounts)
        {
            var students = await _context.Students.OrderBy(s => s.StudentId).ToListAsync();
            var validStudentIds = students.Select(s => s.StudentId).ToHashSet();
            var validEmails = students
                .Where(s => !string.IsNullOrWhiteSpace(s.AdmissionEmail))
                .Select(s => s.AdmissionEmail!.Trim().ToLower())
                .ToHashSet();

            bool metaChanged = false;
            bool accountsChanged = false;

            int removedOrphans = accounts.RemoveAll(a =>
                a.Role == "Student" &&
                (!a.StudentId.HasValue || !validStudentIds.Contains(a.StudentId.Value)) &&
                !validEmails.Contains((a.Email ?? "").Trim().ToLower()));

            if (removedOrphans > 0) accountsChanged = true;

            foreach (var student in students)
            {
                if (!metadata.Students.TryGetValue(student.StudentId, out var sm))
                {
                    string detectedCohort = "K1";
                    if (!string.IsNullOrWhiteSpace(student.ApplicationCode) &&
                        student.ApplicationCode.Trim().StartsWith("K", StringComparison.OrdinalIgnoreCase))
                    {
                        detectedCohort = student.ApplicationCode.Trim().ToUpper();
                    }

                    sm = new StudentExtendedMeta
                    {
                        StudentId = student.StudentId,
                        IntakeCohort = detectedCohort,
                        Major = AcademicMetaStore.FourMajors[0],
                        AcademicStatus = "Active"
                    };
                    metadata.Students[student.StudentId] = sm;
                    metaChanged = true;
                }
            }

            // Assign sequential StudentCode by Cohort and automatic Fixed Class (e.g., K1-SE-01) by Cohort + Major (35 students per fixed class)
            var targetCodesByStudentId = new Dictionary<int, (string TargetCode, string Cohort)>();
            var studentsByCohort = students
                .GroupBy(s => metadata.Students[s.StudentId].IntakeCohort.ToUpper())
                .OrderBy(g => g.Key);

            foreach (var cohortGroup in studentsByCohort)
            {
                string cohort = cohortGroup.Key;
                string prefix = AcademicMetaStore.GetCohortCodePrefix(cohort);
                int sequence = 1;

                foreach (var student in cohortGroup.OrderBy(s => s.StudentId))
                {
                    string expectedCode = $"{prefix}{sequence:D5}";
                    sequence++;
                    targetCodesByStudentId[student.StudentId] = (expectedCode, cohort);
                }

                // Group by Major within Cohort to assign FixedClassName (K1-SE-01, K1-SE-02...)
               
            }

            var studentsNeedingCodeChange = students
                .Where(s =>
                {
                    var target = targetCodesByStudentId[s.StudentId];
                    return !string.Equals(s.StudentCode, target.TargetCode, StringComparison.OrdinalIgnoreCase) ||
                           !string.Equals(s.ApplicationCode, target.Cohort, StringComparison.OrdinalIgnoreCase) ||
                           string.IsNullOrWhiteSpace(s.AdmissionEmail);
                })
                .ToList();

            if (studentsNeedingCodeChange.Any())
            {
                foreach (var student in studentsNeedingCodeChange)
                {
                    student.StudentCode = $"TMP{student.StudentId:D4}";
                }
                await _context.SaveChangesAsync();

                foreach (var student in studentsNeedingCodeChange)
                {
                    var target = targetCodesByStudentId[student.StudentId];
                    student.StudentCode = target.TargetCode;
                    student.ApplicationCode = target.Cohort;

                    if (string.IsNullOrWhiteSpace(student.AdmissionEmail))
                    {
                        student.AdmissionEmail = $"{target.TargetCode.ToLower()}@unicore.edu.vn";
                    }
                }
                await _context.SaveChangesAsync();
            }

            foreach (var student in students)
            {
                string finalCode = student.StudentCode;
                string email = (student.AdmissionEmail ?? $"{finalCode.ToLower()}@unicore.edu.vn").Trim().ToLower();

                var linkedAccount = accounts.FirstOrDefault(a =>
                    a.Role == "Student" &&
                    (a.StudentId == student.StudentId ||
                     string.Equals(a.Email, email, StringComparison.OrdinalIgnoreCase)));

                if (linkedAccount == null)
                {
                    string randomPassword = GenerateRandomPassword("Student");
                    accounts.Add(new PortalAccount
                    {
                        Email = email,
                        Username = finalCode,
                        StudentCode = finalCode,
                        FullName = student.FullName,
                        Role = "Student",
                        StudentId = student.StudentId,
                        Password = randomPassword,
                        InitialRandomPassword = randomPassword,
                        HasChangedPassword = false,
                        IsSuspended = metadata.Students[student.StudentId].IsSuspended
                    });
                    accountsChanged = true;
                }
                else
                {
                    if (linkedAccount.StudentId != student.StudentId ||
                        linkedAccount.StudentCode != finalCode ||
                        linkedAccount.Username != finalCode ||
                        linkedAccount.FullName != student.FullName)
                    {
                        linkedAccount.StudentId = student.StudentId;
                        linkedAccount.StudentCode = finalCode;
                        linkedAccount.Username = finalCode;
                        linkedAccount.FullName = student.FullName;
                        accountsChanged = true;
                    }
                }
            }

            if (metaChanged || studentsNeedingCodeChange.Any())
            {
                AcademicMetaStore.Save(_environment, metadata);
            }
            if (accountsChanged)
            {
                AuthController.SaveAccountsToDisk(_accountFilePath, accounts);
            }
        }

        [HttpGet]
        public async Task<IActionResult> Dashboard()
        {
            var accounts = AuthController.LoadAccountsFromDisk(_accountFilePath);
            var metadata = AcademicMetaStore.Load(_environment);

            if (metadata.NextBatchCohortNumber < 1)
                metadata.NextBatchCohortNumber = 1;

            await NormalizeAllStudentCodesAndFixedClassesAsync(metadata, accounts);

            string nextNewCohort = $"K{metadata.NextBatchCohortNumber}";
            int currentActiveNumber = metadata.NextBatchCohortNumber > 1 ? metadata.NextBatchCohortNumber - 1 : 1;
            string currentSupplementaryCohort = $"K{currentActiveNumber}";

            ViewBag.TotalStudents = await _context.Students.CountAsync();
            ViewBag.TotalCourses = await _context.Courses.CountAsync();
            ViewBag.TotalClasses = await _context.Classes.CountAsync();
            ViewBag.ActiveTermDuration = metadata.ActiveTermDuration;

            ViewBag.NextNewCohort = nextNewCohort;
            ViewBag.NextBatchNumber = metadata.NextBatchCohortNumber;
            ViewBag.CurrentSupplementaryCohort = currentSupplementaryCohort;

            ViewBag.SenderEmailAddress = metadata.SenderEmailAddress;
            ViewBag.HasSenderPassword = !string.IsNullOrWhiteSpace(metadata.SenderApplicationPassword);
            ViewBag.PortalLoginUrl = GetPortalLoginUrl();
            ViewBag.StudentMetaDict = metadata.Students;

            ViewBag.AllAccounts = accounts
                .OrderBy(a => a.Role == "Admin" ? 0 : 1)
                .ThenBy(a => a.Role)
                .ThenBy(a => a.StudentCode)
                .ThenBy(a => a.FullName)
                .ToList();

            return View();
        }

        [HttpPost]
        public IActionResult SaveEmailConfiguration(string senderEmailAddress, string senderApplicationPassword)
        {
            var metadata = AcademicMetaStore.Load(_environment);
            metadata.SenderEmailAddress = (senderEmailAddress ?? "").Trim();
            if (!string.IsNullOrWhiteSpace(senderApplicationPassword))
                metadata.SenderApplicationPassword = senderApplicationPassword.Trim();

            AcademicMetaStore.Save(_environment, metadata);
            TempData["AdminSuccess"] = "Saved email settings.";
            return RedirectToAction("Dashboard");
        }

        [HttpPost]
        public IActionResult SetNextCohort(int nextCohortNumber)
        {
            var metadata = AcademicMetaStore.Load(_environment);
            metadata.NextBatchCohortNumber = Math.Clamp(nextCohortNumber, 1, 8);
            AcademicMetaStore.Save(_environment, metadata);
            TempData["AdminSuccess"] = $"Next cohort set to K{metadata.NextBatchCohortNumber}.";
            return RedirectToAction("Dashboard");
        }

        [HttpPost]
        public IActionResult UpdateTermDuration(string termDuration)
        {
            var metadata = AcademicMetaStore.Load(_environment);
            metadata.ActiveTermDuration = termDuration;
            AcademicMetaStore.Save(_environment, metadata);
            TempData["AdminSuccess"] = "Updated semester duration.";
            return RedirectToAction("Dashboard");
        }

        [HttpGet]
        public IActionResult StaffProfiles()
        {
            var accounts = AuthController.LoadAccountsFromDisk(_accountFilePath)
                .Where(a => a.Role == "Lecturer" || a.Role == "Staff" || a.Role == "Admin")
                .ToList();

            var metadata = AcademicMetaStore.Load(_environment);
            bool changed = false;
            var staffList = new List<StaffProfileDto>();

            int index = 0;
            foreach (var account in accounts)
            {
                string key = account.Email.ToLower();
                if (!metadata.StaffProfiles.TryGetValue(key, out var staffProfile))
                {
                    staffProfile = new StaffProfileDto
                    {
                        Email = account.Email,
                        StaffCode = account.Role == "Lecturer" ? $"LECTURER-{101 + index}" : (account.Role == "Staff" ? $"OFFICER-{201 + index}" : "ADMIN-001"),
                        FullName = account.FullName,
                        Role = account.Role,
                        MajorOrDept = account.Role == "Lecturer"
                            ? AcademicMetaStore.FourMajors[index % 4]
                            : (account.Role == "Staff" ? "Student Services Department" : "Academic Administration"),
                        AcademicDegree = account.Role == "Lecturer" ? "Master of Science" : "Bachelor of Management",
                        Phone = $"0905 {234000 + index}",
                        OfficeRoom = account.Role == "Lecturer" ? $"Room B{201 + index}" : "Desk 1",
                        Bio = $"Official {account.Role}.",
                        IsSuspended = account.IsSuspended
                    };
                    metadata.StaffProfiles[key] = staffProfile;
                    changed = true;
                }
                else
                {
                    staffProfile.FullName = account.FullName;
                    staffProfile.Role = account.Role;
                    staffProfile.IsSuspended = account.IsSuspended;
                }
                staffList.Add(staffProfile);
                index++;
            }

            if (changed) AcademicMetaStore.Save(_environment, metadata);
            return View(staffList);
        }

        [HttpPost]
        public async Task<IActionResult> SaveStaffProfile(string email, string staffCode, string fullName, string role, string majorOrDept, string academicDegree, string phone, string officeRoom, string bio)
        {
            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(fullName))
            {
                TempData["StaffError"] = "Email and Full Name are required.";
                return RedirectToAction("StaffProfiles");
            }

            email = email.Trim().ToLower();
            fullName = fullName.Trim();

            var accounts = AuthController.LoadAccountsFromDisk(_accountFilePath);
            var account = accounts.FirstOrDefault(a => a.Email.ToLower() == email);

            var metadata = AcademicMetaStore.Load(_environment);
            metadata.StaffProfiles[email] = new StaffProfileDto
            {
                Email = email,
                StaffCode = string.IsNullOrWhiteSpace(staffCode) ? $"STAFF-{Random.Shared.Next(100, 999)}" : staffCode.Trim().ToUpper(),
                FullName = fullName,
                Role = role,
                MajorOrDept = majorOrDept,
                AcademicDegree = academicDegree ?? "Master Degree",
                Phone = phone ?? "",
                OfficeRoom = officeRoom ?? "Room A201",
                Bio = bio ?? "",
                IsSuspended = account?.IsSuspended ?? false
            };

            if (account == null)
            {
                string randomPassword = GenerateRandomPassword(role == "Lecturer" ? "Faculty" : "Officer");
                string username = email.Split('@')[0];

                accounts.Add(new PortalAccount
                {
                    Email = email,
                    Username = username,
                    FullName = fullName,
                    Role = role,
                    Password = randomPassword,
                    InitialRandomPassword = randomPassword,
                    HasChangedPassword = false,
                    IsSuspended = false
                });
                AuthController.SaveAccountsToDisk(_accountFilePath, accounts);

                await AcademicMetaStore.SendWelcomeCredentialEmailAsync(metadata, email, fullName, role, username, randomPassword, GetPortalLoginUrl(), majorOrDept);
                AcademicMetaStore.Save(_environment, metadata);
                TempData["StaffSuccess"] = $"Created {role} '{fullName}' and dispatched login email.";
            }
            else
            {
                account.FullName = fullName;
                account.Role = role;
                AuthController.SaveAccountsToDisk(_accountFilePath, accounts);
                AcademicMetaStore.Save(_environment, metadata);
                TempData["StaffSuccess"] = $"Updated '{fullName}'.";
            }

            return RedirectToAction("StaffProfiles");
        }

        [HttpPost]
        public async Task<IActionResult> ProvisionUserAccount(string email, string fullName, string role, string cohort = "K1", string major = "Software Engineering", string fixedClassName = "")
        {
            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(fullName))
            {
                TempData["AdminError"] = "Email and Full Name are required.";
                return RedirectToAction("Dashboard");
            }

            email = email.Trim().ToLower();
            fullName = fullName.Trim();
            string randomPassword = GenerateRandomPassword(role == "Student" ? "Student" : (role == "Lecturer" ? "Faculty" : "Officer"));

            var accounts = AuthController.LoadAccountsFromDisk(_accountFilePath);
            var existingAccount = accounts.FirstOrDefault(a => a.Email.ToLower() == email);
            var metadata = AcademicMetaStore.Load(_environment);

            int? linkedStudentId = null;
            string finalStudentCode = "";
            string assignedFixedClass = "";
            var realTimeSemester = AcademicMetaStore.GetRealTimeSemester(DateTime.Now);

            if (role == "Student")
            {
                var databaseStudent = await _context.Students.FirstOrDefaultAsync(s =>
                    s.AdmissionEmail != null && s.AdmissionEmail.ToLower() == email);

                int countInCohortMajor = metadata.Students.Values.Count(s =>
                    string.Equals(s.IntakeCohort, cohort, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(s.Major, major, StringComparison.OrdinalIgnoreCase));

                int classIndex = (countInCohortMajor / AcademicMetaStore.DefaultFixedClassCapacity) + 1;
                assignedFixedClass = string.IsNullOrWhiteSpace(fixedClassName)
                    ? AcademicMetaStore.BuildFixedClassName(cohort, major, classIndex)
                    : fixedClassName.Trim().ToUpper();

                if (databaseStudent == null)
                {
                    var existingCodes = await _context.Students.Select(s => s.StudentCode).ToListAsync();
                    finalStudentCode = AcademicMetaStore.GenerateNextSequentialStudentCode(cohort, existingCodes);

                    databaseStudent = new Student
                    {
                        StudentCode = finalStudentCode,
                        FullName = fullName,
                        Gender = "Male",
                        AdmissionEmail = email,
                        ApplicationCode = cohort,
                        IsVerified = false
                    };
                    _context.Students.Add(databaseStudent);
                    await _context.SaveChangesAsync();

                    metadata.Students[databaseStudent.StudentId] = new StudentExtendedMeta
                    {
                        StudentId = databaseStudent.StudentId,
                        Major = major,
                        IntakeCohort = cohort,
                        FixedClassName = "",
                        IntakeYear = realTimeSemester.Year,
                        IsSupplementary = true,
                        EnrolledSemester = realTimeSemester.SemesterName,
                        CurrentSemester = 1,
                        AcademicStatus = "Active",
                        IsSuspended = false
                    };
                }
                else
                {
                    finalStudentCode = databaseStudent.StudentCode;
                }

                linkedStudentId = databaseStudent.StudentId;
            }
            else
            {
                metadata.StaffProfiles[email] = new StaffProfileDto
                {
                    Email = email,
                    StaffCode = role == "Lecturer" ? $"LECTURER-{Random.Shared.Next(100, 999)}" : $"OFFICER-{Random.Shared.Next(100, 999)}",
                    FullName = fullName,
                    Role = role,
                    MajorOrDept = role == "Lecturer" ? major : "Student Services Department",
                    AcademicDegree = role == "Lecturer" ? "Master of Science" : "Bachelor of Management",
                    OfficeRoom = role == "Lecturer" ? "Room B202" : "Desk 1"
                };
            }

            string username = role == "Student" && !string.IsNullOrEmpty(finalStudentCode)
                ? finalStudentCode
                : email.Split('@')[0];

            if (existingAccount != null)
            {
                existingAccount.FullName = fullName;
                existingAccount.Role = role;
                existingAccount.StudentCode = finalStudentCode;
                existingAccount.Username = username;
                existingAccount.StudentId = linkedStudentId ?? existingAccount.StudentId;
                existingAccount.Password = randomPassword;
                existingAccount.InitialRandomPassword = randomPassword;
                existingAccount.HasChangedPassword = false;
            }
            else
            {
                accounts.Add(new PortalAccount
                {
                    Email = email,
                    Username = username,
                    FullName = fullName,
                    Role = role,
                    StudentCode = finalStudentCode,
                    StudentId = linkedStudentId,
                    Password = randomPassword,
                    InitialRandomPassword = randomPassword,
                    HasChangedPassword = false,
                    IsSuspended = false
                });
            }

            AuthController.SaveAccountsToDisk(_accountFilePath, accounts);

            string assignmentDetail = role == "Student"
                ? $"Code: {finalStudentCode} • Fixed Class: {assignedFixedClass} • {major}"
                : (role == "Lecturer" ? major : "Student Services");

            await AcademicMetaStore.SendWelcomeCredentialEmailAsync(metadata, email, fullName, role, username, randomPassword, GetPortalLoginUrl(), assignmentDetail);
            AcademicMetaStore.Save(_environment, metadata);

            TempData["AdminSuccess"] = role == "Student"
                ? $"Added student '{fullName}' ({finalStudentCode}) into Fixed Class '{assignedFixedClass}' and sent login email."
                : $"Added {role} '{fullName}' and sent login email.";
            return RedirectToAction("Dashboard");
        }

        [HttpPost]
        public async Task<IActionResult> ImportAdmissionCsv(
            IFormFile csvFile,
            string submitAction = "NewCohort",
            string majorAssignMode = "FromFile",
            string systemDefaultMajor = "Software Engineering")
        {
            if (csvFile == null || csvFile.Length == 0)
            {
                TempData["AdminError"] = "Please select a valid CSV file.";
                return RedirectToAction("Dashboard");
            }

            var metadata = AcademicMetaStore.Load(_environment);
            if (metadata.NextBatchCohortNumber < 1)
                metadata.NextBatchCohortNumber = 1;

            bool isSupplementary = submitAction == "Supplementary";
            int currentActiveNumber = metadata.NextBatchCohortNumber > 1 ? metadata.NextBatchCohortNumber - 1 : 1;
            string targetCohort = isSupplementary
                ? $"K{currentActiveNumber}"
                : $"K{metadata.NextBatchCohortNumber}";

            int importedCount = 0;
            string firstGeneratedCode = "";
            string lastGeneratedCode = "";

            var existingStudents = await _context.Students.ToListAsync();
            var existingCodes = existingStudents.Select(s => s.StudentCode).ToList();
            var accounts = AuthController.LoadAccountsFromDisk(_accountFilePath);
            var realTimeSemester = AcademicMetaStore.GetRealTimeSemester(DateTime.Now);
            string loginPageUrl = GetPortalLoginUrl();

            using (var reader = new StreamReader(csvFile.OpenReadStream(), Encoding.UTF8))
            {
                bool isFirstLine = true;
                while (!reader.EndOfStream)
                {
                    var line = await reader.ReadLineAsync();
                    if (string.IsNullOrWhiteSpace(line)) continue;

                    if (isFirstLine && (line.Contains("FullName", StringComparison.OrdinalIgnoreCase) || line.Contains("StudentCode", StringComparison.OrdinalIgnoreCase)))
                    {
                        isFirstLine = false;
                        continue;
                    }
                    isFirstLine = false;

                    var columns = line.Split(',');
                    if (columns.Length < 2) continue;

                    string fullName;
                    string dateOfBirthColumn = "";
                    string gender = "Male";
                    string admissionEmail = "";
                    string fileMajorColumn = "";

                    bool firstColumnHasDateInCol2 = columns.Length >= 3 && DateOnly.TryParse(columns[2].Trim(), out _);
                    if (firstColumnHasDateInCol2)
                    {
                        fullName = columns[1].Trim();
                        dateOfBirthColumn = columns[2].Trim();
                        if (columns.Length >= 4) gender = columns[3].Trim();
                        if (columns.Length >= 5) admissionEmail = columns[4].Trim().ToLower();
                        if (columns.Length >= 6) fileMajorColumn = columns[5].Trim();
                    }
                    else
                    {
                        fullName = columns[0].Trim();
                        if (columns.Length >= 2) dateOfBirthColumn = columns[1].Trim();
                        if (columns.Length >= 3) gender = columns[2].Trim();
                        if (columns.Length >= 4) admissionEmail = columns[3].Trim().ToLower();
                        if (columns.Length >= 5) fileMajorColumn = columns[4].Trim();
                    }

                    if (string.IsNullOrEmpty(fullName)) continue;

                    string studentCode = AcademicMetaStore.GenerateNextSequentialStudentCode(targetCohort, existingCodes);
                    if (string.IsNullOrEmpty(admissionEmail))
                        admissionEmail = $"{studentCode.ToLower()}@unicore.edu.vn";

                    if (existingStudents.Any(s => s.AdmissionEmail != null && s.AdmissionEmail.Equals(admissionEmail, StringComparison.OrdinalIgnoreCase)))
                        continue;

                    existingCodes.Add(studentCode);
                    if (string.IsNullOrEmpty(firstGeneratedCode)) firstGeneratedCode = studentCode;
                    lastGeneratedCode = studentCode;

                    DateOnly? dateOfBirth = null;
                    if (DateOnly.TryParse(dateOfBirthColumn, out DateOnly parsedDate))
                        dateOfBirth = parsedDate;

                    string assignedMajor = majorAssignMode == "SystemSelected"
                        ? systemDefaultMajor
                        : ResolveMajorName(fileMajorColumn, systemDefaultMajor);

                    int countInCohortMajor = metadata.Students.Values.Count(s =>
                        string.Equals(s.IntakeCohort, targetCohort, StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(s.Major, assignedMajor, StringComparison.OrdinalIgnoreCase));

                    int fixedClassIndex = (countInCohortMajor / AcademicMetaStore.DefaultFixedClassCapacity) + 1;
                    string assignedFixedClass = AcademicMetaStore.BuildFixedClassName(targetCohort, assignedMajor, fixedClassIndex);

                    var newStudent = new Student
                    {
                        StudentCode = studentCode,
                        FullName = fullName,
                        DateOfBirth = dateOfBirth,
                        Gender = gender,
                        AdmissionEmail = admissionEmail,
                        ApplicationCode = targetCohort,
                        IsVerified = false
                    };
                    _context.Students.Add(newStudent);
                    await _context.SaveChangesAsync();
                    existingStudents.Add(newStudent);
                    importedCount++;

                    metadata.Students[newStudent.StudentId] = new StudentExtendedMeta
                    {
                        StudentId = newStudent.StudentId,
                        Major = assignedMajor,
                        IntakeCohort = targetCohort,
                        FixedClassName = assignedFixedClass,
                        IntakeYear = realTimeSemester.Year,
                        IsSupplementary = isSupplementary,
                        EnrolledSemester = realTimeSemester.SemesterName,
                        CurrentSemester = 1,
                        AcademicStatus = "Active",
                        IsSuspended = false
                    };

                    if (!accounts.Any(a => a.Email.Equals(admissionEmail, StringComparison.OrdinalIgnoreCase)))
                    {
                        string randomPassword = GenerateRandomPassword("Student");
                        accounts.Add(new PortalAccount
                        {
                            Email = admissionEmail,
                            Username = studentCode,
                            StudentCode = studentCode,
                            FullName = fullName,
                            Role = "Student",
                            StudentId = newStudent.StudentId,
                            Password = randomPassword,
                            InitialRandomPassword = randomPassword,
                            HasChangedPassword = false,
                            IsSuspended = false
                        });

                        await AcademicMetaStore.SendWelcomeCredentialEmailAsync(
                            metadata,
                            admissionEmail,
                            fullName,
                            "Student",
                            studentCode,
                            randomPassword,
                            loginPageUrl,
                            $"Code: {studentCode} • Fixed Class: {assignedFixedClass} • {assignedMajor}");
                    }
                }
            }

            if (!isSupplementary && importedCount > 0)
                metadata.NextBatchCohortNumber++;

            AcademicMetaStore.Save(_environment, metadata);
            AuthController.SaveAccountsToDisk(_accountFilePath, accounts);

            if (importedCount == 0)
            {
                TempData["AdminError"] = "No new students imported (all emails already exist).";
                return RedirectToAction("Dashboard");
            }

            TempData["AdminSuccess"] = $"Imported {importedCount} students ({firstGeneratedCode} to {lastGeneratedCode}) into Cohort {targetCohort}, assigned Fixed Classes automatically, and sent login emails.";
            return RedirectToAction("Dashboard");
        }

        [HttpPost]
        public IActionResult ToggleSuspendAccount(string email, string returnAction = "Dashboard")
        {
            var accounts = AuthController.LoadAccountsFromDisk(_accountFilePath);
            var account = accounts.FirstOrDefault(a => a.Email.Equals(email, StringComparison.OrdinalIgnoreCase));

            if (account != null && account.Role != "Admin")
            {
                account.IsSuspended = !account.IsSuspended;
                AuthController.SaveAccountsToDisk(_accountFilePath, accounts);

                var metadata = AcademicMetaStore.Load(_environment);
                if (account.StudentId.HasValue && metadata.Students.TryGetValue(account.StudentId.Value, out var studentMeta))
                {
                    studentMeta.IsSuspended = account.IsSuspended;
                    studentMeta.AcademicStatus = account.IsSuspended ? "Suspended" : "Active";
                }
                if (metadata.StaffProfiles.TryGetValue(email.ToLower(), out var staffMeta))
                {
                    staffMeta.IsSuspended = account.IsSuspended;
                }
                AcademicMetaStore.Save(_environment, metadata);

                TempData["AdminSuccess"] = $"Updated status for '{account.FullName}'.";
            }

            return RedirectToAction(returnAction);
        }

        [HttpPost]
        public async Task<IActionResult> ClearAllStudentDataForCleanStart()
        {
            var allEnrollments = await _context.Enrollments.ToListAsync();
            if (allEnrollments.Any())
            {
                _context.Enrollments.RemoveRange(allEnrollments);
                await _context.SaveChangesAsync();
            }

            var allStudents = await _context.Students.ToListAsync();
            if (allStudents.Any())
            {
                _context.Students.RemoveRange(allStudents);
                await _context.SaveChangesAsync();
            }

            var accounts = AuthController.LoadAccountsFromDisk(_accountFilePath);
            accounts.RemoveAll(a => a.Role == "Student");
            AuthController.SaveAccountsToDisk(_accountFilePath, accounts);

            var metadata = AcademicMetaStore.Load(_environment);
            metadata.Students.Clear();
            metadata.NextBatchCohortNumber = 1;
            AcademicMetaStore.Save(_environment, metadata);

            TempData["AdminSuccess"] = "Reset all students and set Cohort counter to K1.";
            return RedirectToAction("Dashboard");
        }
    }
}