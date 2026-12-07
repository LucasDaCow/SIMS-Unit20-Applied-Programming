using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SIMS.Infrastructure.Data;
using System.Reflection;
using System.Security.Claims;
using System.Text.Json;

namespace SIMS.Web.Controllers
{
    public class LecturerClassDto
    {
        public int ClassId { get; set; }
        public string ClassName { get; set; } = "";
        public int CourseId { get; set; }
        public string CourseCode { get; set; } = "";
        public string CourseName { get; set; } = "";
        public string SemesterName { get; set; } = "";
        public string JoinCode { get; set; } = "";
        public string RoomNumber { get; set; } = "Room 001";
        public string TimeSlot { get; set; } = "Slot 1 (07:15 - 09:15)";
        public string DayPattern { get; set; } = "Monday, Wednesday, Friday";
        public string StartDate { get; set; } = "2026-09-07";
        public string ScheduleInfo { get; set; } = "";
        public string LecturerEmail { get; set; } = "";
        public int StudentCount { get; set; }
        public bool IsGradeLocked { get; set; }
        public string MidtermDeadline { get; set; } = "2026-11-10";
        public string AdminHardFinalDeadline { get; set; } = "2026-12-20";
        public string LecturerCurrentDeadline { get; set; } = "2026-12-20";
        public List<CourseMaterialFileDto> LectureFiles { get; set; } = new();
        public List<CourseMaterialFileDto> AssignmentFiles { get; set; } = new();
        public List<ClassSessionSlotDto> ThirtySessions { get; set; } = new();
    }

    public class StudentRosterDto
    {
        public int StudentId { get; set; }
        public string StudentCode { get; set; } = "";
        public string FullName { get; set; } = "";
        public string Email { get; set; } = "";
        public int TotalSessions { get; set; } = 30;
        public Dictionary<int, string> SessionAttendance { get; set; } = new();
        public int AbsentSessions { get; set; } = 0;
        public double AbsencePercentage => TotalSessions > 0 ? Math.Round((double)AbsentSessions / TotalSessions * 100, 1) : 0;
        public string TodayStatus { get; set; } = "Present";

        public string MidtermSubmittedFileName { get; set; } = "";
        public string MidtermSubmittedFileUrl { get; set; } = "";
        public string MidtermSubmittedAt { get; set; } = "";
        public decimal? MidtermScore { get; set; }
        public string MidtermFeedback { get; set; } = "";

        public string FinalSubmittedFileName { get; set; } = "";
        public string FinalSubmittedFileUrl { get; set; } = "";
        public string FinalSubmittedAt { get; set; } = "";
        public decimal? FinalScore { get; set; }
        public string FinalFeedback { get; set; } = "";

        public decimal? TotalScore { get; set; }
        public bool IsFailedAttendance => AbsencePercentage > 20.0;
        public bool IsFailedScore => TotalScore.HasValue && TotalScore.Value < 65m;
        public bool IsPassed => !IsFailedAttendance && TotalScore.HasValue && TotalScore.Value >= 65m;

        public string Feedback { get; set; } = "";
        public string SubmittedFileName { get; set; } = "";
        public string SubmittedFileUrl { get; set; } = "";
    }

    public class AcademicRecordStore
    {
        public Dictionary<string, StudentRosterDto> StudentRecords { get; set; } = new();
        public Dictionary<int, bool> LockedClasses { get; set; } = new();
    }

    [Authorize(Roles = "Lecturer,Admin")]
    public class LecturerPortalController : Controller
    {
        private readonly AppDbContext _context;
        private readonly IWebHostEnvironment _environment;
        private readonly string _academicStorePath;

        public LecturerPortalController(AppDbContext context, IWebHostEnvironment environment)
        {
            _context = context;
            _environment = environment;
            _academicStorePath = Path.Combine(environment.ContentRootPath, "academic_records.json");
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

        private AcademicRecordStore LoadStore()
        {
            if (System.IO.File.Exists(_academicStorePath))
            {
                var json = System.IO.File.ReadAllText(_academicStorePath);
                return JsonSerializer.Deserialize<AcademicRecordStore>(json) ?? new AcademicRecordStore();
            }
            return new AcademicRecordStore();
        }

        private void SaveStore(AcademicRecordStore store)
        {
            var json = JsonSerializer.Serialize(store, new JsonSerializerOptions { WriteIndented = true });
            System.IO.File.WriteAllText(_academicStorePath, json);
        }

        private async Task<List<LecturerClassDto>> GetLecturerClassesAsync()
        {
            string currentEmail = (User.FindFirstValue(ClaimTypes.Email) ?? "").ToLower();
            bool isAdmin = User.IsInRole("Admin");

            var databaseClasses = await _context.Classes
                .Include(c => c.Course)
                .Include(c => c.Semester)
                .ToListAsync();

            var enrollments = await _context.Enrollments.ToListAsync();
            var metadata = AcademicMetaStore.Load(_environment);

            var allClassIds = databaseClasses.Select(c => GetIntegerProperty(c, 0, "ClassId", "Id")).ToList();
            AcademicMetaStore.EnsureConflictFreeSchedules(_environment, metadata, allClassIds);

            var store = LoadStore();
            var list = new List<LecturerClassDto>();

            foreach (var item in databaseClasses)
            {
                int classId = GetIntegerProperty(item, 0, "ClassId", "Id");
                int courseId = GetIntegerProperty(item, 0, "CourseId");
                metadata.Classes.TryGetValue(classId, out var classMeta);
                metadata.Courses.TryGetValue(courseId, out var courseMeta);

                string assignedLecturer = !string.IsNullOrEmpty(GetStringProperty(item, "LecturerEmail"))
                    ? GetStringProperty(item, "LecturerEmail")
                    : (classMeta?.LecturerEmail ?? "giangvien@btec.edu.vn");

                if (!isAdmin && !string.IsNullOrEmpty(currentEmail) &&
                    !assignedLecturer.Equals(currentEmail, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string adminCeilingDate = !string.IsNullOrEmpty(courseMeta?.AdminFinalDeadline)
                    ? courseMeta.AdminFinalDeadline
                    : "2026-12-20";

                string lecturerDate = !string.IsNullOrEmpty(classMeta?.LecturerAdjustedDeadline)
                    ? classMeta.LecturerAdjustedDeadline
                    : adminCeilingDate;

                string room = !string.IsNullOrEmpty(classMeta?.RoomNumber) ? classMeta.RoomNumber : AcademicMetaStore.TwentyRooms[(classId > 0 ? classId - 1 : 0) % 20];
                string slot = !string.IsNullOrEmpty(classMeta?.TimeSlot) ? classMeta.TimeSlot : AcademicMetaStore.FiveTimeSlots[(classId > 0 ? classId - 1 : 0) % 5];
                string days = !string.IsNullOrEmpty(classMeta?.DayPattern) ? classMeta.DayPattern : AcademicMetaStore.WeeklyDayPatterns[(classId > 0 ? classId - 1 : 0) % 2];
                string startDate = !string.IsNullOrEmpty(classMeta?.StartDate) ? classMeta.StartDate : "2026-09-07";

                var lectureFiles = courseMeta?.LectureFiles ?? new List<CourseMaterialFileDto>();
                if (lectureFiles.Count == 0 && !string.IsNullOrEmpty(courseMeta?.LectureMaterialUrl))
                {
                    lectureFiles.Add(new CourseMaterialFileDto
                    {
                        FileName = string.IsNullOrEmpty(courseMeta.LectureMaterialFileName) ? "Lecture_Material" : courseMeta.LectureMaterialFileName,
                        FileUrl = courseMeta.LectureMaterialUrl
                    });
                }

                var assignmentFiles = courseMeta?.AssignmentFiles ?? new List<CourseMaterialFileDto>();
                if (assignmentFiles.Count == 0 && !string.IsNullOrEmpty(courseMeta?.AsmBriefUrl))
                {
                    assignmentFiles.Add(new CourseMaterialFileDto
                    {
                        FileName = string.IsNullOrEmpty(courseMeta.AsmBriefFileName) ? "Assignment_Specification" : courseMeta.AsmBriefFileName,
                        FileUrl = courseMeta.AsmBriefUrl
                    });
                }

                list.Add(new LecturerClassDto
                {
                    ClassId = classId,
                    ClassName = GetStringProperty(item, "ClassName", "ClassCode", "Name"),
                    CourseId = courseId,
                    CourseCode = GetStringProperty(item.Course, "CourseCode", "Code"),
                    CourseName = GetStringProperty(item.Course, "CourseName", "Name"),
                    SemesterName = GetStringProperty(item.Semester, "SemesterName", "Name", "SemesterCode"),
                    JoinCode = !string.IsNullOrEmpty(classMeta?.JoinCode) ? classMeta.JoinCode : (!string.IsNullOrEmpty(GetStringProperty(item, "JoinCode", "Code")) ? GetStringProperty(item, "JoinCode", "Code") : $"CLASS-{classId}00"),
                    RoomNumber = room,
                    TimeSlot = slot,
                    DayPattern = days,
                    StartDate = startDate,
                    ScheduleInfo = $"{days} | {slot} | {room}",
                    LecturerEmail = assignedLecturer,
                    StudentCount = enrollments.Count(e => (e.ClassId ?? 0) == classId),
                    IsGradeLocked = store.LockedClasses.TryGetValue(classId, out bool locked) && locked,
                    MidtermDeadline = !string.IsNullOrEmpty(classMeta?.MidtermDeadline) ? classMeta.MidtermDeadline : "2026-11-10",
                    AdminHardFinalDeadline = adminCeilingDate,
                    LecturerCurrentDeadline = lecturerDate,
                    LectureFiles = lectureFiles,
                    AssignmentFiles = assignmentFiles,
                    ThirtySessions = AcademicMetaStore.GenerateThirtySessions(classMeta, classId)
                });
            }

            return list;
        }

        private async Task<List<StudentRosterDto>> GetClassRosterAsync(int classId)
        {
            var enrollments = await _context.Enrollments
                .Include(e => e.Student)
                .Where(e => e.ClassId == classId)
                .ToListAsync();

            var store = LoadStore();
            var roster = new List<StudentRosterDto>();

            foreach (var enrollment in enrollments)
            {
                if (enrollment.Student == null) continue;
                int studentId = enrollment.Student.StudentId;
                string key = $"{classId}_{studentId}";

                if (!store.StudentRecords.TryGetValue(key, out var record))
                {
                    record = new StudentRosterDto
                    {
                        StudentId = studentId,
                        StudentCode = enrollment.Student.StudentCode,
                        FullName = enrollment.Student.FullName,
                        Email = enrollment.Student.AdmissionEmail ?? "",
                        TotalSessions = 30,
                        AbsentSessions = 0,
                        TodayStatus = "Present",
                        MidtermScore = null,
                        FinalScore = null,
                        TotalScore = null
                    };
                    store.StudentRecords[key] = record;
                }
                else
                {
                    record.TotalSessions = 30;
                    record.StudentCode = enrollment.Student.StudentCode;
                    record.FullName = enrollment.Student.FullName;
                    record.Email = enrollment.Student.AdmissionEmail ?? "";
                    record.SessionAttendance ??= new Dictionary<int, string>();

                    if (record.MidtermScore == 75m && record.FinalScore == 80m && record.TotalScore == 78m &&
                        string.IsNullOrEmpty(record.MidtermSubmittedFileUrl) &&
                        string.IsNullOrEmpty(record.FinalSubmittedFileUrl) &&
                        string.IsNullOrEmpty(record.SubmittedFileUrl))
                    {
                        record.MidtermScore = null;
                        record.FinalScore = null;
                        record.TotalScore = null;
                        record.Feedback = "";
                    }
                }

                roster.Add(record);
            }

            SaveStore(store);
            return roster.OrderBy(r => r.StudentCode).ToList();
        }

        // PAGE 1: TEACHING SCHEDULE ONLY (Weekly Timetable & Expandable 30-Session Class Schedule)
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var classes = await GetLecturerClassesAsync();
            return View(classes);
        }

        // PAGE 2: DEDICATED REAL-TIME ATTENDANCE & ROLL CALL PAGE
        [HttpGet]
        public async Task<IActionResult> Attendance(int? classId, int? sessionNumber)
        {
            var classes = await GetLecturerClassesAsync();
            int selectedId = classId ?? (classes.FirstOrDefault()?.ClassId ?? 0);
            var selectedClass = classes.FirstOrDefault(c => c.ClassId == selectedId);

            int activeSessionNumber = sessionNumber ?? 1;
            if (selectedClass != null && !sessionNumber.HasValue)
            {
                var todaySession = selectedClass.ThirtySessions.FirstOrDefault(s => s.IsToday)
                                ?? selectedClass.ThirtySessions.LastOrDefault(s => s.HasReachedSessionTime)
                                ?? selectedClass.ThirtySessions.First();
                activeSessionNumber = todaySession.SessionNumber;
            }

            ViewBag.Classes = classes;
            ViewBag.SelectedClass = selectedClass;
            ViewBag.SelectedSessionNumber = activeSessionNumber;

            var roster = selectedId > 0 ? await GetClassRosterAsync(selectedId) : new List<StudentRosterDto>();
            return View(roster);
        }

        [HttpPost]
        public async Task<IActionResult> SaveAttendance(int classId, int sessionNumber, List<int> studentIds, List<string> statuses)
        {
            var store = LoadStore();
            await GetClassRosterAsync(classId);

            sessionNumber = Math.Clamp(sessionNumber, 1, 30);

            for (int i = 0; i < studentIds.Count; i++)
            {
                int studentId = studentIds[i];
                string status = i < statuses.Count ? statuses[i] : "Present";
                string key = $"{classId}_{studentId}";

                if (store.StudentRecords.TryGetValue(key, out var record))
                {
                    record.TotalSessions = 30;
                    record.SessionAttendance ??= new Dictionary<int, string>();
                    record.SessionAttendance[sessionNumber] = status;
                    record.TodayStatus = status;
                    record.AbsentSessions = record.SessionAttendance.Values.Count(v => v == "Absent");

                    if (record.AbsencePercentage > 20.0)
                    {
                        record.TotalScore = 0;
                        record.Feedback = "FAILED BY ATTENDANCE: Exceeded 20% absence limit (more than 6 out of 30 sessions).";
                    }
                }
            }

            SaveStore(store);
            TempData["LecturerSuccess"] = $"Saved attendance for Session {sessionNumber} (out of 30 sessions).";
            return RedirectToAction("Attendance", new { classId, sessionNumber });
        }

        [HttpPost]
        public async Task<IActionResult> UpdateClassJoinCode(int classId, string newJoinCode, string returnAction = "Assignments")
        {
            if (string.IsNullOrWhiteSpace(newJoinCode))
            {
                TempData["LecturerError"] = "Class Join Code cannot be empty.";
                return RedirectToAction(returnAction, new { classId });
            }

            newJoinCode = newJoinCode.Trim().ToUpper();
            var metadata = AcademicMetaStore.Load(_environment);
            if (!metadata.Classes.TryGetValue(classId, out var classMeta))
            {
                classMeta = new ClassExtendedMeta { ClassId = classId };
            }

            classMeta.JoinCode = newJoinCode;
            metadata.Classes[classId] = classMeta;
            AcademicMetaStore.Save(_environment, metadata);

            var databaseClass = await _context.Classes.FindAsync(classId);
            if (databaseClass != null)
            {
                var prop = databaseClass.GetType().GetProperty("JoinCode", BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
                if (prop != null && prop.CanWrite)
                {
                    prop.SetValue(databaseClass, newJoinCode);
                    await _context.SaveChangesAsync();
                }
            }

            TempData["LecturerSuccess"] = $"Updated Class Join Code to '{newJoinCode}'.";
            return RedirectToAction(returnAction, new { classId });
        }

        // PAGE 3: COURSE FILES, JOIN CODE & TWO-STAGE GRADING
        [HttpGet]
        public async Task<IActionResult> Assignments(int? classId)
        {
            var classes = await GetLecturerClassesAsync();
            int selectedId = classId ?? (classes.FirstOrDefault()?.ClassId ?? 0);
            var selectedClass = classes.FirstOrDefault(c => c.ClassId == selectedId);

            ViewBag.Classes = classes;
            ViewBag.SelectedClass = selectedClass;

            var roster = selectedId > 0 ? await GetClassRosterAsync(selectedId) : new List<StudentRosterDto>();
            return View(roster);
        }

        [HttpPost]
        public async Task<IActionResult> AdjustClassFinalDeadline(int classId, string midtermDeadline, string proposedDeadline)
        {
            var classes = await GetLecturerClassesAsync();
            var targetClass = classes.FirstOrDefault(c => c.ClassId == classId);
            if (targetClass == null) return RedirectToAction("Assignments");

            if (!DateOnly.TryParse(proposedDeadline, out DateOnly newFinalDate) ||
                !DateOnly.TryParse(targetClass.AdminHardFinalDeadline, out DateOnly adminMaxDate))
            {
                TempData["LecturerError"] = "Invalid date format.";
                return RedirectToAction("Assignments", new { classId });
            }

            if (newFinalDate > adminMaxDate)
            {
                TempData["LecturerError"] = $"DEADLINE POLICY VIOLATION: You cannot set the Final Submission Deadline ({proposedDeadline}) later than the Administrator's Final Submission Ceiling ({targetClass.AdminHardFinalDeadline}).";
                return RedirectToAction("Assignments", new { classId });
            }

            var metadata = AcademicMetaStore.Load(_environment);
            if (!metadata.Classes.TryGetValue(classId, out var classMeta))
                classMeta = new ClassExtendedMeta { ClassId = classId };

            if (!string.IsNullOrWhiteSpace(midtermDeadline))
            {
                classMeta.MidtermDeadline = midtermDeadline.Trim();
            }
            classMeta.LecturerAdjustedDeadline = proposedDeadline;
            metadata.Classes[classId] = classMeta;
            AcademicMetaStore.Save(_environment, metadata);

            TempData["LecturerSuccess"] = $"Updated Midterm Deadline ({classMeta.MidtermDeadline}) and Final Deadline ({proposedDeadline}).";
            return RedirectToAction("Assignments", new { classId });
        }

        [HttpPost]
        public IActionResult SaveGrades(
            int classId,
            List<int> studentIds,
            List<decimal?> midtermScores,
            List<string> midtermFeedbacks,
            List<decimal?> finalScores,
            List<string> finalFeedbacks)
        {
            var store = LoadStore();
            if (store.LockedClasses.TryGetValue(classId, out bool isLocked) && isLocked)
            {
                TempData["LecturerError"] = "Grades for this class are locked.";
                return RedirectToAction("Assignments", new { classId });
            }

            for (int i = 0; i < studentIds.Count; i++)
            {
                string key = $"{classId}_{studentIds[i]}";
                if (store.StudentRecords.TryGetValue(key, out var record))
                {
                    decimal? midterm = (i < midtermScores.Count && midtermScores[i].HasValue)
                        ? Math.Clamp(midtermScores[i]!.Value, 0, 100)
                        : null;

                    decimal? finalExam = (i < finalScores.Count && finalScores[i].HasValue)
                        ? Math.Clamp(finalScores[i]!.Value, 0, 100)
                        : null;

                    record.MidtermScore = midterm;
                    record.FinalScore = finalExam;

                    if (i < midtermFeedbacks.Count)
                        record.MidtermFeedback = midtermFeedbacks[i] ?? "";

                    if (i < finalFeedbacks.Count)
                        record.FinalFeedback = finalFeedbacks[i] ?? "";

                    if (record.AbsencePercentage > 20.0)
                    {
                        record.TotalScore = 0;
                        record.Feedback = "FAILED BY ATTENDANCE (Exceeded 20% absence limit across 30 sessions)";
                    }
                    else if (midterm.HasValue && finalExam.HasValue)
                    {
                        record.TotalScore = Math.Round(midterm.Value * 0.4m + finalExam.Value * 0.6m, 1);
                        record.Feedback = !string.IsNullOrEmpty(record.FinalFeedback) ? record.FinalFeedback : record.MidtermFeedback;
                    }
                    else
                    {
                        record.TotalScore = null;
                        record.Feedback = !string.IsNullOrEmpty(record.MidtermFeedback) ? $"Midterm Feedback: {record.MidtermFeedback}" : "";
                    }
                }
            }

            SaveStore(store);
            TempData["LecturerSuccess"] = "Saved Midterm and Final assessment grades.";
            return RedirectToAction("Assignments", new { classId });
        }

        [HttpPost]
        public IActionResult LockClassGrades(int classId, bool unlock = false)
        {
            var store = LoadStore();
            store.LockedClasses[classId] = !unlock;
            SaveStore(store);

            TempData["LecturerSuccess"] = unlock
                ? "Unlocked gradebook for editing."
                : "Final course grades have been finalized and locked.";
            return RedirectToAction("Assignments", new { classId });
        }
    }
}