using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SIMS.Infrastructure.Data;
using System.Reflection;
using System.Security.Claims;
using System.Text.Json;

namespace SIMS.Web.Controllers
{
    public class StudentClassroomDto
    {
        public int ClassId { get; set; }
        public string ClassName { get; set; } = "";
        public int CourseId { get; set; }
        public string CourseCode { get; set; } = "";
        public string CourseName { get; set; } = "";
        public string LecturerEmail { get; set; } = "";
        public string RoomNumber { get; set; } = "Room 001";
        public string TimeSlot { get; set; } = "Slot 1 (07:15 - 09:15)";
        public string DayPattern { get; set; } = "Monday, Wednesday, Friday";
        public string StartDate { get; set; } = "2026-09-07";
        public string ScheduleInfo { get; set; } = "";
        public bool HasJoined { get; set; }
        public List<CourseMaterialFileDto> LectureFiles { get; set; } = new();
        public List<CourseMaterialFileDto> AssignmentFiles { get; set; } = new();
        public List<ClassSessionSlotDto> ThirtySessions { get; set; } = new();
        public string MidtermDeadline { get; set; } = "2026-11-10";
        public string FinalDeadline { get; set; } = "2026-12-20";
        public StudentRosterDto? AcademicRecord { get; set; }
        public bool HasRegisteredRetake { get; set; }
    }

    [Authorize(Roles = "Student")]
    public class StudentPortalController : Controller
    {
        private readonly AppDbContext _context;
        private readonly IWebHostEnvironment _environment;
        private readonly string _academicStorePath;

        public StudentPortalController(AppDbContext context, IWebHostEnvironment environment)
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

        private AcademicRecordStore LoadRecordStore()
        {
            if (System.IO.File.Exists(_academicStorePath))
            {
                var json = System.IO.File.ReadAllText(_academicStorePath);
                return JsonSerializer.Deserialize<AcademicRecordStore>(json) ?? new AcademicRecordStore();
            }
            return new AcademicRecordStore();
        }

        private void SaveRecordStore(AcademicRecordStore store)
        {
            var json = JsonSerializer.Serialize(store, new JsonSerializerOptions { WriteIndented = true });
            System.IO.File.WriteAllText(_academicStorePath, json);
        }

        private async Task<Student> GetCurrentStudentEntityAsync()
        {
            var idClaim = User.FindFirst("StudentId");
            string email = (User.FindFirstValue(ClaimTypes.Email) ?? "").ToLower();

            Student? student = null;
            if (idClaim != null && int.TryParse(idClaim.Value, out int parsedId) && parsedId > 0)
            {
                student = await _context.Students.FindAsync(parsedId);
            }

            if (student == null && !string.IsNullOrEmpty(email))
            {
                student = await _context.Students.FirstOrDefaultAsync(s =>
                    s.AdmissionEmail != null && s.AdmissionEmail.ToLower() == email);
            }

            if (student == null)
            {
                student = new Student
                {
                    StudentId = 0,
                    StudentCode = "ST26001",
                    FullName = User.Identity?.Name ?? "Student User",
                    AdmissionEmail = email
                };
            }

            return student;
        }

        private async Task<List<StudentClassroomDto>> BuildStudentClassroomsAsync(int studentId)
        {
            var enrollments = await _context.Enrollments
                .Include(e => e.Class).ThenInclude(c => c.Course)
                .Where(e => e.StudentId == studentId)
                .ToListAsync();

            var metadata = AcademicMetaStore.Load(_environment);
            var allClassIds = await _context.Classes.Select(c => c.ClassId).ToListAsync();
            AcademicMetaStore.EnsureConflictFreeSchedules(_environment, metadata, allClassIds);
            var recordStore = LoadRecordStore();
            bool storeModified = false;
            var list = new List<StudentClassroomDto>();

            foreach (var enrollment in enrollments)
            {
                int classId = enrollment.ClassId ?? 0;
                int courseId = enrollment.Class?.CourseId ?? 0;

                metadata.Classes.TryGetValue(classId, out var classMeta);
                metadata.Courses.TryGetValue(courseId, out var courseMeta);

                string recordKey = $"{classId}_{studentId}";
                if (recordStore.StudentRecords.TryGetValue(recordKey, out var record))
                {
                    record.TotalSessions = 30;
                    record.SessionAttendance ??= new Dictionary<int, string>();

                    // Remove any legacy pre-filled default scores if no files were submitted
                    if (record.MidtermScore == 75m && record.FinalScore == 80m && record.TotalScore == 78m &&
                        string.IsNullOrEmpty(record.MidtermSubmittedFileUrl) &&
                        string.IsNullOrEmpty(record.FinalSubmittedFileUrl) &&
                        string.IsNullOrEmpty(record.SubmittedFileUrl))
                    {
                        record.MidtermScore = null;
                        record.FinalScore = null;
                        record.TotalScore = null;
                        record.Feedback = "";
                        storeModified = true;
                    }
                }

                bool hasJoined = classMeta != null && classMeta.JoinedStudentIds.Contains(studentId);
                bool hasRetake = metadata.RetakeQueue.Any(r => r.StudentId == studentId && r.OldClassId == classId);

                string adminDeadline = !string.IsNullOrEmpty(courseMeta?.AdminFinalDeadline) ? courseMeta.AdminFinalDeadline : "2026-12-20";
                string finalDeadline = !string.IsNullOrEmpty(classMeta?.LecturerAdjustedDeadline) ? classMeta.LecturerAdjustedDeadline : adminDeadline;
                string midtermDeadline = !string.IsNullOrEmpty(classMeta?.MidtermDeadline) ? classMeta.MidtermDeadline : "2026-11-10";

                string className = GetStringProperty(enrollment.Class, "ClassName", "ClassCode", "Name");
                string courseCode = GetStringProperty(enrollment.Class?.Course, "CourseCode", "Code");
                string courseName = GetStringProperty(enrollment.Class?.Course, "CourseName", "Name", "Title");
                string lecturerEmail = !string.IsNullOrEmpty(GetStringProperty(enrollment.Class, "LecturerEmail"))
                    ? GetStringProperty(enrollment.Class, "LecturerEmail")
                    : (classMeta?.LecturerEmail ?? "giangvien@btec.edu.vn");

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

                list.Add(new StudentClassroomDto
                {
                    ClassId = classId,
                    ClassName = className,
                    CourseId = courseId,
                    CourseCode = courseCode,
                    CourseName = courseName,
                    LecturerEmail = lecturerEmail,
                    RoomNumber = room,
                    TimeSlot = slot,
                    DayPattern = days,
                    StartDate = startDate,
                    ScheduleInfo = $"{days} | {slot} | {room}",
                    HasJoined = hasJoined,
                    LectureFiles = lectureFiles,
                    AssignmentFiles = assignmentFiles,
                    ThirtySessions = AcademicMetaStore.GenerateThirtySessions(classMeta, classId),
                    MidtermDeadline = midtermDeadline,
                    FinalDeadline = finalDeadline,
                    AcademicRecord = record,
                    HasRegisteredRetake = hasRetake
                });
            }

            if (storeModified)
            {
                SaveRecordStore(recordStore);
            }

            return list;
        }

        [HttpGet]
        public async Task<IActionResult> Dashboard()
        {
            var student = await GetCurrentStudentEntityAsync();
            var realTimeSemester = AcademicMetaStore.GetRealTimeSemester(DateTime.Now);
            var enrolledClasses = await BuildStudentClassroomsAsync(student.StudentId);

            ViewBag.ActiveSemester = realTimeSemester.SemesterName;
            ViewBag.EnrolledClasses = enrolledClasses;

            return View(student);
        }

        [HttpGet]
        public async Task<IActionResult> Classroom()
        {
            var student = await GetCurrentStudentEntityAsync();
            var list = await BuildStudentClassroomsAsync(student.StudentId);
            return View(list);
        }

        // JOIN CODE PER SPECIFIC CLASS: Even if two classes share the same code, entering it on a class card unlocks that exact class
        [HttpPost]
        public async Task<IActionResult> JoinClass(int classId, string joinCode)
        {
            if (classId <= 0 || string.IsNullOrWhiteSpace(joinCode))
            {
                TempData["StudentError"] = "Please enter a valid Class Join Code.";
                return RedirectToAction("Classroom");
            }

            var student = await GetCurrentStudentEntityAsync();
            int studentId = student.StudentId;
            joinCode = joinCode.Trim().ToUpper();

            bool isEnrolled = await _context.Enrollments.AnyAsync(e => e.StudentId == studentId && e.ClassId == classId);
            if (!isEnrolled)
            {
                TempData["StudentError"] = "You are not enrolled in the selected class.";
                return RedirectToAction("Classroom");
            }

            var databaseClass = await _context.Classes.FindAsync(classId);
            var metadata = AcademicMetaStore.Load(_environment);
            metadata.Classes.TryGetValue(classId, out var classMeta);

            string expectedCode = !string.IsNullOrEmpty(classMeta?.JoinCode)
                ? classMeta.JoinCode
                : (!string.IsNullOrEmpty(GetStringProperty(databaseClass, "JoinCode", "Code"))
                    ? GetStringProperty(databaseClass, "JoinCode", "Code")
                    : $"CLASS-{classId}00");

            if (!expectedCode.Equals(joinCode, StringComparison.OrdinalIgnoreCase))
            {
                TempData["StudentError"] = "Incorrect Class Join Code for this course. Please verify the code with your lecturer.";
                return RedirectToAction("Classroom");
            }

            if (classMeta == null)
            {
                classMeta = new ClassExtendedMeta { ClassId = classId, JoinCode = expectedCode };
            }

            if (!classMeta.JoinedStudentIds.Contains(studentId))
            {
                classMeta.JoinedStudentIds.Add(studentId);
                metadata.Classes[classId] = classMeta;
                AcademicMetaStore.Save(_environment, metadata);
            }

            string className = GetStringProperty(databaseClass, "ClassName", "ClassCode", "Name");
            TempData["StudentSuccess"] = $"Successfully unlocked class '{className}'. You now have full access to lecture materials and two-stage assignment submissions.";
            return RedirectToAction("Classroom");
        }

        // TWO-STAGE SUBMISSION: Stage 1 = "Midterm", Stage 2 = "Final"
        [HttpPost]
        public async Task<IActionResult> SubmitAssessmentWork(int classId, string assessmentStage, IFormFile submissionFile)
        {
            if (submissionFile == null || submissionFile.Length == 0)
            {
                TempData["StudentError"] = "Please select a valid file before submitting.";
                return RedirectToAction("Classroom");
            }

            var student = await GetCurrentStudentEntityAsync();
            int studentId = student.StudentId;
            string studentCode = student.StudentCode;

            bool isMidterm = string.Equals(assessmentStage, "Midterm", StringComparison.OrdinalIgnoreCase);
            string stageLabel = isMidterm ? "Midterm" : "Final";

            string uploadDirectory = Path.Combine(_environment.WebRootPath, "uploads", "assignments");
            Directory.CreateDirectory(uploadDirectory);

            string safeName = $"{studentCode}_Class{classId}_{stageLabel}_{Path.GetFileName(submissionFile.FileName)}";
            string fullPath = Path.Combine(uploadDirectory, safeName);

            using (var stream = new FileStream(fullPath, FileMode.Create))
            {
                await submissionFile.CopyToAsync(stream);
            }

            var recordStore = LoadRecordStore();
            string key = $"{classId}_{studentId}";

            if (!recordStore.StudentRecords.TryGetValue(key, out var record))
            {
                record = new StudentRosterDto
                {
                    StudentId = studentId,
                    StudentCode = student.StudentCode,
                    FullName = student.FullName,
                    Email = student.AdmissionEmail ?? "",
                    TotalSessions = 30
                };
            }

            string fileUrl = $"/uploads/assignments/{safeName}";
            string timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm");

            if (isMidterm)
            {
                record.MidtermSubmittedFileName = submissionFile.FileName;
                record.MidtermSubmittedFileUrl = fileUrl;
                record.MidtermSubmittedAt = timestamp;
            }
            else
            {
                record.FinalSubmittedFileName = submissionFile.FileName;
                record.FinalSubmittedFileUrl = fileUrl;
                record.FinalSubmittedAt = timestamp;
                record.SubmittedFileName = submissionFile.FileName;
                record.SubmittedFileUrl = fileUrl;
            }

            recordStore.StudentRecords[key] = record;
            SaveRecordStore(recordStore);

            TempData["StudentSuccess"] = $"{stageLabel} assessment file '{submissionFile.FileName}' has been submitted successfully.";
            return RedirectToAction("Classroom");
        }

        [HttpPost]
        public async Task<IActionResult> RegisterRetake(int classId, int courseId, string courseCode, string courseName, string className, string failReason)
        {
            var student = await GetCurrentStudentEntityAsync();
            int studentId = student.StudentId;
            var metadata = AcademicMetaStore.Load(_environment);

            bool alreadyRegistered = metadata.RetakeQueue.Any(r => r.StudentId == studentId && r.OldClassId == classId);
            if (alreadyRegistered)
            {
                TempData["StudentError"] = "You have already registered to retake this course. Please wait for Student Services to process your request.";
                return RedirectToAction("Classroom");
            }

            int nextId = metadata.RetakeQueue.Any() ? metadata.RetakeQueue.Max(r => r.RetakeId) + 1 : 5001;
            metadata.RetakeQueue.Add(new RetakeRegistrationDto
            {
                RetakeId = nextId,
                StudentId = studentId,
                StudentCode = student.StudentCode,
                StudentName = student.FullName,
                StudentEmail = student.AdmissionEmail ?? "",
                CourseId = courseId,
                CourseCode = courseCode,
                CourseName = courseName,
                OldClassId = classId,
                OldClassName = className,
                FailReason = failReason,
                RequestedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
                Status = "PendingCTSV"
            });

            AcademicMetaStore.Save(_environment, metadata);
            TempData["StudentSuccess"] = $"Retake registration for '{courseCode}' submitted successfully. Student Services will assign you to an available class.";
            return RedirectToAction("Classroom");
        }

        [HttpGet]
        public IActionResult GradesAndTuition()
        {
            return RedirectToAction("Classroom");
        }
    }
}