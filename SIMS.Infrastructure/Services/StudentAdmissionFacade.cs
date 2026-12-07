using SIMS.Application.DTOs;
using SIMS.Application.Interfaces;
using SIMS.Application.Services;
using SIMS.Infrastructure.Data;

namespace SIMS.Infrastructure.Services
{
    public class StudentAdmissionFacade
    {
        private const int BatchSize = 10000;
        private readonly ICsvImportService _csvImportService;
        private readonly INotificationService _notificationService;
        private readonly AppDbContext _dbContext;
        private readonly AcademicConfigManager _config;

        public StudentAdmissionFacade(
            ICsvImportService csvImportService,
            INotificationService notificationService,
            AppDbContext dbContext)
        {
            _csvImportService = csvImportService;
            _notificationService = notificationService;
            _dbContext = dbContext;
            _config = AcademicConfigManager.GetInstance();
        }

        public async Task<CsvImportHistory> ExecuteAdmissionImportAsync(
            Stream fileStream,
            string fileName,
            int? adminId = null)
        {
            var currentBatch = new List<StudentCsvDto>(BatchSize);
            int totalRows = 0;
            int successRows = 0;
            int failedRows = 0;

            await foreach (var dto in _csvImportService.ReadCsvStreamAsync(fileStream))
            {
                totalRows++;

                if (string.IsNullOrWhiteSpace(dto.StudentCode) || string.IsNullOrWhiteSpace(dto.FullName))
                {
                    failedRows++;
                    continue;
                }

                currentBatch.Add(dto);

                if (currentBatch.Count >= BatchSize)
                {
                    successRows += await _csvImportService.BulkInsertStudentsAsync(currentBatch);
                    currentBatch.Clear();
                }
            }

            if (currentBatch.Count > 0)
            {
                successRows += await _csvImportService.BulkInsertStudentsAsync(currentBatch);
                currentBatch.Clear();
            }

            var history = new CsvImportHistory
            {
                FileName = string.IsNullOrWhiteSpace(fileName) ? "unknown.csv" : fileName,
                ImportDate = DateTime.UtcNow,
                TotalRows = totalRows,
                SuccessRows = successRows,
                FailedRows = failedRows,
                ImportedBy = (adminId.HasValue && adminId.Value > 0) ? adminId : null
            };

            _dbContext.CsvImportHistories.Add(history);
            await _dbContext.SaveChangesAsync();

            await _notificationService.SendAsync(
                "admin@unicore.edu.vn",
                $"CSV Import '{history.FileName}' completed: {successRows}/{totalRows} succeeded, {failedRows} failed (Standard Sessions/Course: {_config.GetTotalSessions()}).");

            return history;
        }

        public async Task<int> DispatchBulkCredentialsAsync(List<StudentCsvDto> students)
        {
            if (students == null || students.Count == 0) return 0;

            int sentCount = 0;
            foreach (var student in students)
            {
                if (string.IsNullOrWhiteSpace(student.StudentCode)) continue;

                string email = $"{student.StudentCode.Trim().ToLowerInvariant()}@unicore.edu.vn";
                bool sent = await _notificationService.SendAsync(
                    email,
                    $"Welcome {student.FullName}! Your SIMS account ({student.StudentCode}) is ready.");

                if (sent) sentCount++;
            }

            return sentCount;
        }
    }
}