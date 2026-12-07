using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SIMS.Infrastructure.Data;
using System.Reflection;

namespace SIMS.Web.Controllers
{
    public class ClassStudentProfileMini
    {
        public int StudentId { get; set; }
        public string StudentCode { get; set; } = "";
        public string FullName { get; set; } = "";
        public string Email { get; set; } = "";
        public string IntakeCohort { get; set; } = "";
        public string Major { get; set; } = "";
        public bool HasJoinedLms { get; set; }
    }

    public class ClassViewModel
    {
        public int ClassId { get; set; }
        public string ClassName { get; set; } = "";
        public string Major { get; set; } = "Software Engineering";
        public int CourseId { get; set; }
        public string CourseCode { get; set; } = "";
        public string CourseName { get; set; } = "";
        public int SemesterId { get; set; }
        public string SemesterName { get; set; } = "";
        public string LecturerEmail { get; set; } = "";
        public StaffProfileDto LecturerProfile { get; set; } = new();
        public string JoinCode { get; set; } = "";
        public string RoomNumber { get; set; } = "Room 001";
        public string TimeSlot { get; set; } = "Slot 1 (07:15 - 09:15)";
        public string DayPattern { get; set; } = "Monday, Wednesday, Friday";
        public string StartDate { get; set; } = "2026-09-07";
        public string ScheduleInfo { get; set; } = "";
        public string GradeLockDate { get; set; } = "2026-12-20";
        public List<ClassStudentProfileMini> JoinedStudents { get; set; } = new();
        public List<ClassStudentProfileMini> NotJoinedStudents { get; set; } = new();
    }

    [Authorize(Roles = "Admin")]
    public class ClassesController : Controller
    {
        private readonly AppDbContext _context;
        private readonly IWebHostEnvironment _environment; // No change here
        private readonly string _accountFilePath; // No change here

        public ClassesController(AppDbContext context, IWebHostEnvironment environment)
        {
            _context = context;
            _environment = environment; // Ensure this assignment remains unchanged
            _accountFilePath = Path.Combine(environment.ContentRootPath, "portal_accounts_v3.json");
        }

        private static string GetStringProperty(object? target, params string[] names)
        {
            if (target == null) return "";
            foreach (var name in names)
            {
                var property = target.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
                if (property != null)
                {
                    var value = property.GetValue(target)?.ToString();
                    if (!string.IsNullOrEmpty(value)) return value;
                }
            }
            return "";
        }

        private static int GetIntegerProperty(object? target, int defaultValue, params string[] names)
        {
            if (target == null) return defaultValue;
            foreach (var name in names)
            {
                var property = target.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
                if (property != null && property.GetValue(target) != null && int.TryParse(property.GetValue(target)!.ToString(), out int parsedValue))
                    return parsedValue;
            }
            return defaultValue;
        }

        private static void SetProperty(object target, object? value, params string[] names)
        {
            foreach (var name in names)
            {
                var property = target.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
                if (property != null && property.CanWrite)
                {
                    try
                    {
                        var targetType = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
                        if (targetType == typeof(DateOnly) && value is string str && DateOnly.TryParse(str, out DateOnly parsedDate))
                        {
                            property.SetValue(target, parsedDate);
                            return;
                        }
                        if (targetType == typeof(DateTime) && value is string dtStr && DateTime.TryParse(dtStr, out DateTime parsedDateTime))
                        {
                            property.SetValue(target, parsedDateTime);
                            return;
                        }
                        var converted = value == null ? null : Convert.ChangeType(value, targetType);
                        property.SetValue(target, converted);
                        return;
                    }
                    catch { }
                }
            }
        }

        private async Task EnsureSemestersExistAsync()
        {
            if (!await _context.Semesters.AnyAsync())
            {
                var semester = new Semester();
                SetProperty(semester, "Fall 2026", "SemesterName", "Name", "SemesterCode", "Code");
                SetProperty(semester, "FA26", "SemesterCode", "Code");
                SetProperty(semester, "2026-09-01", "StartDate");
                SetProperty(semester, "2026-12-31", "EndDate");
                _context.Semesters.Add(semester);
                await _context.SaveChangesAsync();
            }
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            await EnsureSemestersExistAsync();

            var classes = await _context.Classes
                .Include(c => c.Course)
                .Include(c => c.Semester)
                .ToListAsync();

            var enrollments = await _context.Enrollments
                .Include(e => e.Student)
                .ToListAsync();

            var metadata = AcademicMetaStore.Load(_environment);
            var accounts = AuthController.LoadAccountsFromDisk(_accountFilePath);
            bool metadataChanged = false;
            var classList = new List<ClassViewModel>();

            foreach (var item in classes)
            {
                int classId = GetIntegerProperty(item, 0, "ClassId", "Id");
                int courseId = GetIntegerProperty(item, 0, "CourseId");

                if (!metadata.Classes.TryGetValue(classId, out var classMeta))
                {
                    classMeta = new ClassExtendedMeta
                    {
                        ClassId = classId,
                        RoomNumber = AcademicMetaStore.TwentyRooms[(classId > 0 ? classId - 1 : 0) % 20],
                        TimeSlot = AcademicMetaStore.FiveTimeSlots[(classId > 0 ? classId - 1 : 0) % 5],
                        DayPattern = AcademicMetaStore.WeeklyDayPatterns[(classId > 0 ? classId - 1 : 0) % 2],
                        StartDate = "2026-09-07"
                    };
                    classMeta.ScheduleInfo = $"{classMeta.DayPattern} | {classMeta.TimeSlot} | {classMeta.RoomNumber}";
                    metadata.Classes[classId] = classMeta;
                    metadataChanged = true;
                }

                metadata.Courses.TryGetValue(courseId, out var courseMeta);

                string major = !string.IsNullOrEmpty(classMeta.Major) ? classMeta.Major : (courseMeta?.Major ?? AcademicMetaStore.FourMajors[0]);
                string lecturerEmail = (GetStringProperty(item, "LecturerEmail", "Lecturer") != "" ? GetStringProperty(item, "LecturerEmail", "Lecturer") : classMeta.LecturerEmail) ?? "giangvien@btec.edu.vn";
                lecturerEmail = lecturerEmail.ToLower();

                if (!metadata.StaffProfiles.TryGetValue(lecturerEmail, out var lecturerProfile))
                {
                    var account = accounts.FirstOrDefault(a => a.Email.ToLower() == lecturerEmail);
                    lecturerProfile = new StaffProfileDto
                    {
                        Email = lecturerEmail,
                        StaffCode = "LECTURER-101",
                        FullName = account?.FullName ?? $"Lecturer ({lecturerEmail})",
                        Role = "Lecturer",
                        MajorOrDept = major,
                        AcademicDegree = "Master of Science",
                        OfficeRoom = "Faculty Room B201",
                        Phone = "0905 234 567"
                    };
                }

                var classEnrollments = enrollments.Where(e => (e.ClassId ?? 0) == classId && e.Student != null).ToList();
                var joinedList = new List<ClassStudentProfileMini>();
                var notJoinedList = new List<ClassStudentProfileMini>();

                foreach (var enrollment in classEnrollments)
                {
                    var student = enrollment.Student!;
                    metadata.Students.TryGetValue(student.StudentId, out var studentMeta);
                    bool isJoined = classMeta.JoinedStudentIds.Contains(student.StudentId);

                    var miniProfile = new ClassStudentProfileMini
                    {
                        StudentId = student.StudentId,
                        StudentCode = student.StudentCode,
                        FullName = student.FullName,
                        Email = student.AdmissionEmail ?? "",
                        Major = studentMeta?.Major ?? major,
                        IntakeCohort = studentMeta != null ? $"{studentMeta.IntakeCohort} ({studentMeta.IntakeYear})" : "K1 (2026)",
                        HasJoinedLms = isJoined
                    };

                    if (isJoined) joinedList.Add(miniProfile);
                    else notJoinedList.Add(miniProfile);
                }

                string room = string.IsNullOrEmpty(classMeta.RoomNumber) ? "Room 001" : classMeta.RoomNumber;
                string slot = string.IsNullOrEmpty(classMeta.TimeSlot) ? "Slot 1 (07:15 - 09:15)" : classMeta.TimeSlot;
                string days = string.IsNullOrEmpty(classMeta.DayPattern) ? "Monday, Wednesday, Friday" : classMeta.DayPattern;

                classList.Add(new ClassViewModel
                {
                    ClassId = classId,
                    ClassName = GetStringProperty(item, "ClassName", "ClassCode", "Name"),
                    Major = major,
                    CourseId = courseId,
                    CourseCode = GetStringProperty(item.Course, "CourseCode", "Code"),
                    CourseName = GetStringProperty(item.Course, "CourseName", "Name"),
                    SemesterId = GetIntegerProperty(item, 0, "SemesterId"),
                    SemesterName = GetStringProperty(item.Semester, "SemesterName", "Name", "SemesterCode"),
                    LecturerEmail = lecturerEmail,
                    LecturerProfile = lecturerProfile,
                    JoinCode = !string.IsNullOrEmpty(classMeta.JoinCode) ? classMeta.JoinCode : (!string.IsNullOrEmpty(GetStringProperty(item, "JoinCode", "Code")) ? GetStringProperty(item, "JoinCode", "Code") : $"CLASS-{classId}00"),
                    RoomNumber = room,
                    TimeSlot = slot,
                    DayPattern = days,
                    StartDate = string.IsNullOrEmpty(classMeta.StartDate) ? "2026-09-07" : classMeta.StartDate,
                    ScheduleInfo = $"{days} | {slot} | {room}",
                    GradeLockDate = classMeta.GradeLockDate ?? "2026-12-20",
                    JoinedStudents = joinedList,
                    NotJoinedStudents = notJoinedList
                });
            }

            if (metadataChanged) AcademicMetaStore.Save(_environment, metadata);

            ViewBag.Courses = await _context.Courses.ToListAsync();
            ViewBag.Semesters = await _context.Semesters.ToListAsync();
            ViewBag.StaffProfiles = metadata.StaffProfiles.Values.Where(s => s.Role == "Lecturer").ToList();

            return View(classList);
        }

        [HttpPost]
        public async Task<IActionResult> SaveClass(
            int classId,
            string className,
            string major,
            string targetCohort,
            int courseId,
            int semesterId,
            string lecturerEmail,
            string roomNumber,
            string timeSlot,
            string dayPattern,
            string startDate,
            string gradeLockDate)
        {
            if (courseId <= 0 || semesterId <= 0 || string.IsNullOrWhiteSpace(className))
            {
                TempData["ClassError"] = "Please enter Class Name, Course, and Semester.";
                return RedirectToAction("Index");
            }

            // If Admin tries to create a brand new class from here, redirect to the 11-step Semester Enrollments allocation workspace
            if (classId <= 0)
            {
                return RedirectToAction("Index", "Enrollments", new
                {
                    selectedMajor = major,
                    selectedCohort = string.IsNullOrWhiteSpace(targetCohort) ? "K1" : targetCohort,
                    selectedCourseId = courseId,
                    selectedSemesterId = semesterId
                });
            }

            className = className.Trim().ToUpper();
            targetCohort = string.IsNullOrWhiteSpace(targetCohort) ? "K1" : targetCohort.Trim();
            lecturerEmail = string.IsNullOrWhiteSpace(lecturerEmail) ? "giangvien@btec.edu.vn" : lecturerEmail.Trim().ToLower();
            roomNumber = string.IsNullOrWhiteSpace(roomNumber) ? "Room 001" : roomNumber.Trim();
            timeSlot = string.IsNullOrWhiteSpace(timeSlot) ? AcademicMetaStore.FiveTimeSlots[0] : timeSlot.Trim();
            dayPattern = string.IsNullOrWhiteSpace(dayPattern) ? AcademicMetaStore.WeeklyDayPatterns[0] : dayPattern.Trim();
            startDate = string.IsNullOrWhiteSpace(startDate) ? "2026-09-07" : startDate.Trim();

            var metadata = AcademicMetaStore.Load(_environment);
            var existingClasses = await _context.Classes.ToListAsync();

            foreach (var other in existingClasses)
            {
                int otherId = GetIntegerProperty(other, 0, "ClassId", "Id");
                if (otherId == classId) continue;

                int otherSemesterId = GetIntegerProperty(other, 0, "SemesterId");
                if (otherSemesterId != semesterId) continue;

                if (metadata.Classes.TryGetValue(otherId, out var otherMeta))
                {
                    bool sameSlotAndDays = otherMeta.TimeSlot.Equals(timeSlot, StringComparison.OrdinalIgnoreCase) &&
                                           otherMeta.DayPattern.Equals(dayPattern, StringComparison.OrdinalIgnoreCase);

                    if (sameSlotAndDays && otherMeta.RoomNumber.Equals(roomNumber, StringComparison.OrdinalIgnoreCase))
                    {
                        string otherName = GetStringProperty(other, "ClassName", "ClassCode", "Name");
                        TempData["ClassError"] = $"ROOM CONFLICT: {roomNumber} is already occupied by class '{otherName}' during {timeSlot} on {dayPattern}. Please select another room from Room 001 to Room 020 or a different time slot.";
                        return RedirectToAction("Index");
                    }

                    if (sameSlotAndDays && otherMeta.LecturerEmail.Equals(lecturerEmail, StringComparison.OrdinalIgnoreCase))
                    {
                        string otherName = GetStringProperty(other, "ClassName", "ClassCode", "Name");
                        TempData["ClassError"] = $"LECTURER SCHEDULE CONFLICT: Lecturer '{lecturerEmail}' is already assigned to teach class '{otherName}' during {timeSlot} on {dayPattern}.";
                        return RedirectToAction("Index");
                    }
                }
            }

            var entity = await _context.Classes.FindAsync(classId);
            if (entity == null)
            {
                return RedirectToAction("Index");
            }

            if (!metadata.Classes.TryGetValue(classId, out var classMeta))
            {
                classMeta = new ClassExtendedMeta { ClassId = classId };
            }

            string preservedJoinCode = !string.IsNullOrEmpty(classMeta.JoinCode)
                ? classMeta.JoinCode
                : $"JOIN-{Random.Shared.Next(1000, 9999)}";

            string combinedSchedule = $"{dayPattern} | {timeSlot} | {roomNumber}";

            SetProperty(entity, className, "ClassName", "ClassCode", "Name");
            SetProperty(entity, courseId, "CourseId");
            SetProperty(entity, semesterId, "SemesterId");
            SetProperty(entity, lecturerEmail, "LecturerEmail");
            SetProperty(entity, preservedJoinCode, "JoinCode");
            SetProperty(entity, gradeLockDate, "GradeLockDate");

            await _context.SaveChangesAsync();

            classMeta.Major = major ?? AcademicMetaStore.FourMajors[0];
            classMeta.TargetCohort = targetCohort;
            classMeta.LecturerEmail = lecturerEmail;
            classMeta.JoinCode = preservedJoinCode;
            classMeta.RoomNumber = roomNumber;
            classMeta.TimeSlot = timeSlot;
            classMeta.DayPattern = dayPattern;
            classMeta.StartDate = startDate;
            classMeta.ScheduleInfo = combinedSchedule;
            classMeta.GradeLockDate = gradeLockDate ?? "2026-12-20";

            metadata.Classes[classId] = classMeta;
            AcademicMetaStore.Save(_environment, metadata);

            TempData["ClassSuccess"] = $"Updated room ({roomNumber}), schedule ({timeSlot}, {dayPattern}), and lecturer ({lecturerEmail}) for class '{className}'.";
            return RedirectToAction("Index");
        }

        [HttpPost]
        public IActionResult ToggleStudentJoinedLms(int classId, int studentId)
        {
            var metadata = AcademicMetaStore.Load(_environment);
            if (!metadata.Classes.TryGetValue(classId, out var classMeta))
                classMeta = new ClassExtendedMeta { ClassId = classId };

            if (classMeta.JoinedStudentIds.Contains(studentId))
                classMeta.JoinedStudentIds.Remove(studentId);
            else
                classMeta.JoinedStudentIds.Add(studentId);

            metadata.Classes[classId] = classMeta;
            AcademicMetaStore.Save(_environment, metadata);

            TempData["ClassSuccess"] = "Updated student online classroom join status.";
            return RedirectToAction("Index");
        }

        [HttpPost]
        public async Task<IActionResult> DeleteClass(int classId)
        {
            var targetClass = await _context.Classes.FindAsync(classId);
            if (targetClass != null)
            {
                try
                {
                    _context.Classes.Remove(targetClass);
                    await _context.SaveChangesAsync();
                    TempData["ClassSuccess"] = "Class deleted from the database.";
                }
                catch
                {
                    TempData["ClassError"] = "Cannot delete this class because students are enrolled in it.";
                }
            }
            return RedirectToAction("Index");
        }
    }
}