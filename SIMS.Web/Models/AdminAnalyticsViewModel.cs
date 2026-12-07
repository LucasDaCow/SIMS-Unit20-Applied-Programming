namespace SIMS.Web.Models
{
    public class MajorMetricItem
    {
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public int StudentCount { get; set; }
        public int Percent { get; set; }
        public string ColorHex { get; set; } = "#1d74f5";
    }

    public class AdminAnalyticsViewModel
    {
        public int TotalStudents { get; set; }
        public int TotalCourses { get; set; }
        public int TotalClasses { get; set; }
        public int TotalEnrollments { get; set; }

        public double PassRatePercent { get; set; }
        public int PassedEnrollments { get; set; }
        public int FailedOrStudyingEnrollments { get; set; }

        public double AverageTotalScore { get; set; }
        public double ActiveRatePercent { get; set; }
        public double VerifiedRatePercent { get; set; }

        public string ActiveTermDuration { get; set; } = "Fall 2026";
        public int ConfigTotalSessions { get; set; }
        public double ConfigMaxAbsencePercent { get; set; }
        public double ConfigPassScore { get; set; }
        public int ConfigRoomCount { get; set; }
        public int PendingServiceRequests { get; set; }

        public List<MajorMetricItem> MajorMetrics { get; set; } = new();

        public List<string> CohortLabels { get; set; } = new();
        public List<int> CohortStudentCounts { get; set; } = new();
        public List<int> CohortActiveCounts { get; set; } = new();

        public List<string> GeneralLabels { get; set; } = new();
        public List<double> GeneralPrimarySeries { get; set; } = new();
        public List<double> GeneralSecondarySeries { get; set; } = new();

        public List<string> ScheduleMajorLabels { get; set; } = new();
        public List<int> ScheduleSeriesA { get; set; } = new();
        public List<int> ScheduleSeriesB { get; set; } = new();

        public int StudentAccountCount { get; set; }
        public int LecturerAccountCount { get; set; }
        public int StaffAdminAccountCount { get; set; }
        public int TotalAccounts { get; set; }

        public List<string> WeekdayLabels { get; set; } = new();
        public List<int> WeekdayScheduleCounts { get; set; } = new();
    }
}