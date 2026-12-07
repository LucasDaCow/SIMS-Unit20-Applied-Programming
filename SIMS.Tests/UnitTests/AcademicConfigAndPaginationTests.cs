using SIMS.Application.Common;
using SIMS.Application.Services;
using Xunit;

namespace SIMS.Tests.UnitTests
{
    public class AcademicConfigAndPaginationTests
    {
        [Fact]
        public void AcademicConfigManager_GetInstance_AlwaysReturnsSameSingletonInstance()
        {
            var instance1 = AcademicConfigManager.GetInstance();
            var instance2 = AcademicConfigManager.GetInstance();

            // Assert
            Assert.Same(instance1, instance2);
            Assert.Equal(30, instance1.GetTotalSessions());
            Assert.Equal(0.20, instance1.GetAbsenceThreshold());
            Assert.Equal(65.0, instance1.GetPassScore());
            Assert.Equal(20, instance1.GetStandardRoomCount());
        }

        [Fact]
        public void PaginatedList_Create_ReturnsAccuratePageSliceAndMetadata()
        {
            // Arrange
            var dataset = Enumerable.Range(1, 100).Select(i => $"SV{i:D6}").ToList();

            // Act
            var page2 = PaginatedList<string>.Create(dataset, pageIndex: 2, pageSize: 20);

            // Assert
            Assert.Equal(100, page2.TotalCount);
            Assert.Equal(5, page2.TotalPages);
            Assert.Equal(2, page2.PageIndex);
            Assert.Equal(20, page2.Count);
            Assert.Equal("SV000021", page2.First());
            Assert.Equal("SV000040", page2.Last());
            Assert.True(page2.HasPreviousPage);
            Assert.True(page2.HasNextPage);
        }

        [Fact]
        public void PaginatedList_OutOfRangePageIndex_ClampsSafelyToValidBounds()
        {
            // Arrange
            var dataset = Enumerable.Range(1, 25).ToList();

            // Act
            var clampedHigh = PaginatedList<int>.Create(dataset, pageIndex: 99, pageSize: 10);
            var clampedLow = PaginatedList<int>.Create(dataset, pageIndex: -5, pageSize: 10);

            // Assert
            Assert.Equal(3, clampedHigh.PageIndex);
            Assert.Equal(5, clampedHigh.Count);
            Assert.False(clampedHigh.HasNextPage);

            Assert.Equal(1, clampedLow.PageIndex);
            Assert.Equal(10, clampedLow.Count);
            Assert.False(clampedLow.HasPreviousPage);
        }
    }
}