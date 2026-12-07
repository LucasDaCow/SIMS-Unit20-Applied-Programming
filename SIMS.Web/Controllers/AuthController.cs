using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using SIMS.Infrastructure.Data;
using System.Security.Claims;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace SIMS.Web.Controllers
{
    public class PortalAccount
    {
        public string Email { get; set; } = "";
        public string Username { get; set; } = "";
        public string FullName { get; set; } = "";
        public string Role { get; set; } = "Student"; // Admin, Lecturer, Staff, Student
        public string StudentCode { get; set; } = "";
        public int? StudentId { get; set; }
        public string Password { get; set; } = "";
        public string InitialRandomPassword { get; set; } = "";
        public bool HasChangedPassword { get; set; } = false;
        public bool IsSuspended { get; set; } = false;
        public string LastLoginAt { get; set; } = "";
    }

    public class AuthController : Controller
    {
        private readonly AppDbContext _context;
        private readonly string _accountFilePath;

        public AuthController(AppDbContext context, IWebHostEnvironment env)
        {
            _context = context;
            _accountFilePath = Path.Combine(env.ContentRootPath, "portal_accounts_v3.json");
        }

        public static List<PortalAccount> LoadAccountsFromDisk(string filePath)
        {
            if (System.IO.File.Exists(filePath))
            {
                var json = System.IO.File.ReadAllText(filePath);
                var list = JsonSerializer.Deserialize<List<PortalAccount>>(json);
                if (list != null && list.Count > 0) return list;
            }

            var defaultAccounts = new List<PortalAccount>
            {
                new PortalAccount
                {
                    Email = "admin@btec.edu.vn",
                    Username = "admin",
                    FullName = "System Administrator",
                    Role = "Admin",
                    Password = "Admin123",
                    HasChangedPassword = true,
                    IsSuspended = false
                },
                new PortalAccount
                {
                    Email = "phananhkiet837@gmail.com",
                    Username = "BD01023",
                    StudentCode = "BD01023",
                    FullName = "Phan Anh Kiệt",
                    Role = "Student",
                    StudentId = 1,
                    Password = "Rnd@2026",
                    InitialRandomPassword = "Rnd@2026",
                    HasChangedPassword = false,
                    IsSuspended = false
                },
                new PortalAccount
                {
                    Email = "giangvien@btec.edu.vn",
                    Username = "lecturer01",
                    FullName = "Mr. Nguyen Van A (Lecturer)",
                    Role = "Lecturer",
                    Password = "Lec@8899",
                    InitialRandomPassword = "Lec@8899",
                    HasChangedPassword = false,
                    IsSuspended = false
                },
                new PortalAccount
                {
                    Email = "ctsv@btec.edu.vn",
                    Username = "ctsv01",
                    FullName = "CTSV Support Officer",
                    Role = "Staff",
                    Password = "Ctsv@5566",
                    InitialRandomPassword = "Ctsv@5566",
                    HasChangedPassword = false,
                    IsSuspended = false
                }
            };

            SaveAccountsToDisk(filePath, defaultAccounts);
            return defaultAccounts;
        }

        public static void SaveAccountsToDisk(string filePath, List<PortalAccount> accounts)
        {
            var json = JsonSerializer.Serialize(accounts, new JsonSerializerOptions { WriteIndented = true });
            System.IO.File.WriteAllText(filePath, json);
        }

        private bool IsValidPasswordRule(string password, out string errorMessage)
        {
            errorMessage = "";
            if (string.IsNullOrWhiteSpace(password) || password.Length < 8)
            {
                errorMessage = "Password must be at least 8 characters long!";
                return false;
            }
            if (!Regex.IsMatch(password, @"[a-zA-Z]"))
            {
                errorMessage = "Password must contain at least one letter (A-Z, a-z)!";
                return false;
            }
            if (!Regex.IsMatch(password, @"[0-9]"))
            {
                errorMessage = "Password must contain at least one number (0-9)!";
                return false;
            }
            return true;
        }

        private async Task SignInUserAsync(PortalAccount acc)
        {
            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.Name, acc.FullName),
                new Claim(ClaimTypes.Email, acc.Email),
                new Claim(ClaimTypes.Role, acc.Role)
            };

            if (acc.StudentId.HasValue)
            {
                claims.Add(new Claim("StudentId", acc.StudentId.Value.ToString()));
            }

            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            var principal = new ClaimsPrincipal(identity);

            await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal);
        }

        private IActionResult RedirectByRole(string role)
        {
            return role switch
            {
                "Admin" => RedirectToAction("Dashboard", "Admin"),
                "Lecturer" => RedirectToAction("Index", "LecturerPortal"),
                "Staff" => RedirectToAction("Index", "ServicePortal"),
                "Student" => RedirectToAction("Dashboard", "StudentPortal"),
                _ => RedirectToAction("Index", "Home")
            };
        }

        [HttpGet]
        public IActionResult Login()
        {
            return View();
        }

        [HttpPost]
        public async Task<IActionResult> Login(string loginInput, string password)
        {
            if (string.IsNullOrWhiteSpace(loginInput) || string.IsNullOrWhiteSpace(password))
            {
                ViewBag.Error = "Please enter your Email/Username and Password!";
                return View();
            }

            string input = loginInput.Trim().ToLower();
            var accounts = LoadAccountsFromDisk(_accountFilePath);

            var acc = accounts.FirstOrDefault(a =>
                a.Email.ToLower() == input ||
                a.Username.ToLower() == input ||
                (!string.IsNullOrEmpty(a.StudentCode) && a.StudentCode.ToLower() == input));

            if (acc == null)
            {
                ViewBag.Error = "Account not found! Only accounts provisioned by Admin can sign in.";
                return View();
            }

            if (acc.IsSuspended)
            {
                ViewBag.Error = $"ACCOUNT SUSPENDED: The account '{acc.Email}' has been temporarily suspended by the System Administrator.";
                return View();
            }

            if (acc.Password != password.Trim())
            {
                ViewBag.Error = "Incorrect password! Please check your credentials.";
                return View();
            }

            if (!acc.HasChangedPassword && acc.Role != "Admin")
            {
                ViewBag.Email = acc.Email;
                ViewBag.FullName = acc.FullName;
                ViewBag.Role = acc.Role;
                ViewBag.Username = acc.Username;
                return View("ForceChangePassword");
            }

            acc.LastLoginAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            SaveAccountsToDisk(_accountFilePath, accounts);

            await SignInUserAsync(acc);
            return RedirectByRole(acc.Role);
        }

        [HttpPost]
        public async Task<IActionResult> CompleteForceChangePassword(string email, string newUsername, string newPassword, string confirmPassword)
        {
            var accounts = LoadAccountsFromDisk(_accountFilePath);
            var acc = accounts.FirstOrDefault(a => a.Email.Equals(email?.Trim(), StringComparison.OrdinalIgnoreCase));

            if (acc == null) return RedirectToAction("Login");

            ViewBag.Email = acc.Email;
            ViewBag.FullName = acc.FullName;
            ViewBag.Role = acc.Role;
            ViewBag.Username = newUsername;

            if (newPassword != confirmPassword)
            {
                ViewBag.Error = "Confirm Password does not match your New Password!";
                return View("ForceChangePassword");
            }

            if (!IsValidPasswordRule(newPassword, out string ruleError))
            {
                ViewBag.Error = ruleError;
                return View("ForceChangePassword");
            }

            if (newPassword.Trim() == acc.InitialRandomPassword)
            {
                ViewBag.Error = "Your new password must be different from the initial random password!";
                return View("ForceChangePassword");
            }

            if (!string.IsNullOrWhiteSpace(newUsername))
            {
                acc.Username = newUsername.Trim();
            }

            acc.Password = newPassword.Trim();
            acc.InitialRandomPassword = "";
            acc.HasChangedPassword = true;
            acc.LastLoginAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm");

            SaveAccountsToDisk(_accountFilePath, accounts);

            if (acc.Role == "Student")
            {
                var student = _context.Students.FirstOrDefault(s =>
                    (s.AdmissionEmail != null && s.AdmissionEmail.ToLower() == acc.Email.ToLower()) ||
                    s.StudentCode == acc.StudentCode);
                if (student != null)
                {
                    student.IsVerified = true;
                    await _context.SaveChangesAsync();
                    acc.StudentId = student.StudentId;
                }
            }

            await SignInUserAsync(acc);
            return RedirectByRole(acc.Role);
        }

        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction("Login");
        }

        public IActionResult AccessDenied()
        {
            return Content("ACCESS DENIED: You do not have permission to view this page.");
        }
    }
}