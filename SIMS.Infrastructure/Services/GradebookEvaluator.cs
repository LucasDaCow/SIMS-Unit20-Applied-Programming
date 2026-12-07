using SIMS.Application.Interfaces;
using SIMS.Application.Services;
using SIMS.Infrastructure.Data;

namespace SIMS.Infrastructure.Services
{
    public class GradebookEvaluator
    {
        private IGradingStrategy _gradingStrategy;

        public GradebookEvaluator(IGradingStrategy gradingStrategy)
        {
            _gradingStrategy = gradingStrategy;
        }

        public void SetStrategy(IGradingStrategy strategy)
        {
            _gradingStrategy = strategy ?? throw new ArgumentNullException(nameof(strategy));
        }

        public bool EvaluateEnrollment(Enrollment enrollment, int absentCount)
        {
            if (enrollment.IsGradeLocked)
            {
                return false;
            }

            int totalSessions = AcademicConfigManager.GetInstance().GetTotalSessions();
            int safeAbsent = Math.Clamp(absentCount, 0, totalSessions);

            enrollment.AttendancePercentage = Math.Round((double)(totalSessions - safeAbsent) / totalSessions * 100.0, 1);

            double finalTotal = _gradingStrategy.CalculateFinalScore(
                enrollment.MidtermScore ?? 0.0,
                enrollment.FinalScore ?? 0.0);

            bool passed = _gradingStrategy.IsPassed(finalTotal, safeAbsent, totalSessions);
            enrollment.TotalScore = finalTotal;
            enrollment.AcademicStatus = passed ? "Passed" : "Failed";

            return passed;
        }

        public async Task<bool> TryUpdateAndSaveScoreAsync(
            AppDbContext dbContext,
            int enrollmentId,
            double midterm,
            double finalScore,
            int absentCount)
        {
            var enrollment = await dbContext.Enrollments.FindAsync(enrollmentId);
            if (enrollment == null || enrollment.IsGradeLocked)
            {
                return false;
            }

            enrollment.MidtermScore = midterm;
            enrollment.FinalScore = finalScore;
            EvaluateEnrollment(enrollment, absentCount);

            await dbContext.SaveChangesAsync();
            return true;
        }
    }
}