using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SIMS.Application.DTOs;
using SIMS.Application.Interfaces;
using SIMS.Web.Models;
using System.Diagnostics;

namespace SIMS.Web.Controllers
{
    public class HomeController : Controller
    {
        private readonly ICsvImportService _csvService;

        public HomeController(ICsvImportService csvService)
        {
            _csvService = csvService;
        }

        public IActionResult Index()
        {
            return View();
        }

        [HttpPost]
        public async Task<IActionResult> UploadCsv(IFormFile file)
        {
            if (file == null || file.Length == 0)
            {
                ViewBag.Message = "Please select a CSV file!";
                return View("Index");
            }

            try
            {
                var students = new List<StudentCsvDto>();

                await foreach (var student in _csvService.ReadCsvStreamAsync(file.OpenReadStream()))
                {
                    students.Add(student);
                }

                var count = await _csvService.BulkInsertStudentsAsync(students);

                ViewBag.Message = $"Success! {count} students have been added to the database.";
            }
            catch (Exception ex)
            {
                ViewBag.Message = $"Error: {ex.Message}";
            }

            return View("Index");
        }
        public IActionResult GenerateCsv()
        {
            var builder = new System.Text.StringBuilder();
            builder.AppendLine("StudentCode,FullName,DateOfBirth,Gender,MajorCode");

            var random = new Random();
            string[] genders = { "Man", "Woman" };
            string[] majors = { "SE", "AI", "MKT", "GD" }; 

            for (int i = 1; i <= 100000; i++)
            {
                string studentCode = "SV" + i.ToString("D6"); 
                string fullName = "Sinh Vien Test " + i;
                DateTime dob = new DateTime(random.Next(2000, 2005), random.Next(1, 13), random.Next(1, 28));
                string gender = genders[random.Next(genders.Length)];
                string majorCode = majors[random.Next(majors.Length)];

                builder.AppendLine($"{studentCode},{fullName},{dob:yyyy-MM-dd},{gender},{majorCode}");
            }

            byte[] fileBytes = System.Text.Encoding.UTF8.GetBytes(builder.ToString());
            return File(fileBytes, "text/csv", "BigDataset_100k_Students.csv");
        }
        public IActionResult Privacy()
        {
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
        [HttpPost]
        public IActionResult SetLanguage(string culture, string returnUrl)
        {
            Response.Cookies.Append(
                CookieRequestCultureProvider.DefaultCookieName,
                CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(culture)),
                new CookieOptions { Expires = DateTimeOffset.UtcNow.AddYears(1) }
            );
            return LocalRedirect(returnUrl ?? "/");
        }
    }
}