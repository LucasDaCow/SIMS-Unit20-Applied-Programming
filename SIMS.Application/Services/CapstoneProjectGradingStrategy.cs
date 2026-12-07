using SIMS.Application.Interfaces;

namespace SIMS.Application.Services
{
    public class CapstoneProjectGradingStrategy : IGradingStrategy
    {
        public double CalculateFinalScore(double midterm, double finalScore)
        {
            double clampedFinal = Math.Clamp(finalScore, 0.0, 100.0);
            return Math.Round(clampedFinal, 1);
        }

        public bool IsPassed(double totalScore, int absentSessions, int totalSessions)
        {
            return totalScore >= 70.0;
        }
    }
}