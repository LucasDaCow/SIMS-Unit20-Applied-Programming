using SIMS.Application.DTOs;

namespace SIMS.Application.Interfaces
{
    public interface ICsvImportService
    {
        IAsyncEnumerable<StudentCsvDto> ReadCsvStreamAsync(Stream fileStream);

        Task<int> BulkInsertStudentsAsync(List<StudentCsvDto> students);
    }
}