using SIMS.Application.Services;
using SIMS.Infrastructure.Data;
using SIMS.Infrastructure.Services;
using Xunit;

namespace SIMS.Tests.UnitTests
{
    public class GradingStrategyTests
    {
        [Theory]
        [InlineData(60.0, 70.0, 6, 30, 66.0, true)]
        [InlineData(80.0, 90.0, 7, 30, 86.0, false)]
        [InlineData(64.0, 65.0, 0, 30, 64.6, false)]
        [InlineData(65.0, 65.0, 0, 30, 65.0, true)]
        [InlineData(120.0, 110.0, 0, 30, 100.0, true)]
        public void StandardWeightedStrategy_BoundaryCases_ReturnsExpectedScoreAndStatus(
            double midterm, double finalScore, int absentSessions, int totalSessions,
            double expectedTotal, bool expectedPassed)
        {
            // Arrange
            var strategy = new StandardWeightedGradingStrategy();

            // Act
            double actualTotal = strategy.CalculateFinalScore(midterm, finalScore);
            bool actualPassed = strategy.IsPassed(actualTotal, absentSessions, totalSessions);

            // Assert
            Assert.Equal(expectedTotal, actualTotal);
            Assert.Equal(expectedPassed, actualPassed);
        }

        [Theory]
        [InlineData(0.0, 69.9, 10, 30, 69.9, false)]
        [InlineData(20.0, 70.0, 8, 30, 70.0, true)]
        [InlineData(50.0, 92.5, 0, 30, 92.5, true)]
        public void CapstoneProjectStrategy_BoundaryCases_ReturnsExpectedScoreAndStatus(
            double midterm, double finalScore, int absentSessions, int totalSessions,
            double expectedTotal, bool expectedPassed)
        {
            // Arrange
            var strategy = new CapstoneProjectGradingStrategy();

            // Act
            double actualTotal = strategy.CalculateFinalScore(midterm, finalScore);
            bool actualPassed = strategy.IsPassed(actualTotal, absentSessions, totalSessions);

            // Assert
            Assert.Equal(expectedTotal, actualTotal);
            Assert.Equal(expectedPassed, actualPassed);
        }

        [Fact]
        public void GradebookEvaluator_SetStrategyAtRuntime_SwitchesCalculationDynamically()
        {
            // Arrange
            var enrollment = new Enrollment { MidtermScore = 40.0, FinalScore = 75.0, IsGradeLocked = false };
            var evaluator = new GradebookEvaluator(new StandardWeightedGradingStrategy());

            // Act 1
            bool standardPassed = evaluator.EvaluateEnrollment(enrollment, absentCount: 2);

            // Act 2
            evaluator.SetStrategy(new CapstoneProjectGradingStrategy());
            bool capstonePassed = evaluator.EvaluateEnrollment(enrollment, absentCount: 2);

            // Assert
            Assert.False(standardPassed);
            Assert.True(capstonePassed);
            Assert.Equal(75.0, enrollment.TotalScore);
            Assert.Equal("Passed", enrollment.AcademicStatus);
        }

        [Fact]
        public void GradebookEvaluator_WhenGradeIsLocked_ReturnsFalseWithoutModifyingScores()
        {
            // Arrange
            var enrollment = new Enrollment
            {
                MidtermScore = 80.0,
                FinalScore = 90.0,
                TotalScore = 86.0,
                AcademicStatus = "Passed",
                IsGradeLocked = true
            };
            var evaluator = new GradebookEvaluator(new StandardWeightedGradingStrategy());

            // Act
            bool result = evaluator.EvaluateEnrollment(enrollment, absentCount: 15);

            // Assert
            Assert.False(result);
            Assert.Equal(86.0, enrollment.TotalScore);
            Assert.Equal("Passed", enrollment.AcademicStatus);
        }
    }
}