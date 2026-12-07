using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SIMS.Infrastructure.Data;
using System.Security.Claims;
using System.Text.RegularExpressions;

namespace SIMS.Web.Controllers
{
    [Authorize]
    public class ProfileController : Controller
    {
        private readonly AppDbContext _context;
        private readonly IWebHostEnvironment _env;
        private readonly string _accountFilePath;

        public ProfileController(AppDbContext context, IWebHostEnvironment env)
        {
            _context = context;
            _env = env;
            _accountFilePath = Path.Combine(env.ContentRootPath, "portal_accounts_v3.json");
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            string email = (User.FindFirstValue(ClaimTypes.Email) ?? "").ToLower();
            string role = User.FindFirstValue(ClaimTypes.Role) ?? "Student";
            var accounts = AuthController.LoadAccountsFromDisk(_accountFilePath);
            var acc = accounts.FirstOrDefault(a => a.Email.ToLower() == email);

            var meta = AcademicMetaStore.Load(_env);

            ViewBag.UserEmail = email;
            ViewBag.UserRole = role;
            ViewBag.Username = acc?.Username ?? email.Split('@')[0];
            ViewBag.FullName = acc?.FullName ?? User.Identity?.Name ?? "Portal User";
            ViewBag.LastLogin = acc?.LastLoginAt ?? "Current Session";

            if (role == "Student")
            {
                var student = await _context.Students.FirstOrDefaultAsync(s =>
                    (s.AdmissionEmail != null && s.AdmissionEmail.ToLower() == email) ||
                    (acc != null && s.StudentCode == acc.StudentCode));

                if (student != null)
                {
                    meta.Students.TryGetValue(student.StudentId, out var stuMeta);
                    ViewBag.StudentEntity = student;
                    ViewBag.StudentMeta = stuMeta ?? new StudentExtendedMeta { StudentId = student.StudentId };
                }
            }
            else
            {
                meta.StaffProfiles.TryGetValue(email, out var staffMeta);
                ViewBag.StaffMeta = staffMeta ?? new StaffProfileDto
                {
                    Email = email,
                    FullName = ViewBag.FullName,
                    Role = role,
                    StaffCode = role.ToUpper().Substring(0, 3) + "-001",
                    MajorOrDept = role == "Lecturer" ? "Software Engineering" : "Student Services Office (CTSV)"
                };
            }

            return View();
        }

        [HttpPost]
        public async Task<IActionResult> UpdateProfile(string fullName, string phone, string address, string bioOrDegree)
        {
            string email = (User.FindFirstValue(ClaimTypes.Email) ?? "").ToLower();
            string role = User.FindFirstValue(ClaimTypes.Role) ?? "Student";

            var accounts = AuthController.LoadAccountsFromDisk(_accountFilePath);
            var acc = accounts.FirstOrDefault(a => a.Email.ToLower() == email);
            if (acc != null && !string.IsNullOrWhiteSpace(fullName))
            {
                acc.FullName = fullName.Trim();
                AuthController.SaveAccountsToDisk(_accountFilePath, accounts);
            }

            var meta = AcademicMetaStore.Load(_env);

            if (role == "Student")
            {
                var student = await _context.Students.FirstOrDefaultAsync(s =>
                    s.AdmissionEmail != null && s.AdmissionEmail.ToLower() == email);
                if (student != null)
                {
                    if (!string.IsNullOrWhiteSpace(fullName)) student.FullName = fullName.Trim();
                    await _context.SaveChangesAsync();

                    if (!meta.Students.TryGetValue(student.StudentId, out var sm))
                        sm = new StudentExtendedMeta { StudentId = student.StudentId };

                    sm.Phone = phone ?? "";
                    sm.Address = address ?? "";
                    meta.Students[student.StudentId] = sm;
                }
            }
            else
            {
                if (!meta.StaffProfiles.TryGetValue(email, out var stf))
                    stf = new StaffProfileDto { Email = email, Role = role };

                stf.FullName = fullName?.Trim() ?? stf.FullName;
                stf.Phone = phone ?? "";
                stf.OfficeRoom = address ?? "Room A204";
                stf.AcademicDegree = bioOrDegree ?? stf.AcademicDegree;
                meta.StaffProfiles[email] = stf;
            }

            AcademicMetaStore.Save(_env, meta);
            TempData["ProfileSuccess"] = "Your personal profile has been updated successfully!";
            return RedirectToAction("Index");
        }

        [HttpPost]
        public IActionResult ChangeMyPassword(string currentPassword, string newPassword, string confirmPassword)
        {
            string email = (User.FindFirstValue(ClaimTypes.Email) ?? "").ToLower();
            var accounts = AuthController.LoadAccountsFromDisk(_accountFilePath);
            var acc = accounts.FirstOrDefault(a => a.Email.ToLower() == email);

            if (acc == null || acc.Password != currentPassword?.Trim())
            {
                TempData["ProfileError"] = "Current password is incorrect!";
                return RedirectToAction("Index");
            }

            if (newPassword != confirmPassword)
            {
                TempData["ProfileError"] = "New Password and Confirm Password do not match!";
                return RedirectToAction("Index");
            }

            if (string.IsNullOrWhiteSpace(newPassword) || newPassword.Length < 8 ||
                !Regex.IsMatch(newPassword, @"[a-zA-Z]") || !Regex.IsMatch(newPassword, @"[0-9]"))
            {
                TempData["ProfileError"] = "Password must be at least 8 characters and contain both letters and numbers!";
                return RedirectToAction("Index");
            }

            acc.Password = newPassword.Trim();
            acc.InitialRandomPassword = "";
            acc.HasChangedPassword = true;
            AuthController.SaveAccountsToDisk(_accountFilePath, accounts);

            TempData["ProfileSuccess"] = "Password updated successfully!";
            return RedirectToAction("Index");
        }
    }
}