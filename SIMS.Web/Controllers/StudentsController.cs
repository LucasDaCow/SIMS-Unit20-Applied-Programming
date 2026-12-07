using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SIMS.Infrastructure.Data;
using System.Reflection;
using System.Text.Json;

namespace SIMS.Web.Controllers
{
    public class StudentCourseProgressDto
    {
        public int ClassId { get; set; }
        public string ClassName { get; set; } = "";
        public string CourseCode { get; set; } = "";
        public string CourseName { get; set; } = "";
        public string LecturerEmail { get; set; } = "";
        public bool HasJoinedLms { get; set; }
        public double AbsencePercent { get; set; }
        public decimal? TotalScore { get; set; }
    }

    public class StudentFullProfileVm
    {
        public int StudentId { get; set; }
        public string StudentCode { get; set; } = "";
        public string FullName { get; set; } = "";
        public string DateOfBirth { get; set; } = "2006-01-01";
        public string Gender { get; set; } = "Male";
        public string Email { get; set; } = "";
        public string Phone { get; set; } = "";
        public string Major { get; set; } = "Software Engineering";
        public string IntakeCohort { get; set; } = "K1";
        public string FixedClassName { get; set; } = "";
        public int IntakeYear { get; set; } = 2026;
        public string EnrolledSemester { get; set; } = "Fall 2026";
        public int CurrentSemester { get; set; } = 1;
        public string AcademicStatus { get; set; } = "Active";
        public bool IsSuspended { get; set; }
        public string CeremonyNote { get; set; } = "";
        public List<StudentCourseProgressDto> CurrentCourses { get; set; } = new();
    }

    [Authorize(Roles = "Admin,Staff")]
    public class StudentsController : Controller
    {
        private readonly AppDbContext _context;
        private readonly IWebHostEnvironment _env;
        private readonly string _accountFilePath;
        private readonly string _academicStorePath;

        public StudentsController(AppDbContext context, IWebHostEnvironment env)
        {
            _context = context;
            _env = env;
            _accountFilePath = Path.Combine(env.ContentRootPath, "portal_accounts_v3.json");
            _academicStorePath = Path.Combine(env.ContentRootPath, "academic_records.json");
        }

        private static string GetStringProp(object? obj, params string[] names)
        {
            if (obj == null) return "";
            foreach (var name in names)
            {
                var p = obj.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
                if (p != null)
                {
                    var val = p.GetValue(obj)?.ToString();
                    if (!string.IsNullOrEmpty(val)) return val;
                }
            }
            return "";
        }

        private AcademicRecordStore LoadRecordStore()
        {
            if (System.IO.File.Exists(_academicStorePath))
            {
                var json = System.IO.File.ReadAllText(_academicStorePath);
                return JsonSerializer.Deserialize<AcademicRecordStore>(json) ?? new AcademicRecordStore();
            }
            return new AcademicRecordStore();
        }

        private async Task<List<StudentFullProfileVm>> BuildAllStudentProfilesAsync()
        {
            var students = await _context.Students.OrderBy(s => s.StudentCode).ToListAsync();
            var enrollments = await _context.Enrollments
                .Include(e => e.Class)
                .ThenInclude(c => c.Course)
                .ToListAsync();

            var meta = AcademicMetaStore.Load(_env);
            var recordStore = LoadRecordStore();
            var realTimeSem = AcademicMetaStore.GetRealTimeSemester(DateTime.Now);
            bool metaChanged = false;
            var list = new List<StudentFullProfileVm>();

            foreach (var s in students)
            {
                if (!meta.Students.TryGetValue(s.StudentId, out var sm))
                {
                    string cohortFromDb = !string.IsNullOrWhiteSpace(s.ApplicationCode) && s.ApplicationCode.StartsWith("K", StringComparison.OrdinalIgnoreCase)
                        ? s.ApplicationCode.Trim().ToUpper()
                        : "K1";

                    sm = new StudentExtendedMeta
                    {
                        StudentId = s.StudentId,
                        Major = AcademicMetaStore.FourMajors[s.StudentId % AcademicMetaStore.FourMajors.Length],
                        IntakeCohort = cohortFromDb,
                        IntakeYear = realTimeSem.Year,
                        EnrolledSemester = realTimeSem.SemesterName,
                        CurrentSemester = 1,
                        AcademicStatus = "Active"
                    };
                    meta.Students[s.StudentId] = sm;
                    metaChanged = true;
                }

                var stuEnrollments = enrollments.Where(e => e.StudentId == s.StudentId && e.Class != null).ToList();
                var courseList = new List<StudentCourseProgressDto>();

                foreach (var e in stuEnrollments)
                {
                    int cId = e.ClassId ?? 0;
                    meta.Classes.TryGetValue(cId, out var cm);
                    string recKey = $"{cId}_{s.StudentId}";
                    recordStore.StudentRecords.TryGetValue(recKey, out var rec);

                    courseList.Add(new StudentCourseProgressDto
                    {
                        ClassId = cId,
                        ClassName = GetStringProp(e.Class, "ClassName", "ClassCode", "Name"),
                        CourseCode = GetStringProp(e.Class?.Course, "CourseCode", "Code"),
                        CourseName = GetStringProp(e.Class?.Course, "CourseName", "Name", "Title"),
                        LecturerEmail = !string.IsNullOrEmpty(GetStringProp(e.Class, "LecturerEmail"))
                            ? GetStringProp(e.Class, "LecturerEmail")
                            : (cm?.LecturerEmail ?? "giangvien@btec.edu.vn"),
                        HasJoinedLms = true,
                        AbsencePercent = rec?.AbsencePercentage ?? 0.0,
                        TotalScore = rec?.TotalScore
                    });
                }

                list.Add(new StudentFullProfileVm
                {
                    StudentId = s.StudentId,
                    StudentCode = s.StudentCode,
                    FullName = s.FullName,
                    DateOfBirth = s.DateOfBirth?.ToString("yyyy-MM-dd") ?? "2006-01-01",
                    Gender = s.Gender ?? "Male",
                    Email = s.AdmissionEmail ?? $"{s.StudentCode.ToLower()}@unicore.edu.vn",
                    Phone = sm.Phone ?? "",
                    Major = sm.Major ?? AcademicMetaStore.FourMajors[0],
                    IntakeCohort = sm.IntakeCohort ?? "K1",
                    FixedClassName = sm.FixedClassName ?? "",
                    IntakeYear = sm.IntakeYear > 0 ? sm.IntakeYear : realTimeSem.Year,
                    EnrolledSemester = !string.IsNullOrEmpty(sm.EnrolledSemester) ? sm.EnrolledSemester : realTimeSem.SemesterName,
                    CurrentSemester = sm.CurrentSemester > 0 ? sm.CurrentSemester : 1,
                    AcademicStatus = sm.AcademicStatus ?? "Active",
                    IsSuspended = sm.IsSuspended,
                    CeremonyNote = sm.CeremonyNote ?? "",
                    CurrentCourses = courseList
                });
            }

            if (metaChanged) AcademicMetaStore.Save(_env, meta);
            return list;
        }

        [HttpGet]
        public async Task<IActionResult> Index(string cohortFilter = "All")
        {
            var allProfiles = await BuildAllStudentProfilesAsync();
            ViewBag.PendingGradCount = allProfiles.Count(p => p.CurrentSemester >= 6 || p.AcademicStatus == "Graduated");
            ViewBag.CohortFilter = cohortFilter;

            if (cohortFilter != "All")
            {
                allProfiles = allProfiles
                    .Where(p => string.Equals(p.IntakeCohort, cohortFilter, StringComparison.OrdinalIgnoreCase))
                    .ToList();
            }

            return View(allProfiles);
        }

        [HttpPost]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> SaveStudent(
            int studentId, string? studentCode, string fullName, string? dateOfBirth,
            string? gender, string? admissionEmail, string? phone,
            string major, string intakeCohort, string enrolledSemester, int currentSemester)
        {
            if (string.IsNullOrWhiteSpace(fullName))
            {
                TempData["StudentError"] = "Student Full Name is required.";
                return RedirectToAction("Index");
            }

            intakeCohort = string.IsNullOrWhiteSpace(intakeCohort) ? "K1" : intakeCohort.Trim().ToUpper();
            Student? student = studentId > 0 ? await _context.Students.FindAsync(studentId) : null;
            bool isNew = false;

            var existingCodes = await _context.Students
                .Where(s => s.StudentId != studentId)
                .Select(s => s.StudentCode)
                .ToListAsync();

            if (student == null)
            {
                studentCode = AcademicMetaStore.GenerateNextSequentialStudentCode(intakeCohort, existingCodes);
                student = new Student();
                isNew = true;
            }
            else
            {
                if (!AcademicMetaStore.IsValidCohortSequentialCode(student.StudentCode, intakeCohort))
                {
                    studentCode = AcademicMetaStore.GenerateNextSequentialStudentCode(intakeCohort, existingCodes);
                }
                else
                {
                    studentCode = student.StudentCode;
                }
            }

            fullName = fullName.Trim();
            admissionEmail = string.IsNullOrWhiteSpace(admissionEmail)
                ? $"{studentCode.ToLower()}@unicore.edu.vn"
                : admissionEmail.Trim().ToLower();

            DateOnly? parsedDob = null;
            if (!string.IsNullOrWhiteSpace(dateOfBirth) && DateOnly.TryParse(dateOfBirth, out DateOnly dob))
                parsedDob = dob;

            student.StudentCode = studentCode;
            student.FullName = fullName;
            student.DateOfBirth = parsedDob;
            student.Gender = gender ?? "Male";
            student.AdmissionEmail = admissionEmail;
            student.ApplicationCode = intakeCohort;

            if (isNew) _context.Students.Add(student);
            await _context.SaveChangesAsync();

            var realTimeSem = AcademicMetaStore.GetRealTimeSemester(DateTime.Now);
            var meta = AcademicMetaStore.Load(_env);
            meta.Students.TryGetValue(student.StudentId, out var oldMeta);

            meta.Students[student.StudentId] = new StudentExtendedMeta
            {
                StudentId = student.StudentId,
                Major = string.IsNullOrEmpty(major) ? AcademicMetaStore.FourMajors[0] : major,
                IntakeCohort = intakeCohort,
                FixedClassName = oldMeta?.FixedClassName ?? "",
                IntakeYear = realTimeSem.Year,
                EnrolledSemester = string.IsNullOrEmpty(enrolledSemester) ? realTimeSem.SemesterName : enrolledSemester,
                CurrentSemester = currentSemester > 0 ? currentSemester : 1,
                Phone = phone ?? "",
                AcademicStatus = oldMeta?.AcademicStatus ?? "Active",
                IsSuspended = oldMeta?.IsSuspended ?? false,
                CeremonyNote = oldMeta?.CeremonyNote ?? ""
            };
            AcademicMetaStore.Save(_env, meta);

            var accounts = AuthController.LoadAccountsFromDisk(_accountFilePath);
            var existingAccount = accounts.FirstOrDefault(a =>
                a.StudentId == student.StudentId ||
                a.Email.Equals(admissionEmail, StringComparison.OrdinalIgnoreCase));

            if (existingAccount == null)
            {
                string rndPass = $"Student@{Random.Shared.Next(1000, 9999)}";
                accounts.Add(new PortalAccount
                {
                    Email = admissionEmail,
                    Username = studentCode,
                    StudentCode = studentCode,
                    FullName = fullName,
                    Role = "Student",
                    StudentId = student.StudentId,
                    Password = rndPass,
                    InitialRandomPassword = rndPass,
                    HasChangedPassword = false,
                    IsSuspended = false
                });
                AuthController.SaveAccountsToDisk(_accountFilePath, accounts);
            }
            else
            {
                existingAccount.StudentCode = studentCode;
                existingAccount.Username = studentCode;
                existingAccount.FullName = fullName;
                AuthController.SaveAccountsToDisk(_accountFilePath, accounts);
            }

            TempData["StudentSuccess"] = isNew
                ? $"Added student '{studentCode} - {fullName}'."
                : $"Updated profile for '{studentCode} - {fullName}'.";

            return RedirectToAction("Index");
        }

        [HttpPost]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> ToggleSuspendStudent(int studentId)
        {
            var student = await _context.Students.FindAsync(studentId);
            if (student != null)
            {
                var meta = AcademicMetaStore.Load(_env);
                if (!meta.Students.TryGetValue(studentId, out var sm))
                {
                    sm = new StudentExtendedMeta { StudentId = studentId };
                    meta.Students[studentId] = sm;
                }

                sm.IsSuspended = !sm.IsSuspended;
                sm.AcademicStatus = sm.IsSuspended ? "Suspended" : "Active";
                AcademicMetaStore.Save(_env, meta);

                var accounts = AuthController.LoadAccountsFromDisk(_accountFilePath);
                var acc = accounts.FirstOrDefault(a =>
                    a.StudentId == studentId ||
                    (!string.IsNullOrEmpty(student.AdmissionEmail) && a.Email.Equals(student.AdmissionEmail, StringComparison.OrdinalIgnoreCase)));

                if (acc != null)
                {
                    acc.IsSuspended = sm.IsSuspended;
                    AuthController.SaveAccountsToDisk(_accountFilePath, accounts);
                }

                TempData["StudentSuccess"] = $"Updated status for '{student.StudentCode} - {student.FullName}'.";
            }

            return RedirectToAction("Index");
        }

        [HttpGet]
        public async Task<IActionResult> GraduationQueue()
        {
            var allProfiles = await BuildAllStudentProfilesAsync();
            var gradQueue = allProfiles
                .Where(p => p.CurrentSemester >= 6 || string.Equals(p.AcademicStatus, "Graduated", StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (!gradQueue.Any())
            {
                gradQueue = allProfiles.Take(10).ToList();
            }

            return View(gradQueue);
        }

        [HttpPost]
        [Authorize(Roles = "Admin")]
        public IActionResult ApproveGraduation(int studentId, string? ceremonyNote)
        {
            var meta = AcademicMetaStore.Load(_env);
            if (!meta.Students.TryGetValue(studentId, out var sm))
            {
                sm = new StudentExtendedMeta { StudentId = studentId };
                meta.Students[studentId] = sm;
            }

            sm.AcademicStatus = "Graduated";
            sm.CurrentSemester = 6;
            sm.CeremonyNote = ceremonyNote?.Trim() ?? "Approved for Graduation Ceremony";
            AcademicMetaStore.Save(_env, meta);

            TempData["StudentSuccess"] = "Approved graduation status and updated ceremony note.";
            return RedirectToAction("GraduationQueue");
        }
    }
}