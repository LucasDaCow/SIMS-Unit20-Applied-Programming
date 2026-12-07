using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SIMS.Infrastructure.Data;
using System.Reflection;

namespace SIMS.Web.Controllers
{
    public class CourseViewModel
    {
        public int CourseId { get; set; }
        public string CourseCode { get; set; } = "";
        public string CourseName { get; set; } = "";
        public int Credits { get; set; } = 3;
        public string Major { get; set; } = "Software Engineering";
        public int SemesterNumber { get; set; } = 1;
        public List<CourseMaterialFileDto> LectureFiles { get; set; } = new();
        public List<CourseMaterialFileDto> AssignmentFiles { get; set; } = new();
        public string AdminFinalDeadline { get; set; } = "2026-12-20";
    }

    [Authorize(Roles = "Admin")]
    public class CoursesController : Controller
    {
        private readonly AppDbContext _context;
        private readonly IWebHostEnvironment _environment;

        public CoursesController(AppDbContext context, IWebHostEnvironment environment)
        {
            _context = context;
            _environment = environment;
        }

        private static string GetStringProperty(object target, params string[] names)
        {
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

        private static int GetIntegerProperty(object target, int defaultValue, params string[] names)
        {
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
                        var converted = value == null ? null : Convert.ChangeType(value, targetType);
                        property.SetValue(target, converted);
                        return;
                    }
                    catch { }
                }
            }
        }

        private static void SynchronizeLegacySingleFileProperties(CourseExtendedMeta courseMeta)
        {
            courseMeta.LectureFiles ??= new List<CourseMaterialFileDto>();
            courseMeta.AssignmentFiles ??= new List<CourseMaterialFileDto>();

            if (courseMeta.LectureFiles.Count == 0 && !string.IsNullOrEmpty(courseMeta.LectureMaterialUrl))
            {
                courseMeta.LectureFiles.Add(new CourseMaterialFileDto
                {
                    FileId = Guid.NewGuid().ToString("N"),
                    FileName = string.IsNullOrEmpty(courseMeta.LectureMaterialFileName) ? "Lecture_Material" : courseMeta.LectureMaterialFileName,
                    FileUrl = courseMeta.LectureMaterialUrl,
                    UploadedAt = DateTime.Now.ToString("yyyy-MM-dd")
                });
            }

            if (courseMeta.AssignmentFiles.Count == 0 && !string.IsNullOrEmpty(courseMeta.AsmBriefUrl))
            {
                courseMeta.AssignmentFiles.Add(new CourseMaterialFileDto
                {
                    FileId = Guid.NewGuid().ToString("N"),
                    FileName = string.IsNullOrEmpty(courseMeta.AsmBriefFileName) ? "Assignment_Specification" : courseMeta.AsmBriefFileName,
                    FileUrl = courseMeta.AsmBriefUrl,
                    UploadedAt = DateTime.Now.ToString("yyyy-MM-dd")
                });
            }

            var firstLecture = courseMeta.LectureFiles.FirstOrDefault();
            courseMeta.LectureMaterialFileName = firstLecture?.FileName ?? "";
            courseMeta.LectureMaterialUrl = firstLecture?.FileUrl ?? "";

            var firstAssignment = courseMeta.AssignmentFiles.FirstOrDefault();
            courseMeta.AsmBriefFileName = firstAssignment?.FileName ?? "";
            courseMeta.AsmBriefUrl = firstAssignment?.FileUrl ?? "";
        }

        private CourseViewModel BuildCourseViewModel(Course course, AcademicMetaContainer metadata)
        {
            int courseId = GetIntegerProperty(course, 0, "CourseId", "Id");
            string courseCode = GetStringProperty(course, "CourseCode", "Code");

            if (metadata.Courses.TryGetValue(courseId, out var courseMeta))
            {
                SynchronizeLegacySingleFileProperties(courseMeta);
            }

            return new CourseViewModel
            {
                CourseId = courseId,
                CourseCode = courseCode,
                CourseName = GetStringProperty(course, "CourseName", "Name", "Title"),
                Credits = GetIntegerProperty(course, 3, "Credits", "Credit"),
                Major = courseMeta?.Major ?? AcademicMetaStore.FourMajors[0],
                SemesterNumber = courseMeta?.SemesterNumber ?? 1,
                LectureFiles = courseMeta?.LectureFiles ?? new List<CourseMaterialFileDto>(),
                AssignmentFiles = courseMeta?.AssignmentFiles ?? new List<CourseMaterialFileDto>(),
                AdminFinalDeadline = !string.IsNullOrEmpty(courseMeta?.AdminFinalDeadline) ? courseMeta.AdminFinalDeadline : "2026-12-20"
            };
        }

        [HttpGet]
        public async Task<IActionResult> Index(string majorFilter = "All")
        {
            var databaseCourses = await _context.Courses.ToListAsync();
            var metadata = AcademicMetaStore.Load(_environment);
            var courseList = databaseCourses.Select(c => BuildCourseViewModel(c, metadata)).ToList();

            if (majorFilter != "All")
            {
                courseList = courseList.Where(x => x.Major.Equals(majorFilter, StringComparison.OrdinalIgnoreCase)).ToList();
            }

            ViewBag.MajorFilter = majorFilter;
            return View(courseList.OrderBy(x => x.Major).ThenBy(x => x.SemesterNumber).ThenBy(x => x.CourseCode).ToList());
        }

        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var course = await _context.Courses.FindAsync(id);
            if (course == null)
            {
                TempData["CourseError"] = "Selected course could not be found.";
                return RedirectToAction("Index");
            }

            var metadata = AcademicMetaStore.Load(_environment);
            var viewModel = BuildCourseViewModel(course, metadata);
            return View(viewModel);
        }

        [HttpPost]
        public async Task<IActionResult> SaveCourse(
            int courseId,
            string courseCode,
            string courseName,
            int credits,
            string major,
            int semesterNumber,
            string adminFinalDeadline)
        {
            if (string.IsNullOrWhiteSpace(courseCode) || string.IsNullOrWhiteSpace(courseName))
            {
                TempData["CourseError"] = "Course Code and Course Name are required.";
                return RedirectToAction("Index");
            }

            courseCode = courseCode.Trim().ToUpper();
            courseName = courseName.Trim();
            adminFinalDeadline = string.IsNullOrWhiteSpace(adminFinalDeadline) ? "2026-12-20" : adminFinalDeadline.Trim();

            Course? entity = courseId > 0 ? await _context.Courses.FindAsync(courseId) : null;
            bool isNew = false;

            if (entity == null)
            {
                entity = new Course();
                isNew = true;
            }

            SetProperty(entity, courseCode, "CourseCode", "Code");
            SetProperty(entity, courseName, "CourseName", "Name", "Title");
            SetProperty(entity, credits > 0 ? credits : 3, "Credits", "Credit");

            if (isNew) _context.Courses.Add(entity);
            await _context.SaveChangesAsync();

            int savedId = GetIntegerProperty(entity, 0, "CourseId", "Id");
            var metadata = AcademicMetaStore.Load(_environment);
            if (!metadata.Courses.TryGetValue(savedId, out var courseMeta))
            {
                courseMeta = new CourseExtendedMeta { CourseId = savedId };
            }

            courseMeta.Major = major ?? AcademicMetaStore.FourMajors[0];
            courseMeta.SemesterNumber = Math.Clamp(semesterNumber, 1, 6);
            courseMeta.AdminFinalDeadline = adminFinalDeadline;

            SynchronizeLegacySingleFileProperties(courseMeta);
            metadata.Courses[savedId] = courseMeta;
            AcademicMetaStore.Save(_environment, metadata);

            TempData["CourseSuccess"] = isNew
                ? $"Created course '{courseCode} - {courseName}'. You can now click 'Manage Materials' to upload files."
                : $"Updated basic information for course '{courseCode} - {courseName}'.";

            return RedirectToAction("Index");
        }

        [HttpPost]
        public async Task<IActionResult> UploadLectureMaterials(int courseId, List<IFormFile>? lectureFiles)
        {
            var course = await _context.Courses.FindAsync(courseId);
            if (course == null) return RedirectToAction("Index");

            if (lectureFiles == null || !lectureFiles.Any(f => f != null && f.Length > 0))
            {
                TempData["CourseError"] = "Please select at least one Lecture Material file to upload.";
                return RedirectToAction("Details", new { id = courseId });
            }

            string courseCode = GetStringProperty(course, "CourseCode", "Code");
            var metadata = AcademicMetaStore.Load(_environment);
            if (!metadata.Courses.TryGetValue(courseId, out var courseMeta))
            {
                courseMeta = new CourseExtendedMeta { CourseId = courseId };
            }

            SynchronizeLegacySingleFileProperties(courseMeta);

            string uploadDirectory = Path.Combine(_environment.WebRootPath, "uploads", "courses");
            Directory.CreateDirectory(uploadDirectory);

            int uploadedCount = 0;
            foreach (var file in lectureFiles)
            {
                if (file == null || file.Length == 0) continue;
                string uniqueId = Guid.NewGuid().ToString("N");
                string safeFileName = $"{courseCode}_Lecture_{uniqueId.Substring(0, 6)}_{Path.GetFileName(file.FileName)}";
                string fullPath = Path.Combine(uploadDirectory, safeFileName);

                using (var stream = new FileStream(fullPath, FileMode.Create))
                {
                    await file.CopyToAsync(stream);
                }

                courseMeta.LectureFiles.Add(new CourseMaterialFileDto
                {
                    FileId = uniqueId,
                    FileName = file.FileName,
                    FileUrl = $"/uploads/courses/{safeFileName}",
                    UploadedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm")
                });
                uploadedCount++;
            }

            SynchronizeLegacySingleFileProperties(courseMeta);
            metadata.Courses[courseId] = courseMeta;
            AcademicMetaStore.Save(_environment, metadata);

            TempData["CourseSuccess"] = $"Successfully uploaded {uploadedCount} Lecture Material file(s).";
            return RedirectToAction("Details", new { id = courseId });
        }

        [HttpPost]
        public async Task<IActionResult> UploadAssignmentSpecifications(int courseId, List<IFormFile>? assignmentFiles)
        {
            var course = await _context.Courses.FindAsync(courseId);
            if (course == null) return RedirectToAction("Index");

            if (assignmentFiles == null || !assignmentFiles.Any(f => f != null && f.Length > 0))
            {
                TempData["CourseError"] = "Please select at least one Assignment Specification file to upload.";
                return RedirectToAction("Details", new { id = courseId });
            }

            string courseCode = GetStringProperty(course, "CourseCode", "Code");
            var metadata = AcademicMetaStore.Load(_environment);
            if (!metadata.Courses.TryGetValue(courseId, out var courseMeta))
            {
                courseMeta = new CourseExtendedMeta { CourseId = courseId };
            }

            SynchronizeLegacySingleFileProperties(courseMeta);

            string uploadDirectory = Path.Combine(_environment.WebRootPath, "uploads", "courses");
            Directory.CreateDirectory(uploadDirectory);

            int uploadedCount = 0;
            foreach (var file in assignmentFiles)
            {
                if (file == null || file.Length == 0) continue;
                string uniqueId = Guid.NewGuid().ToString("N");
                string safeFileName = $"{courseCode}_Assignment_{uniqueId.Substring(0, 6)}_{Path.GetFileName(file.FileName)}";
                string fullPath = Path.Combine(uploadDirectory, safeFileName);

                using (var stream = new FileStream(fullPath, FileMode.Create))
                {
                    await file.CopyToAsync(stream);
                }

                courseMeta.AssignmentFiles.Add(new CourseMaterialFileDto
                {
                    FileId = uniqueId,
                    FileName = file.FileName,
                    FileUrl = $"/uploads/courses/{safeFileName}",
                    UploadedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm")
                });
                uploadedCount++;
            }

            SynchronizeLegacySingleFileProperties(courseMeta);
            metadata.Courses[courseId] = courseMeta;
            AcademicMetaStore.Save(_environment, metadata);

            TempData["CourseSuccess"] = $"Successfully uploaded {uploadedCount} Assignment Specification file(s).";
            return RedirectToAction("Details", new { id = courseId });
        }

        [HttpPost]
        public IActionResult UpdateCourseDeadline(int courseId, string adminFinalDeadline)
        {
            var metadata = AcademicMetaStore.Load(_environment);
            if (!metadata.Courses.TryGetValue(courseId, out var courseMeta))
            {
                courseMeta = new CourseExtendedMeta { CourseId = courseId };
            }

            if (!string.IsNullOrWhiteSpace(adminFinalDeadline))
            {
                courseMeta.AdminFinalDeadline = adminFinalDeadline.Trim();
                metadata.Courses[courseId] = courseMeta;
                AcademicMetaStore.Save(_environment, metadata);
                TempData["CourseSuccess"] = $"Updated Final Submission Ceiling Deadline to {courseMeta.AdminFinalDeadline}.";
            }

            return RedirectToAction("Details", new { id = courseId });
        }

        [HttpPost]
        public IActionResult DeleteCourseFile(int courseId, string fileId)
        {
            var metadata = AcademicMetaStore.Load(_environment);
            if (metadata.Courses.TryGetValue(courseId, out var courseMeta))
            {
                SynchronizeLegacySingleFileProperties(courseMeta);
                courseMeta.LectureFiles.RemoveAll(f => f.FileId == fileId);
                courseMeta.AssignmentFiles.RemoveAll(f => f.FileId == fileId);
                SynchronizeLegacySingleFileProperties(courseMeta);
                AcademicMetaStore.Save(_environment, metadata);
                TempData["CourseSuccess"] = "Selected file has been removed from the course.";
            }
            return RedirectToAction("Details", new { id = courseId });
        }

        [HttpPost]
        public async Task<IActionResult> DeleteCourse(int courseId)
        {
            var course = await _context.Courses.FindAsync(courseId);
            if (course != null)
            {
                try
                {
                    _context.Courses.Remove(course);
                    await _context.SaveChangesAsync();
                    TempData["CourseSuccess"] = "Course removed from the database.";
                }
                catch
                {
                    TempData["CourseError"] = "Cannot delete this course because active classes depend on it.";
                }
            }
            return RedirectToAction("Index");
        }
    }
}