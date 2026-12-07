using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SIMS.Application.Services;
using SIMS.Infrastructure.Data;
using SIMS.Web.Models;
using System.Text;

namespace SIMS.Web.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AdminAnalyticsController : Controller
    {
        private readonly AppDbContext _context;
        private readonly AcademicConfigManager _config;
        private readonly IWebHostEnvironment _environment;
        private readonly string _accountFilePath;

        public AdminAnalyticsController(
            AppDbContext context,
            AcademicConfigManager config,
            IWebHostEnvironment environment)
        {
            _context = context;
            _config = config;
            _environment = environment;
            _accountFilePath = Path.Combine(environment.ContentRootPath, "portal_accounts_v3.json");
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var metadata = AcademicMetaStore.Load(_environment);
            var accounts = AuthController.LoadAccountsFromDisk(_accountFilePath);

            int totalStudents = await _context.Students.CountAsync();
            int totalCourses = await _context.Courses.CountAsync();
            int totalClasses = await _context.Classes.CountAsync();
            int totalEnrollments = await _context.Enrollments.CountAsync();
            int verifiedStudents = await _context.Students.CountAsync(s => s.IsVerified);
            int pendingServices = await _context.ServiceRequests.CountAsync(r => r.Status == "Pending");

            var enrollmentStats = await _context.Enrollments
                .AsNoTracking()
                .Select(e => new
                {
                    e.MidtermScore,
                    e.FinalScore,
                    e.TotalScore,
                    e.AcademicStatus,
                    e.AttendancePercentage
                })
                .ToListAsync();

            var graded = enrollmentStats.Where(e => e.TotalScore.HasValue).ToList();
            double avgTotalScore = graded.Any()
                ? Math.Round(graded.Average(e => e.TotalScore!.Value), 1)
                : _config.GetPassScore();

            int passedCount = graded.Count(e =>
                string.Equals(e.AcademicStatus, "Passed", StringComparison.OrdinalIgnoreCase) ||
                e.TotalScore!.Value >= _config.GetPassScore());

            int activeStudentCount = metadata.Students.Values.Count(m => !m.IsSuspended);
            double activeRate = metadata.Students.Count > 0
                ? Math.Round((double)activeStudentCount / metadata.Students.Count * 100.0, 1)
                : (totalStudents > 0 ? 100.0 : 0.0);

            double verifiedRate = totalStudents > 0
                ? Math.Round((double)verifiedStudents / totalStudents * 100.0, 1)
                : 0.0;

            double passRate = graded.Any()
                ? Math.Round((double)passedCount / graded.Count * 100.0, 1)
                : activeRate;

            int donutPrimary = graded.Any() ? passedCount : activeStudentCount;
            int donutSecondary = graded.Any()
                ? Math.Max(0, graded.Count - passedCount)
                : Math.Max(0, metadata.Students.Count - activeStudentCount);

            string[] majorCodes = { "SE", "GD", "DM", "SC" };
            string[] majorColors = { "#1d74f5", "#93c5fd", "#a5b4fc", "#fb923c" };
            int metaStudentTotal = Math.Max(1, metadata.Students.Count);

            var majorMetrics = new List<MajorMetricItem>();
            for (int i = 0; i < AcademicMetaStore.FourMajors.Length; i++)
            {
                string majorName = AcademicMetaStore.FourMajors[i];
                int count = metadata.Students.Values.Count(m =>
                    string.Equals(m.Major, majorName, StringComparison.OrdinalIgnoreCase));

                majorMetrics.Add(new MajorMetricItem
                {
                    Code = i < majorCodes.Length ? majorCodes[i] : $"M{i + 1}",
                    Name = majorName,
                    StudentCount = count,
                    Percent = (int)Math.Round((double)count / metaStudentTotal * 100.0),
                    ColorHex = majorColors[i % majorColors.Length]
                });
            }

            var cohortKeys = new[] { "K1", "K2", "K3", "K4", "K5", "K6" };
            var cohortTotals = cohortKeys.Select(k =>
                metadata.Students.Values.Count(m =>
                    string.Equals(m.IntakeCohort, k, StringComparison.OrdinalIgnoreCase))).ToList();

            var cohortActives = cohortKeys.Select(k =>
                metadata.Students.Values.Count(m =>
                    string.Equals(m.IntakeCohort, k, StringComparison.OrdinalIgnoreCase) && !m.IsSuspended)).ToList();

            var generalLabels = new List<string> { "K1", "K2", "K3", "K4", "K5", "K6" };
            var generalPrimary = cohortTotals.Select(c => (double)c).ToList();
            var generalSecondary = cohortActives.Select(c => (double)c).ToList();

            var scheduleMajorLabels = majorMetrics.Select(m => m.Code).ToList();
            var scheduleSeriesA = majorMetrics.Select(m => m.StudentCount).ToList();
            var scheduleSeriesB = AcademicMetaStore.FourMajors.Select(majorName =>
                metadata.Students.Values.Count(m =>
                    string.Equals(m.Major, majorName, StringComparison.OrdinalIgnoreCase) &&
                    !string.IsNullOrWhiteSpace(m.FixedClassName))).ToList();

            int studentAcc = accounts.Count(a => a.Role == "Student");
            int lecturerAcc = accounts.Count(a => a.Role == "Lecturer");
            int staffAdminAcc = accounts.Count(a => a.Role == "Staff" || a.Role == "Admin");

            var schedules = await _context.ClassSchedules
                .AsNoTracking()
                .Select(cs => cs.SessionDate)
                .ToListAsync();

            var dayOrder = new[]
            {
                DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday,
                DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday
            };
            var weekdayLabels = new List<string> { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" };
            var weekdayCounts = dayOrder.Select(d => schedules.Count(sd => sd.DayOfWeek == d)).ToList();

            if (weekdayCounts.All(c => c == 0) && totalClasses > 0)
            {
                int mwf = (int)Math.Ceiling(totalClasses * 0.55);
                int tts = Math.Max(1, totalClasses - mwf);
                weekdayCounts = new List<int> { mwf, tts, mwf, tts, mwf, tts, 0 };
            }

            var vm = new AdminAnalyticsViewModel
            {
                TotalStudents = totalStudents,
                TotalCourses = totalCourses,
                TotalClasses = totalClasses,
                TotalEnrollments = totalEnrollments,
                PassRatePercent = passRate,
                PassedEnrollments = donutPrimary,
                FailedOrStudyingEnrollments = donutSecondary,
                AverageTotalScore = avgTotalScore,
                ActiveRatePercent = activeRate,
                VerifiedRatePercent = verifiedRate,
                ActiveTermDuration = string.IsNullOrWhiteSpace(metadata.ActiveTermDuration) ? "Fall 2026" : metadata.ActiveTermDuration,
                ConfigTotalSessions = _config.GetTotalSessions(),
                ConfigMaxAbsencePercent = _config.GetAbsenceThreshold() * 100.0,
                ConfigPassScore = _config.GetPassScore(),
                ConfigRoomCount = _config.GetStandardRoomCount(),
                PendingServiceRequests = pendingServices,
                MajorMetrics = majorMetrics,
                CohortLabels = cohortKeys.ToList(),
                CohortStudentCounts = cohortTotals,
                CohortActiveCounts = cohortActives,
                GeneralLabels = generalLabels,
                GeneralPrimarySeries = generalPrimary,
                GeneralSecondarySeries = generalSecondary,
                ScheduleMajorLabels = scheduleMajorLabels,
                ScheduleSeriesA = scheduleSeriesA,
                ScheduleSeriesB = scheduleSeriesB,
                StudentAccountCount = studentAcc,
                LecturerAccountCount = lecturerAcc,
                StaffAdminAccountCount = staffAdminAcc,
                TotalAccounts = Math.Max(1, accounts.Count),
                WeekdayLabels = weekdayLabels,
                WeekdayScheduleCounts = weekdayCounts
            };

            return View(vm);
        }

        [HttpGet]
        public async Task<IActionResult> ExportAnalyticsCsv()
        {
            var metadata = AcademicMetaStore.Load(_environment);
            int totalStudents = await _context.Students.CountAsync();
            int totalCourses = await _context.Courses.CountAsync();
            int totalClasses = await _context.Classes.CountAsync();
            int totalEnrollments = await _context.Enrollments.CountAsync();

            var sb = new StringBuilder();
            sb.AppendLine("Category,Metric,Value,Source");
            sb.AppendLine($"Summary,Total Students,{totalStudents},SQL Server");
            sb.AppendLine($"Summary,Total Courses,{totalCourses},SQL Server");
            sb.AppendLine($"Summary,Total Classes,{totalClasses},SQL Server");
            sb.AppendLine($"Summary,Total Enrollments,{totalEnrollments},SQL Server");
            sb.AppendLine($"Academic Policy,Sessions Per Course,{_config.GetTotalSessions()},AcademicConfigManager (Singleton)");
            sb.AppendLine($"Academic Policy,Max Absence Rate,{_config.GetAbsenceThreshold() * 100:0}%,AcademicConfigManager (Singleton)");
            sb.AppendLine($"Academic Policy,Pass Threshold,{_config.GetPassScore():0.0},AcademicConfigManager (Singleton)");

            foreach (var major in AcademicMetaStore.FourMajors)
            {
                int count = metadata.Students.Values.Count(m =>
                    string.Equals(m.Major, major, StringComparison.OrdinalIgnoreCase));
                sb.AppendLine($"Major Distribution,\"{major}\",{count},SIMS Analytics");
            }

            var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
            return File(bytes, "text/csv; charset=utf-8", $"SIMS_Analytics_Summary_{DateTime.Now:yyyyMMdd_HHmm}.csv");
        }
    }
}