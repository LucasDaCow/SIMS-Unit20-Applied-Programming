using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SIMS.Infrastructure.Data;
using System.Reflection;
using System.Security.Claims;
using System.Text.Json;

namespace SIMS.Web.Controllers
{
    public class ServiceTicketDto
    {
        public int TicketId { get; set; }
        public string SenderName { get; set; } = "";
        public string SenderEmail { get; set; } = "";
        public string SenderRole { get; set; } = "Student";
        public string RequestCategory { get; set; } = "";
        public string Subject { get; set; } = "";
        public string Details { get; set; } = "";
        public string CreatedAt { get; set; } = "";
        public string Status { get; set; } = "Pending";
        public string StaffResponse { get; set; } = "";
        public string ProcessedBy { get; set; } = "";
        public int? RatingStars { get; set; }
        public string RatingComment { get; set; } = "";
    }

    [Authorize(Roles = "Student,Lecturer,Staff,Admin")]
    public class ServicePortalController : Controller
    {
        private readonly AppDbContext _context;
        private readonly IWebHostEnvironment _environment;
        private readonly string _ticketStorePath;

        public ServicePortalController(AppDbContext context, IWebHostEnvironment environment)
        {
            _context = context;
            _environment = environment;
            _ticketStorePath = Path.Combine(environment.ContentRootPath, "service_tickets.json");
        }

        private static string GetStringProperty(object? target, params string[] names)
        {
            if (target == null) return "";
            foreach (var name in names)
            {
                var property = target.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
                if (property != null)
                {
                    var value = property.GetValue(target)?.ToString();
                    if (!string.IsNullOrEmpty(value)) return value;
                }
            }
            return "";
        }

        private List<ServiceTicketDto> LoadTickets()
        {
            if (System.IO.File.Exists(_ticketStorePath))
            {
                var json = System.IO.File.ReadAllText(_ticketStorePath);
                var list = JsonSerializer.Deserialize<List<ServiceTicketDto>>(json);
                if (list != null) return list;
            }
            return new List<ServiceTicketDto>();
        }

        private void SaveTickets(List<ServiceTicketDto> tickets)
        {
            var json = JsonSerializer.Serialize(tickets, new JsonSerializerOptions { WriteIndented = true });
            System.IO.File.WriteAllText(_ticketStorePath, json);
        }

        [HttpGet]
        public IActionResult Index(string statusFilter = "All")
        {
            var allTickets = LoadTickets().OrderByDescending(t => t.TicketId).ToList();
            string userRole = User.FindFirstValue(ClaimTypes.Role) ?? "Student";
            string userEmail = (User.FindFirstValue(ClaimTypes.Email) ?? "").ToLower();

            ViewBag.StatusFilter = statusFilter;
            ViewBag.TotalCount = allTickets.Count;
            ViewBag.PendingCount = allTickets.Count(t => t.Status == "Pending");
            ViewBag.ApprovedCount = allTickets.Count(t => t.Status == "Approved");

            var rated = allTickets.Where(t => t.RatingStars.HasValue).ToList();
            ViewBag.AvgRating = rated.Any() ? Math.Round(rated.Average(t => t.RatingStars!.Value), 1) : 5.0;

            if (userRole == "Student" || userRole == "Lecturer")
            {
                var myTickets = allTickets.Where(t => t.SenderEmail.ToLower() == userEmail).ToList();
                return View(myTickets);
            }

            if (statusFilter != "All")
            {
                allTickets = allTickets.Where(t => t.Status.Equals(statusFilter, StringComparison.OrdinalIgnoreCase)).ToList();
            }

            return View(allTickets);
        }

        [HttpPost]
        public IActionResult CreateRequest(string requestCategory, string subject, string details)
        {
            if (string.IsNullOrWhiteSpace(subject) || string.IsNullOrWhiteSpace(details))
            {
                TempData["ServiceError"] = "Please enter both Subject and Details.";
                return RedirectToAction("Index");
            }

            var tickets = LoadTickets();
            int nextId = tickets.Any() ? tickets.Max(t => t.TicketId) + 1 : 1001;

            tickets.Add(new ServiceTicketDto
            {
                TicketId = nextId,
                SenderName = User.Identity?.Name ?? "Portal User",
                SenderEmail = User.FindFirstValue(ClaimTypes.Email) ?? "",
                SenderRole = User.FindFirstValue(ClaimTypes.Role) ?? "Student",
                RequestCategory = requestCategory,
                Subject = subject.Trim(),
                Details = details.Trim(),
                CreatedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
                Status = "Pending"
            });

            SaveTickets(tickets);
            TempData["ServiceSuccess"] = "Your service request has been submitted to the Student Services Department.";
            return RedirectToAction("Index");
        }

        [HttpPost]
        [Authorize(Roles = "Staff,Admin")]
        public IActionResult ProcessRequest(int ticketId, string decision, string staffResponse)
        {
            var tickets = LoadTickets();
            var ticket = tickets.FirstOrDefault(t => t.TicketId == ticketId);
            if (ticket != null)
            {
                ticket.Status = decision == "Rejected" ? "Rejected" : "Approved";
                ticket.StaffResponse = string.IsNullOrWhiteSpace(staffResponse)
                    ? $"Your request has been {ticket.Status.ToLower()} by the Student Services Department."
                    : staffResponse.Trim();
                ticket.ProcessedBy = User.FindFirstValue(ClaimTypes.Email) ?? "Student Services Officer";
                SaveTickets(tickets);
                TempData["ServiceSuccess"] = $"Request #{ticketId} has been marked as {ticket.Status}.";
            }
            return RedirectToAction("Index");
        }

        // CLEAR ALL STUDENT AND LECTURER SERVICE REQUESTS
        [HttpPost]
        [Authorize(Roles = "Staff,Admin")]
        public IActionResult ClearAllServiceRequests()
        {
            SaveTickets(new List<ServiceTicketDto>());
            TempData["ServiceSuccess"] = "All student and lecturer service requests have been cleared.";
            return RedirectToAction("Index");
        }

        [HttpPost]
        public IActionResult RateService(int ticketId, int ratingStars, string ratingComment)
        {
            var tickets = LoadTickets();
            var ticket = tickets.FirstOrDefault(t => t.TicketId == ticketId);
            if (ticket != null && ticket.Status != "Pending")
            {
                ticket.RatingStars = Math.Clamp(ratingStars, 1, 5);
                ticket.RatingComment = ratingComment ?? "";
                SaveTickets(tickets);
                TempData["ServiceSuccess"] = "Thank you for submitting your service satisfaction rating.";
            }
            return RedirectToAction("Index");
        }

        [HttpGet]
        [Authorize(Roles = "Staff,Admin")]
        public IActionResult Ratings()
        {
            return View(LoadTickets().OrderByDescending(t => t.TicketId).ToList());
        }

        [HttpGet]
        [Authorize(Roles = "Staff,Admin")]
        public async Task<IActionResult> RetakeRequests()
        {
            var metadata = AcademicMetaStore.Load(_environment);
            var queue = metadata.RetakeQueue.OrderByDescending(r => r.RetakeId).ToList();
            ViewBag.ActiveClasses = await _context.Classes.Include(c => c.Course).ToListAsync();
            return View(queue);
        }

        [HttpPost]
        [Authorize(Roles = "Staff,Admin")]
        public async Task<IActionResult> ProcessRetakeRegistration(int retakeId, int? assignNewClassId, string ctsvNote)
        {
            var metadata = AcademicMetaStore.Load(_environment);
            var retake = metadata.RetakeQueue.FirstOrDefault(r => r.RetakeId == retakeId);

            if (retake != null)
            {
                retake.CtsvNote = ctsvNote ?? "";

                if (assignNewClassId.HasValue && assignNewClassId.Value > 0)
                {
                    var newClass = await _context.Classes.FindAsync(assignNewClassId.Value);
                    if (newClass != null)
                    {
                        bool exists = await _context.Enrollments.AnyAsync(e => e.StudentId == retake.StudentId && e.ClassId == assignNewClassId.Value);
                        if (!exists)
                        {
                            _context.Enrollments.Add(new Enrollment { StudentId = retake.StudentId, ClassId = assignNewClassId.Value });
                            await _context.SaveChangesAsync();
                        }

                        string className = GetStringProperty(newClass, "ClassName", "ClassCode", "Name");
                        retake.Status = "AssignedToClass";
                        retake.AssignedNewClassId = assignNewClassId.Value;
                        retake.AssignedNewClassName = className;
                        TempData["ServiceSuccess"] = $"Student has been enrolled into Retake Class '{className}'.";
                    }
                }
                else
                {
                    retake.Status = "WaitingForClass";
                    TempData["ServiceSuccess"] = "Updated retake request status to 'Waiting for Class Opening'.";
                }

                AcademicMetaStore.Save(_environment, metadata);
            }

            return RedirectToAction("RetakeRequests");
        }

        // CLEAR ALL COURSE RETAKE REQUESTS
        [HttpPost]
        [Authorize(Roles = "Staff,Admin")]
        public IActionResult ClearAllRetakeRequests()
        {
            var metadata = AcademicMetaStore.Load(_environment);
            metadata.RetakeQueue.Clear();
            AcademicMetaStore.Save(_environment, metadata);
            TempData["ServiceSuccess"] = "All course retake registration requests have been cleared.";
            return RedirectToAction("RetakeRequests");
        }
    }
}