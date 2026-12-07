namespace SIMS.Application.Services
{
    public sealed class AcademicConfigManager
    {
        private static readonly Lazy<AcademicConfigManager> _instance =
            new(() => new AcademicConfigManager());

        private readonly int _totalSessionsPerCourse;
        private readonly double _maxAbsenceRate;
        private readonly double _passScoreThreshold;
        private readonly int _standardRoomCount;

        private AcademicConfigManager()
        {
            _totalSessionsPerCourse = 30;
            _maxAbsenceRate = 0.20;
            _passScoreThreshold = 65.0;
            _standardRoomCount = 20;      // Room 001 - Room 020
        }

        public static AcademicConfigManager GetInstance() => _instance.Value;

        public int GetTotalSessions() => _totalSessionsPerCourse;
        public double GetAbsenceThreshold() => _maxAbsenceRate;
        public double GetPassScore() => _passScoreThreshold;
        public int GetStandardRoomCount() => _standardRoomCount;
    }
}