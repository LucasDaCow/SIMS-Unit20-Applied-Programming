using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SIMS.Infrastructure.Data;
using System.Reflection;
using System.Text.Json;

namespace SIMS.Web.Controllers
{
    public class FixedClassGroupDto
    {
        public string FixedClassName { get; set; } = "";
        public string Cohort { get; set; } = "";
        public string Major { get; set; } = "";
        public int StudentCount { get; set; }
        public List<string> AssignedCourseCodes { get; set; } = new();
        public List<StudentFixedClassRowDto> Students { get; set; } = new();
    }

    public class StudentFixedClassRowDto
    {
        public int StudentId { get; set; }
        public string StudentCode { get; set; } = "";
        public string FullName { get; set; } = "";
        public string Email { get; set; } = "";
        public string Cohort { get; set; } = "";
        public string Major { get; set; } = "";
        public string FixedClassName { get; set; } = "";
    }

    public class CourseAllocationOptionDto
    {
        public int CourseId { get; set; }
        public string CourseCode { get; set; } = "";
        public string CourseName { get; set; } = "";
        public string Major { get; set; } = "";
        public int SemesterNumber { get; set; } = 1;
    }

    public class SemesterAllocationOptionDto
    {
        public int SemesterId { get; set; }
        public string SemesterName { get; set; } = "";
    }

    public class CourseClassAssignmentRowDto
    {
        public int ClassId { get; set; }
        public string ClassName { get; set; } = "";
        public string FixedClassName { get; set; } = "";
        public int CourseId { get; set; }
        public string CourseCode { get; set; } = "";
        public string CourseName { get; set; } = "";
        public string SemesterName { get; set; } = "";
        public string RoomNumber { get; set; } = "";
        public string TimeSlot { get; set; } = "";
        public string DayPattern { get; set; } = "";
        public string LecturerEmail { get; set; } = "";
        public int StudentCount { get; set; }
    }

    [Authorize(Roles = "Admin")]
    public class EnrollmentsController : Controller
    {
        public const int StandardFixedClassSize = 30;
        public const int MaximumFixedClassSize = 40;

        private readonly AppDbContext _context;
        private readonly IWebHostEnvironment _environment;

        public EnrollmentsController(AppDbContext context, IWebHostEnvironment environment)
        {
            _context = context;
            _environment = environment;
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
                var s = new Semester();
                SetProperty(s, "Fall 2026", "SemesterName", "Name", "SemesterCode", "Code");
                SetProperty(s, "FA26", "SemesterCode", "Code");
                SetProperty(s, "2026-09-01", "StartDate");
                SetProperty(s, "2026-12-31", "EndDate");
                _context.Semesters.Add(s);
                await _context.SaveChangesAsync();
            }
        }

        [HttpGet]
        public async Task<IActionResult> Index(string? selectedCohort, string? selectedMajor, string activeTab = "propose")
        {
            await EnsureSemestersExistAsync();

            string currentCohort = string.IsNullOrWhiteSpace(selectedCohort) ? "K1" : selectedCohort.Trim().ToUpper();
            string currentMajor = string.IsNullOrWhiteSpace(selectedMajor) ? AcademicMetaStore.FourMajors[0] : selectedMajor.Trim();

            var metadata = AcademicMetaStore.Load(_environment);
            var allStudents = await _context.Students.OrderBy(s => s.StudentCode).ToListAsync();
            var allCourses = await _context.Courses.ToListAsync();
            var allSemesters = await _context.Semesters.ToListAsync();
            var allClasses = await _context.Classes.Include(c => c.Course).Include(c => c.Semester).ToListAsync();
            var allEnrollments = await _context.Enrollments.ToListAsync();

            var studentRows = allStudents.Select(s =>
            {
                metadata.Students.TryGetValue(s.StudentId, out var sm);
                return new StudentFixedClassRowDto
                {
                    StudentId = s.StudentId,
                    StudentCode = s.StudentCode,
                    FullName = s.FullName,
                    Email = s.AdmissionEmail ?? "",
                    Cohort = sm?.IntakeCohort ?? (!string.IsNullOrWhiteSpace(s.ApplicationCode) ? s.ApplicationCode : "K1"),
                    Major = sm?.Major ?? AcademicMetaStore.FourMajors[0],
                    FixedClassName = sm?.FixedClassName ?? ""
                };
            }).ToList();

            var approvedFixedClasses = studentRows
                .Where(s => !string.IsNullOrWhiteSpace(s.FixedClassName))
                .GroupBy(s => s.FixedClassName)
                .OrderBy(g => g.Key)
                .Select(g =>
                {
                    var first = g.First();
                    var assignedCodes = allClasses
                        .Where(c =>
                        {
                            int cId = GetIntegerProperty(c, 0, "ClassId", "Id");
                            metadata.Classes.TryGetValue(cId, out var cm);
                            string cName = GetStringProperty(c, "ClassName", "ClassCode", "Name");
                            return string.Equals(cm?.FixedClassName, g.Key, StringComparison.OrdinalIgnoreCase) ||
                                   cName.StartsWith(g.Key, StringComparison.OrdinalIgnoreCase);
                        })
                        .Select(c => GetStringProperty(c.Course, "CourseCode", "Code"))
                        .Where(code => !string.IsNullOrEmpty(code))
                        .Distinct()
                        .ToList();

                    return new FixedClassGroupDto
                    {
                        FixedClassName = g.Key,
                        Cohort = first.Cohort,
                        Major = first.Major,
                        StudentCount = g.Count(),
                        AssignedCourseCodes = assignedCodes,
                        Students = g.OrderBy(x => x.StudentCode).ToList()
                    };
                }).ToList();

            var unassignedForSelection = studentRows
                .Where(s => string.IsNullOrWhiteSpace(s.FixedClassName) &&
                            string.Equals(s.Cohort, currentCohort, StringComparison.OrdinalIgnoreCase) &&
                            string.Equals(s.Major, currentMajor, StringComparison.OrdinalIgnoreCase))
                .OrderBy(s => s.StudentCode)
                .ToList();

            int nextIndex = 1;
            string suggestedClassName = AcademicMetaStore.BuildFixedClassName(currentCohort, currentMajor, nextIndex);
            var existingClassNames = approvedFixedClasses.Select(f => f.FixedClassName).ToHashSet(StringComparer.OrdinalIgnoreCase);
            while (existingClassNames.Contains(suggestedClassName))
            {
                nextIndex++;
                suggestedClassName = AcademicMetaStore.BuildFixedClassName(currentCohort, currentMajor, nextIndex);
            }

            var courseOptions = allCourses.Select(c =>
            {
                int cId = GetIntegerProperty(c, 0, "CourseId", "Id");
                metadata.Courses.TryGetValue(cId, out var cm);
                return new CourseAllocationOptionDto
                {
                    CourseId = cId,
                    CourseCode = GetStringProperty(c, "CourseCode", "Code"),
                    CourseName = GetStringProperty(c, "CourseName", "Name", "Title"),
                    Major = cm?.Major ?? AcademicMetaStore.FourMajors[0],
                    SemesterNumber = cm?.SemesterNumber ?? 1
                };
            }).OrderBy(c => c.CourseCode).ToList();

            var semesterOptions = allSemesters.Select(s => new SemesterAllocationOptionDto
            {
                SemesterId = GetIntegerProperty(s, 0, "SemesterId", "Id"),
                SemesterName = GetStringProperty(s, "SemesterName", "Name", "SemesterCode", "Code")
            }).ToList();

            var lecturers = metadata.StaffProfiles.Values
                .Where(s => s != null && string.Equals(s.Role, "Lecturer", StringComparison.OrdinalIgnoreCase))
                .ToList();

            var assignedClassRows = allClasses.Select(c =>
            {
                int cId = GetIntegerProperty(c, 0, "ClassId", "Id");
                metadata.Classes.TryGetValue(cId, out var cm);
                string cName = GetStringProperty(c, "ClassName", "ClassCode", "Name");
                string fixedCls = !string.IsNullOrEmpty(cm?.FixedClassName)
                    ? cm.FixedClassName
                    : (cName.Contains('-') ? string.Join("-", cName.Split('-').Take(3)) : "");

                return new CourseClassAssignmentRowDto
                {
                    ClassId = cId,
                    ClassName = cName,
                    FixedClassName = fixedCls,
                    CourseId = GetIntegerProperty(c, 0, "CourseId"),
                    CourseCode = GetStringProperty(c.Course, "CourseCode", "Code"),
                    CourseName = GetStringProperty(c.Course, "CourseName", "Name"),
                    SemesterName = GetStringProperty(c.Semester, "SemesterName", "Name", "SemesterCode"),
                    RoomNumber = cm?.RoomNumber ?? "Room 001",
                    TimeSlot = cm?.TimeSlot ?? "Slot 1 (07:15 - 09:15)",
                    DayPattern = cm?.DayPattern ?? "Monday, Wednesday, Friday",
                    LecturerEmail = !string.IsNullOrEmpty(GetStringProperty(c, "LecturerEmail")) ? GetStringProperty(c, "LecturerEmail") : (cm?.LecturerEmail ?? "giangvien@btec.edu.vn"),
                    StudentCount = allEnrollments.Count(e => e.ClassId == cId)
                };
            }).OrderByDescending(x => x.ClassId).ToList();

            ViewBag.SelectedCohort = currentCohort;
            ViewBag.SelectedMajor = currentMajor;
            ViewBag.ActiveTab = activeTab;
            ViewBag.SuggestedClassName = suggestedClassName;
            ViewBag.UnassignedForSelection = unassignedForSelection;
            ViewBag.TotalUnassignedAll = studentRows.Count(s => string.IsNullOrWhiteSpace(s.FixedClassName));

            ViewBag.FixedClassGroups = approvedFixedClasses;
            ViewBag.StudentRows = studentRows;
            ViewBag.Courses = courseOptions;
            ViewBag.Semesters = semesterOptions;
            ViewBag.Lecturers = lecturers;

            return View(assignedClassRows);
        }

        [HttpPost]
        public IActionResult ApproveProposedFixedClass(
            string selectedCohort,
            string selectedMajor,
            string fixedClassName,
            string approvedStudentIdsJson)
        {
            if (string.IsNullOrWhiteSpace(fixedClassName) || string.IsNullOrWhiteSpace(approvedStudentIdsJson))
            {
                TempData["EnrollError"] = "Please propose students and verify the class name before approving.";
                return RedirectToAction("Index", new { selectedCohort, selectedMajor, activeTab = "propose" });
            }

            List<int>? studentIds;
            try
            {
                studentIds = JsonSerializer.Deserialize<List<int>>(approvedStudentIdsJson);
            }
            catch
            {
                studentIds = null;
            }

            if (studentIds == null || studentIds.Distinct().Count() < StandardFixedClassSize)
            {
                int currentCount = studentIds?.Distinct().Count() ?? 0;
                TempData["EnrollError"] = $"Cannot approve class '{fixedClassName}': Minimum {StandardFixedClassSize} students required (Currently {currentCount}).";
                return RedirectToAction("Index", new { selectedCohort, selectedMajor, activeTab = "propose" });
            }

            fixedClassName = fixedClassName.Trim().ToUpper();
            var metadata = AcademicMetaStore.Load(_environment);

            foreach (var studentId in studentIds.Distinct())
            {
                if (!metadata.Students.TryGetValue(studentId, out var sm))
                {
                    sm = new StudentExtendedMeta
                    {
                        StudentId = studentId,
                        IntakeCohort = selectedCohort,
                        Major = selectedMajor
                    };
                    metadata.Students[studentId] = sm;
                }

                sm.FixedClassName = fixedClassName;
            }

            AcademicMetaStore.Save(_environment, metadata);
            TempData["EnrollSuccess"] = $"Approved Fixed Class '{fixedClassName}' ({studentIds.Distinct().Count()} students). You can now assign it to courses below.";
            return RedirectToAction("Index", new { selectedCohort, selectedMajor, activeTab = "assign" });
        }

        [HttpPost]
        public IActionResult DissolveFixedClassToUnassigned(string fixedClassName, string? selectedCohort, string? selectedMajor)
        {
            if (!string.IsNullOrWhiteSpace(fixedClassName))
            {
                var metadata = AcademicMetaStore.Load(_environment);
                int count = 0;
                foreach (var sm in metadata.Students.Values)
                {
                    if (string.Equals(sm.FixedClassName, fixedClassName.Trim(), StringComparison.OrdinalIgnoreCase))
                    {
                        sm.FixedClassName = "";
                        count++;
                    }
                }
                AcademicMetaStore.Save(_environment, metadata);
                TempData["EnrollSuccess"] = $"Returned {count} students from '{fixedClassName}' to the Unassigned Pool.";
            }

            return RedirectToAction("Index", new { selectedCohort, selectedMajor, activeTab = "propose" });
        }

        [HttpPost]
        public async Task<IActionResult> AssignFixedClassToCourse(
            string fixedClassName,
            int courseId,
            int semesterId,
            string lecturerEmail,
            string roomNumber,
            string timeSlot,
            string dayPattern)
        {
            if (string.IsNullOrWhiteSpace(fixedClassName) || courseId <= 0 || semesterId <= 0)
            {
                TempData["EnrollError"] = "Please select an Approved Class, Course, and Semester.";
                return RedirectToAction("Index", new { activeTab = "assign" });
            }

            fixedClassName = fixedClassName.Trim().ToUpper();
            lecturerEmail = string.IsNullOrWhiteSpace(lecturerEmail) ? "giangvien@btec.edu.vn" : lecturerEmail.Trim().ToLower();
            roomNumber = string.IsNullOrWhiteSpace(roomNumber) ? "Room 001" : roomNumber.Trim();
            timeSlot = string.IsNullOrWhiteSpace(timeSlot) ? AcademicMetaStore.FiveTimeSlots[0] : timeSlot.Trim();
            dayPattern = string.IsNullOrWhiteSpace(dayPattern) ? AcademicMetaStore.WeeklyDayPatterns[0] : dayPattern.Trim();

            var metadata = AcademicMetaStore.Load(_environment);
            var allStudents = await _context.Students.ToListAsync();

            var studentsInFixedClass = allStudents
                .Where(s => metadata.Students.TryGetValue(s.StudentId, out var sm) &&
                            !sm.IsSuspended &&
                            string.Equals(sm.FixedClassName, fixedClassName, StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (studentsInFixedClass.Count < StandardFixedClassSize)
            {
                TempData["EnrollError"] = $"Fixed Class '{fixedClassName}' has {studentsInFixedClass.Count} students (Minimum {StandardFixedClassSize} required).";
                return RedirectToAction("Index", new { activeTab = "assign" });
            }

            var course = await _context.Courses.FindAsync(courseId);
            string courseCode = GetStringProperty(course, "CourseCode", "Code");
            string courseName = GetStringProperty(course, "CourseName", "Name", "Title");

            var semester = await _context.Semesters.FindAsync(semesterId);
            string semesterName = GetStringProperty(semester, "SemesterName", "Name", "SemesterCode", "Code");

            string generatedClassName = $"{fixedClassName}-{courseCode}";
            var allExistingClasses = await _context.Classes.ToListAsync();

            // STRICT CONFLICT CHECK: Course duplicate, Room + Slot conflict, Lecturer + Slot conflict, FixedClass + Slot conflict
            foreach (var existing in allExistingClasses)
            {
                int exId = GetIntegerProperty(existing, 0, "ClassId", "Id");
                int exCourseId = GetIntegerProperty(existing, 0, "CourseId");
                string exName = GetStringProperty(existing, "ClassName", "ClassCode", "Name");
                metadata.Classes.TryGetValue(exId, out var exMeta);

                string exFixedClass = !string.IsNullOrEmpty(exMeta?.FixedClassName)
                    ? exMeta.FixedClassName
                    : (exName.Contains('-') ? string.Join("-", exName.Split('-').Take(3)) : "");
                if (exCourseId == courseId &&
                    (string.Equals(exName, generatedClassName, StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(exFixedClass, fixedClassName, StringComparison.OrdinalIgnoreCase)))
                {
                    TempData["EnrollError"] = $"Fixed Class '{fixedClassName}' is already assigned to Course '{courseCode}'.";
                    return RedirectToAction("Index", new { activeTab = "assign" });
                }
                if (exMeta != null &&
                    string.Equals(exMeta.DayPattern, dayPattern, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(exMeta.TimeSlot, timeSlot, StringComparison.OrdinalIgnoreCase))
                {
                    if (string.Equals(exMeta.RoomNumber, roomNumber, StringComparison.OrdinalIgnoreCase))
                    {
                        TempData["EnrollError"] = $"ROOM CONFLICT: {roomNumber} is already occupied by class '{exName}' during {timeSlot} on {dayPattern}. Please select another room.";
                        return RedirectToAction("Index", new { activeTab = "assign" });
                    }
                    if (string.Equals(exMeta.LecturerEmail, lecturerEmail, StringComparison.OrdinalIgnoreCase))
                    {
                        TempData["EnrollError"] = $"LECTURER CONFLICT: Lecturer '{lecturerEmail}' is already teaching '{exName}' during {timeSlot} on {dayPattern}.";
                        return RedirectToAction("Index", new { activeTab = "assign" });
                    }
                    if (string.Equals(exFixedClass, fixedClassName, StringComparison.OrdinalIgnoreCase))
                    {
                        TempData["EnrollError"] = $"CLASS SCHEDULE CONFLICT: Fixed Class '{fixedClassName}' already has class '{exName}' during {timeSlot} on {dayPattern}.";
                        return RedirectToAction("Index", new { activeTab = "assign" });
                    }
                }
            }

            var newClass = new Class();
            SetProperty(newClass, generatedClassName, "ClassName", "ClassCode", "Name");
            SetProperty(newClass, courseId, "CourseId");
            SetProperty(newClass, semesterId, "SemesterId");
            SetProperty(newClass, lecturerEmail, "LecturerEmail");
            SetProperty(newClass, "AUTO", "JoinCode");
            SetProperty(newClass, "2026-12-20", "GradeLockDate");

            _context.Classes.Add(newClass);
            await _context.SaveChangesAsync();

            int savedClassId = GetIntegerProperty(newClass, 0, "ClassId", "Id");
            var firstStudentMeta = metadata.Students[studentsInFixedClass[0].StudentId];

            metadata.Classes[savedClassId] = new ClassExtendedMeta
            {
                ClassId = savedClassId,
                Major = firstStudentMeta.Major,
                TargetCohort = firstStudentMeta.IntakeCohort,
                FixedClassName = fixedClassName,
                SemesterName = semesterName,
                LecturerEmail = lecturerEmail,
                RoomNumber = roomNumber,
                TimeSlot = timeSlot,
                DayPattern = dayPattern,
                StartDate = "2026-09-07",
                ScheduleInfo = $"{dayPattern} | {timeSlot} | {roomNumber}",
                GradeLockDate = "2026-12-20",
                MidtermDeadline = "2026-11-10",
                JoinedStudentIds = studentsInFixedClass.Select(s => s.StudentId).ToList()
            };

            foreach (var stu in studentsInFixedClass)
            {
                _context.Enrollments.Add(new Enrollment
                {
                    StudentId = stu.StudentId,
                    ClassId = savedClassId
                });
            }

            await _context.SaveChangesAsync();
            AcademicMetaStore.Save(_environment, metadata);

            TempData["EnrollSuccess"] = $"Assigned '{fixedClassName}' to Course '{courseCode}' in {roomNumber} ({timeSlot}, {dayPattern}).";
            return RedirectToAction("Index", new { activeTab = "assign" });
        }

        [HttpPost]
        public async Task<IActionResult> MoveStudentToFixedClass(int studentId, string targetFixedClassName)
        {
            if (studentId <= 0) return RedirectToAction("Index", new { activeTab = "approved" });

            targetFixedClassName = (targetFixedClassName ?? "").Trim().ToUpper();
            if (targetFixedClassName == "UNASSIGNED") targetFixedClassName = "";

            var metadata = AcademicMetaStore.Load(_environment);
            var student = await _context.Students.FindAsync(studentId);

            if (student != null)
            {
                if (!metadata.Students.TryGetValue(studentId, out var sm))
                {
                    sm = new StudentExtendedMeta { StudentId = studentId };
                    metadata.Students[studentId] = sm;
                }

                string oldFixedClass = sm.FixedClassName;
                sm.FixedClassName = targetFixedClassName;

                var allClasses = await _context.Classes.ToListAsync();
                foreach (var cls in allClasses)
                {
                    int cId = GetIntegerProperty(cls, 0, "ClassId", "Id");
                    string cName = GetStringProperty(cls, "ClassName", "ClassCode", "Name");
                    metadata.Classes.TryGetValue(cId, out var cm);

                    bool belongsToNewFixedClass = !string.IsNullOrEmpty(targetFixedClassName) &&
                        (string.Equals(cm?.FixedClassName, targetFixedClassName, StringComparison.OrdinalIgnoreCase) ||
                         cName.StartsWith(targetFixedClassName + "-", StringComparison.OrdinalIgnoreCase));

                    if (belongsToNewFixedClass)
                    {
                        bool exists = await _context.Enrollments.AnyAsync(e => e.StudentId == studentId && e.ClassId == cId);
                        if (!exists)
                        {
                            _context.Enrollments.Add(new Enrollment { StudentId = studentId, ClassId = cId });
                        }
                        if (cm != null && !cm.JoinedStudentIds.Contains(studentId))
                        {
                            cm.JoinedStudentIds.Add(studentId);
                        }
                    }
                    else if (!string.IsNullOrEmpty(oldFixedClass) &&
                             (string.Equals(cm?.FixedClassName, oldFixedClass, StringComparison.OrdinalIgnoreCase) ||
                              cName.StartsWith(oldFixedClass + "-", StringComparison.OrdinalIgnoreCase)))
                    {
                        var oldEnrollment = await _context.Enrollments.FirstOrDefaultAsync(e => e.StudentId == studentId && e.ClassId == cId);
                        if (oldEnrollment != null)
                        {
                            _context.Enrollments.Remove(oldEnrollment);
                        }
                    }
                }

                await _context.SaveChangesAsync();
                AcademicMetaStore.Save(_environment, metadata);
                TempData["EnrollSuccess"] = string.IsNullOrEmpty(targetFixedClassName)
                    ? $"Returned '{student.StudentCode}' to Unassigned Pool."
                    : $"Moved '{student.StudentCode}' to Class '{targetFixedClassName}'.";
            }

            return RedirectToAction("Index", new { activeTab = "approved" });
        }

        [HttpPost]
        public async Task<IActionResult> RemoveCourseClassAssignment(int classId)
        {
            var enrollments = await _context.Enrollments.Where(e => e.ClassId == classId).ToListAsync();
            if (enrollments.Any())
            {
                _context.Enrollments.RemoveRange(enrollments);
                await _context.SaveChangesAsync();
            }

            var cls = await _context.Classes.FindAsync(classId);
            if (cls != null)
            {
                _context.Classes.Remove(cls);
                await _context.SaveChangesAsync();
            }

            var metadata = AcademicMetaStore.Load(_environment);
            metadata.Classes.Remove(classId);
            AcademicMetaStore.Save(_environment, metadata);

            TempData["EnrollSuccess"] = "Removed course assignment.";
            return RedirectToAction("Index", new { activeTab = "assign" });
        }
    }
}