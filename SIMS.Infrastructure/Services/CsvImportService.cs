using CsvHelper;
using CsvHelper.Configuration;
using Microsoft.Data.SqlClient;
using SIMS.Application.DTOs;
using SIMS.Application.Interfaces;
using SIMS.Infrastructure.CsvMapping;
using System.Data;
using System.Globalization;

namespace SIMS.Infrastructure.Services
{
    public class CsvImportService : ICsvImportService
    {
        private readonly string _connectionString = "Server=HYOKOLAPTOP\\SQLEXPRESS;Database=SIMS_Db;Trusted_Connection=True;TrustServerCertificate=True;";

        public async IAsyncEnumerable<StudentCsvDto> ReadCsvStreamAsync(Stream fileStream)
        {
            var config = new CsvConfiguration(CultureInfo.InvariantCulture)
            {
                HasHeaderRecord = true,
                MissingFieldFound = null 
            };

            using var reader = new StreamReader(fileStream);
            using var csv = new CsvReader(reader, config);

            csv.Context.RegisterClassMap<StudentCsvMap>();

            while (await csv.ReadAsync())
            {
                var record = csv.GetRecord<StudentCsvDto>();
                if (record != null)
                {
                    yield return record;
                }
            }
        }

        public async Task<int> BulkInsertStudentsAsync(List<StudentCsvDto> students)
        {
            if (students == null || students.Count == 0) return 0;

            DataTable table = new DataTable();
            table.TableName = "Students";

            table.Columns.Add("StudentCode", typeof(string));
            table.Columns.Add("FullName", typeof(string));
            table.Columns.Add("DateOfBirth", typeof(DateTime));
            table.Columns.Add("Gender", typeof(string));

            foreach (var student in students)
            {
                DateTime dob;
                if (!DateTime.TryParseExact(student.DateOfBirth, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out dob))
                {
                    dob = DateTime.Now;
                }

                table.Rows.Add(
                    student.StudentCode,
                    student.FullName,
                    dob,
                    student.Gender
                );
            }

            using (SqlConnection connection = new SqlConnection(_connectionString))
            {
                await connection.OpenAsync();

                using (SqlBulkCopy bulkCopy = new SqlBulkCopy(connection))
                {
                    bulkCopy.DestinationTableName = "Students";

                    bulkCopy.ColumnMappings.Add("StudentCode", "StudentCode");
                    bulkCopy.ColumnMappings.Add("FullName", "FullName");
                    bulkCopy.ColumnMappings.Add("DateOfBirth", "DateOfBirth");
                    bulkCopy.ColumnMappings.Add("Gender", "Gender");

                    bulkCopy.BatchSize = 10000;

                    await bulkCopy.WriteToServerAsync(table);
                }
            }

            return students.Count;
        }
    }
}