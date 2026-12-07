namespace SIMS.Application.Interfaces
{
    public interface IGradingStrategy
    {
        double CalculateFinalScore(double midterm, double finalScore);
        bool IsPassed(double totalScore, int absentSessions, int totalSessions);
    }
}