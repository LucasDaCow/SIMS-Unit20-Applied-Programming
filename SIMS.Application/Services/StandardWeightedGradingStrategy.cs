using SIMS.Application.Interfaces;

namespace SIMS.Application.Services
{
    public class StandardWeightedGradingStrategy : IGradingStrategy
    {
        private readonly AcademicConfigManager _config = AcademicConfigManager.GetInstance();

        public double CalculateFinalScore(double midterm, double finalScore)
        {
            double clampedMidterm = Math.Clamp(midterm, 0.0, 100.0);
            double clampedFinal = Math.Clamp(finalScore, 0.0, 100.0);
            return Math.Round(clampedMidterm * 0.4 + clampedFinal * 0.6, 1);
        }

        public bool IsPassed(double totalScore, int absentSessions, int totalSessions)
        {
            if (totalSessions <= 0) return false;
            double absenceRate = (double)absentSessions / totalSessions;
            return absenceRate <= _config.GetAbsenceThreshold()
                && totalScore >= _config.GetPassScore();
        }
    }
}