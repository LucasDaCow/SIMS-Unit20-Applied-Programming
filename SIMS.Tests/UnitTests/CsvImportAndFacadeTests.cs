using Microsoft.EntityFrameworkCore;
using Moq;
using SIMS.Application.DTOs;
using SIMS.Application.Interfaces;
using SIMS.Infrastructure.Data;
using SIMS.Infrastructure.Services;
using System.Text;
using Xunit;

namespace SIMS.Tests.UnitTests
{
    public class CsvImportAndFacadeTests
    {
        private static async IAsyncEnumerable<StudentCsvDto> ToAsyncStream(IEnumerable<StudentCsvDto> items)
        {
            await Task.Yield();
            foreach (var item in items)
            {
                yield return item;
            }
        }

        private static AppDbContext CreateInMemoryContext()
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase($"SIMS_FacadeTest_{Guid.NewGuid()}")
                .Options;
            return new AppDbContext(options);
        }

        [Fact]
        public async Task CsvImportService_ReadCsvStreamAsync_StreamsRecordsFromMemoryStream()
        {
            // Arrange
            string csvContent =
                "StudentCode,FullName,DateOfBirth,Gender,MajorCode\n" +
                "SV000001,Nguyen Van An,2005-01-15,Male,SE\n" +
                "SV000002,Tran Thi Binh,2005-06-20,Female,GD\n";

            await using var stream = new MemoryStream(Encoding.UTF8.GetBytes(csvContent));
            var service = new CsvImportService();
            var records = new List<StudentCsvDto>();

            // Act
            await foreach (var dto in service.ReadCsvStreamAsync(stream))
            {
                records.Add(dto);
            }

            // Assert
            Assert.Equal(2, records.Count);
            Assert.Equal("SV000001", records[0].StudentCode);
            Assert.Equal("Nguyen Van An", records[0].FullName);
            Assert.Equal("SE", records[0].MajorCode);
            Assert.Equal("SV000002", records[1].StudentCode);
            Assert.Equal("GD", records[1].MajorCode);
        }

        [Fact]
        public async Task CsvImportService_BulkInsertStudentsAsync_EmptyListReturnsZero()
        {
            // Arrange
            var service = new CsvImportService();

            // Act
            int inserted = await service.BulkInsertStudentsAsync(new List<StudentCsvDto>());

            // Assert
            Assert.Equal(0, inserted);
        }

        [Fact]
        public async Task StudentAdmissionFacade_ExecuteImport_FiltersInvalidRowsSavesHistoryAndNotifies()
        {
            // Arrange
            var sampleRows = new List<StudentCsvDto>
            {
                new() { StudentCode = "SV1001", FullName = "Le Minh Tuan", DateOfBirth = "2005-03-10", Gender = "Male", MajorCode = "SE" },
                new() { StudentCode = "SV1002", FullName = "", DateOfBirth = "2005-04-12", Gender = "Female", MajorCode = "DM" },
                new() { StudentCode = "SV1003", FullName = "Pham Thu Ha", DateOfBirth = "2005-08-22", Gender = "Female", MajorCode = "GD" }
            };

            int capturedBatchCount = 0;
            var mockCsv = new Mock<ICsvImportService>();
            mockCsv.Setup(s => s.ReadCsvStreamAsync(It.IsAny<Stream>()))
                   .Returns(ToAsyncStream(sampleRows));
            mockCsv.Setup(s => s.BulkInsertStudentsAsync(It.IsAny<List<StudentCsvDto>>()))
                   .Callback<List<StudentCsvDto>>(batch => capturedBatchCount += batch.Count)
                   .ReturnsAsync((List<StudentCsvDto> batch) => batch.Count);

            var mockNotifier = new Mock<INotificationService>();
            mockNotifier.Setup(n => n.SendAsync(It.IsAny<string>(), It.IsAny<string>()))
                        .ReturnsAsync(true);

            await using var dbContext = CreateInMemoryContext();
            var facade = new StudentAdmissionFacade(mockCsv.Object, mockNotifier.Object, dbContext);

            // Act
            await using var dummyStream = new MemoryStream();
            var history = await facade.ExecuteAdmissionImportAsync(dummyStream, "intake_k9.csv", adminId: null);

            // Assert
            Assert.Equal(3, history.TotalRows);
            Assert.Equal(2, history.SuccessRows);
            Assert.Equal(1, history.FailedRows);
            Assert.Equal(2, capturedBatchCount);
            Assert.Equal(1, await dbContext.CsvImportHistories.CountAsync());

            mockCsv.Verify(s => s.BulkInsertStudentsAsync(It.IsAny<List<StudentCsvDto>>()), Times.Once);
            mockNotifier.Verify(
                n => n.SendAsync("admin@unicore.edu.vn", It.Is<string>(m => m.Contains("intake_k9.csv"))),
                Times.Once);
        }

        [Fact]
        public async Task StudentAdmissionFacade_DispatchBulkCredentialsAsync_CallsNotificationPerValidStudent()
        {
            // Arrange
            var mockCsv = new Mock<ICsvImportService>();
            var mockNotifier = new Mock<INotificationService>();
            mockNotifier.Setup(n => n.SendAsync(It.IsAny<string>(), It.IsAny<string>()))
                        .ReturnsAsync(true);

            await using var dbContext = CreateInMemoryContext();
            var facade = new StudentAdmissionFacade(mockCsv.Object, mockNotifier.Object, dbContext);

            var students = new List<StudentCsvDto>
            {
                new() { StudentCode = "AB00001", FullName = "Student One" },
                new() { StudentCode = "", FullName = "Invalid Blank Code" },
                new() { StudentCode = "AB00002", FullName = "Student Two" }
            };

            // Act
            int sentCount = await facade.DispatchBulkCredentialsAsync(students);

            // Assert
            Assert.Equal(2, sentCount);
            mockNotifier.Verify(n => n.SendAsync("ab00001@unicore.edu.vn", It.IsAny<string>()), Times.Once);
            mockNotifier.Verify(n => n.SendAsync("ab00002@unicore.edu.vn", It.IsAny<string>()), Times.Once);
        }

        [Fact]
        public async Task SmtpEmailService_MissingCredentials_ReturnsFalseSafely()
        {
            // Arrange
            var smtpAdapter = new SmtpEmailService(senderEmail: "", senderPassword: "");

            // Act
            bool sent = await smtpAdapter.SendAsync("student@unicore.edu.vn", "Test message");

            // Assert
            Assert.False(sent);
        }
    }
}