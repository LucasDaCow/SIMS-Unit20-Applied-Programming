using CsvHelper.Configuration;
using SIMS.Application.DTOs;

namespace SIMS.Infrastructure.CsvMapping
{
    public class StudentCsvMap : ClassMap<StudentCsvDto>
    {
        public StudentCsvMap()
        {
            // The column names in the CSV file must exactly match the strings below
            Map(m => m.StudentCode).Name("StudentCode");
            Map(m => m.FullName).Name("FullName");
            Map(m => m.DateOfBirth).Name("DateOfBirth");
            Map(m => m.Gender).Name("Gender");
            Map(m => m.MajorCode).Name("MajorCode");
        }
    }
}