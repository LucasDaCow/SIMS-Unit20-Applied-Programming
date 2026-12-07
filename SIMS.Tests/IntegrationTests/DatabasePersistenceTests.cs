using Microsoft.EntityFrameworkCore;
using SIMS.Application.Services;
using SIMS.Infrastructure.Data;
using SIMS.Infrastructure.Services;
using Xunit;

namespace SIMS.Tests.IntegrationTests
{
    public class DatabasePersistenceTests
    {
        private static AppDbContext CreateIsolatedInMemoryContext()
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase($"SIMS_IntegrationDb_{Guid.NewGuid()}")
                .Options;
            return new AppDbContext(options);
        }

        [Fact]
        public async Task GradebookEvaluator_TryUpdateAndSaveScoreAsync_PersistsCalculatedGrade()
        {
            // Arrange
            await using var context = CreateIsolatedInMemoryContext();
            var enrollment = new Enrollment
            {
                StudentId = 1,
                ClassId = 10,
                IsGradeLocked = false,
                AcademicStatus = "Studying"
            };
            context.Enrollments.Add(enrollment);
            await context.SaveChangesAsync();

            var evaluator = new GradebookEvaluator(new StandardWeightedGradingStrategy());

            // Act
            bool updated = await evaluator.TryUpdateAndSaveScoreAsync(
                context, enrollment.EnrollmentId, midterm: 70.0, finalScore: 80.0, absentCount: 3);

            // Assert
            Assert.True(updated);
            var saved = await context.Enrollments.FindAsync(enrollment.EnrollmentId);
            Assert.NotNull(saved);
            Assert.Equal(76.0, saved!.TotalScore);
            Assert.Equal(90.0, saved.AttendancePercentage);
            Assert.Equal("Passed", saved.AcademicStatus);
        }

        [Fact]
        public async Task GradebookEvaluator_TryUpdateAndSaveScoreAsync_WhenLocked_PreventsOverwrite()
        {
            // Arrange
            await using var context = CreateIsolatedInMemoryContext();
            var enrollment = new Enrollment
            {
                StudentId = 2,
                ClassId = 10,
                MidtermScore = 70.0,
                FinalScore = 80.0,
                TotalScore = 76.0,
                AcademicStatus = "Passed",
                IsGradeLocked = true
            };
            context.Enrollments.Add(enrollment);
            await context.SaveChangesAsync();

            var evaluator = new GradebookEvaluator(new StandardWeightedGradingStrategy());

            // Act
            bool updated = await evaluator.TryUpdateAndSaveScoreAsync(
                context, enrollment.EnrollmentId, midterm: 10.0, finalScore: 10.0, absentCount: 20);

            // Assert
            Assert.False(updated);
            var saved = await context.Enrollments.FindAsync(enrollment.EnrollmentId);
            Assert.Equal(70.0, saved!.MidtermScore);
            Assert.Equal(80.0, saved.FinalScore);
            Assert.Equal(76.0, saved.TotalScore);
        }

        [Fact]
        public async Task SystemLogNotifier_SendAsync_PersistsNotificationIntoSystemLogs()
        {
            // Arrange
            await using var context = CreateIsolatedInMemoryContext();
            var notifier = new SystemLogNotifier(context);

            // Act
            bool result = await notifier.SendAsync("ab00001@unicore.edu.vn", "Welcome to UniCore SIMS");

            // Assert
            Assert.True(result);
            var log = await context.SystemLogs.SingleAsync();
            Assert.Equal("Notification", log.LogLevel);
            Assert.Contains("ab00001@unicore.edu.vn", log.Message);
        }

        [Fact]
        public async Task AppDbContext_LargeDatasetPagination_ReturnsCorrectSkipTakeSlice()
        {
            await using var context = CreateIsolatedInMemoryContext();
            var students = Enumerable.Range(1, 500).Select(i => new Student
            {
                StudentCode = $"ST{i:D5}",
                FullName = $"Student Benchmark {i}",
                Gender = i % 2 == 0 ? "Female" : "Male"
            });
            await context.Students.AddRangeAsync(students);
            await context.SaveChangesAsync();

            var page3 = await context.Students
                .AsNoTracking()
                .OrderBy(s => s.StudentCode)
                .Skip(50)
                .Take(25)
                .ToListAsync();

            // Assert
            Assert.Equal(25, page3.Count);
            Assert.Equal("ST00051", page3.First().StudentCode);
            Assert.Equal("ST00075", page3.Last().StudentCode);
        }
    }
}