using System.Net;
using System.Net.Mail;
using System.Text.Json;

namespace SIMS.Web.Controllers
{
    public class CourseMaterialFileDto
    {
        public string FileId { get; set; } = Guid.NewGuid().ToString("N");
        public string FileName { get; set; } = "";
        public string FileUrl { get; set; } = "";
        public string UploadedAt { get; set; } = "";
    }

    public class ClassSessionSlotDto
    {
        public int SessionNumber { get; set; }
        public string SessionDate { get; set; } = "";
        public string DayOfWeekName { get; set; } = "";
        public string TimeSlot { get; set; } = "";
        public string RoomNumber { get; set; } = "";
        public bool IsToday { get; set; }
        public bool IsCurrentSlotTime { get; set; }
        public bool HasReachedSessionTime { get; set; }
    }

    public class DispatchedEmailRecord
    {
        public string EmailId { get; set; } = Guid.NewGuid().ToString("N");
        public string RecipientEmail { get; set; } = "";
        public string RecipientName { get; set; } = "";
        public string RecipientRole { get; set; } = "";
        public string Subject { get; set; } = "";
        public string HtmlBody { get; set; } = "";
        public string SentAt { get; set; } = "";
        public string DeliveryStatus { get; set; } = "";
    }

    public class StudentExtendedMeta
    {
        public int StudentId { get; set; }
        public string Major { get; set; } = "Software Engineering";
        public string IntakeCohort { get; set; } = "K1";
        public string FixedClassName { get; set; } = "";
        public int IntakeYear { get; set; } = 2026;
        public bool IsSupplementary { get; set; } = false;
        public string EnrolledSemester { get; set; } = "Fall 2026";
        public string TermDuration { get; set; } = "3 Months 2 Weeks (14 Weeks)";
        public int CurrentSemester { get; set; } = 1;
        public string Phone { get; set; } = "";
        public string Address { get; set; } = "Da Nang, Vietnam";
        public string AcademicStatus { get; set; } = "Active";
        public bool IsSuspended { get; set; } = false;
        public string CeremonyNote { get; set; } = "";
    }

    public class StaffProfileDto
    {
        public string Email { get; set; } = "";
        public string StaffCode { get; set; } = "";
        public string FullName { get; set; } = "";
        public string Role { get; set; } = "Lecturer";
        public string MajorOrDept { get; set; } = "Software Engineering";
        public string AcademicDegree { get; set; } = "Master of Science";
        public string Phone { get; set; } = "0905 123 456";
        public string OfficeRoom { get; set; } = "Room A204";
        public string Bio { get; set; } = "Faculty member at UniCore International College.";
        public bool IsSuspended { get; set; } = false;
    }

    public class CourseExtendedMeta
    {
        public int CourseId { get; set; }
        public string Major { get; set; } = "Software Engineering";
        public int SemesterNumber { get; set; } = 1;
        public string SyllabusUrl { get; set; } = "";
        public string LectureMaterialFileName { get; set; } = "";
        public string LectureMaterialUrl { get; set; } = "";
        public string AsmBriefFileName { get; set; } = "";
        public string AsmBriefUrl { get; set; } = "";
        public List<CourseMaterialFileDto> LectureFiles { get; set; } = new();
        public List<CourseMaterialFileDto> AssignmentFiles { get; set; } = new();
        public string AdminFinalDeadline { get; set; } = "2026-12-20";
    }

    public class ClassExtendedMeta
    {
        public int ClassId { get; set; }
        public string Major { get; set; } = "Software Engineering";
        public string TargetCohort { get; set; } = "K1";
        public string FixedClassName { get; set; } = "";
        public string SemesterName { get; set; } = "Fall 2026";
        public string TermDuration { get; set; } = "3 Months 2 Weeks (14 Weeks)";
        public string LecturerEmail { get; set; } = "";
        public string JoinCode { get; set; } = "";
        public string RoomNumber { get; set; } = "Room 001";
        public string TimeSlot { get; set; } = "Slot 1 (07:15 - 09:15)";
        public string DayPattern { get; set; } = "Monday, Wednesday, Friday";
        public string StartDate { get; set; } = "2026-09-07";
        public string ScheduleInfo { get; set; } = "Monday, Wednesday, Friday | Slot 1 (07:15 - 09:15) | Room 001";
        public string GradeLockDate { get; set; } = "2026-12-20";
        public string MidtermDeadline { get; set; } = "2026-11-10";
        public string LecturerAdjustedDeadline { get; set; } = "";
        public List<int> JoinedStudentIds { get; set; } = new();
    }

    public class RetakeRegistrationDto
    {
        public int RetakeId { get; set; }
        public int StudentId { get; set; }
        public string StudentCode { get; set; } = "";
        public string StudentName { get; set; } = "";
        public string StudentEmail { get; set; } = "";
        public int CourseId { get; set; }
        public string CourseCode { get; set; } = "";
        public string CourseName { get; set; } = "";
        public int OldClassId { get; set; }
        public string OldClassName { get; set; } = "";
        public string FailReason { get; set; } = "";
        public string RequestedAt { get; set; } = "";
        public string Status { get; set; } = "PendingCTSV";
        public int? AssignedNewClassId { get; set; }
        public string AssignedNewClassName { get; set; } = "";
        public string CtsvNote { get; set; } = "";
    }

    public class AcademicMetaContainer
    {
        public int NextBatchCohortNumber { get; set; } = 1;
        public string ActiveTermDuration { get; set; } = "3 Months 2 Weeks (14 Weeks + Break)";
        public string SenderEmailAddress { get; set; } = "";
        public string SenderApplicationPassword { get; set; } = "";
        public Dictionary<int, StudentExtendedMeta> Students { get; set; } = new();
        public Dictionary<string, StaffProfileDto> StaffProfiles { get; set; } = new();
        public Dictionary<int, CourseExtendedMeta> Courses { get; set; } = new();
        public Dictionary<int, ClassExtendedMeta> Classes { get; set; } = new();
        public List<RetakeRegistrationDto> RetakeQueue { get; set; } = new();
        public List<DispatchedEmailRecord> DispatchedEmails { get; set; } = new();
    }

    public static class AcademicMetaStore
    {
        public const int MinimumStudentsPerClass = 30;
        public const int DefaultFixedClassCapacity = 35;

        public static readonly string[] FourMajors = new[]
        {
            "Software Engineering",
            "Graphic & UI/UX Design",
            "Digital Marketing & Business",
            "Semiconductor & IoT Engineering"
        };

        public static readonly string[] Cohorts = new[]
        {
            "K1", "K2", "K3", "K4", "K5", "K6", "K7", "K8"
        };

        public static readonly string[] FourIntakes = Cohorts;

        public static readonly string[] ThreeSemesters = new[]
        {
            "Spring", "Summer", "Fall"
        };

        public static readonly string[] TermDurations = new[]
        {
            "4 Months (16 Teaching Weeks)",
            "3 Months 2 Weeks (14 Weeks + 2 Weeks Break)",
            "3 Months 1 Week (13 Weeks + 3 Weeks Break)"
        };

        public static readonly string[] TwentyRooms = Enumerable.Range(1, 20)
            .Select(number => $"Room {number:D3}")
            .ToArray();

        public static readonly string[] FiveTimeSlots = new[]
        {
            "Slot 1 (07:15 - 09:15)",
            "Slot 2 (09:25 - 11:25)",
            "Slot 3 (12:00 - 14:00)",
            "Slot 4 (14:10 - 16:10)",
            "Slot 5 (16:20 - 18:20)"
        };

        public static readonly string[] WeeklyDayPatterns = new[]
        {
            "Monday, Wednesday, Friday",
            "Tuesday, Thursday, Saturday"
        };

        public static string GetMajorShortCode(string? major)
        {
            if (string.IsNullOrWhiteSpace(major)) return "SE";
            if (major.Contains("Graphic", StringComparison.OrdinalIgnoreCase)) return "GD";
            if (major.Contains("Marketing", StringComparison.OrdinalIgnoreCase)) return "DM";
            if (major.Contains("Semiconductor", StringComparison.OrdinalIgnoreCase)) return "SI";
            return "SE";
        }

        public static string BuildFixedClassName(string? cohort, string? major, int classIndexOneBased)
        {
            string cleanCohort = string.IsNullOrWhiteSpace(cohort) ? "K1" : cohort.Trim().ToUpper();
            string majorCode = GetMajorShortCode(major);
            return $"{cleanCohort}-{majorCode}-{classIndexOneBased:D2}";
        }

        public static string GetCohortCodePrefix(string? cohort)
        {
            if (string.IsNullOrWhiteSpace(cohort)) return "AB";
            string normalized = cohort.Trim().ToUpper();
            if (normalized.StartsWith("K") && int.TryParse(normalized.Substring(1), out int cohortNumber) && cohortNumber >= 1)
            {
                int offset = (cohortNumber - 1) % 25;
                char firstChar = (char)('A' + offset);
                char secondChar = (char)('B' + offset);
                return $"{firstChar}{secondChar}";
            }
            return "AB";
        }

        public static string GenerateNextSequentialStudentCode(string? cohort, IEnumerable<string> existingStudentCodes)
        {
            string prefix = GetCohortCodePrefix(cohort);
            int maxSequenceNumber = 0;

            foreach (var code in existingStudentCodes)
            {
                if (string.IsNullOrWhiteSpace(code)) continue;
                string trimmed = code.Trim().ToUpper();

                if (trimmed.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && trimmed.Length > prefix.Length)
                {
                    string numericPart = trimmed.Substring(prefix.Length);
                    if (int.TryParse(numericPart, out int parsedNumber) && parsedNumber > maxSequenceNumber)
                    {
                        maxSequenceNumber = parsedNumber;
                    }
                }
            }

            return $"{prefix}{(maxSequenceNumber + 1):D5}";
        }

        public static bool IsValidCohortSequentialCode(string? studentCode, string? cohort)
        {
            if (string.IsNullOrWhiteSpace(studentCode)) return false;
            string prefix = GetCohortCodePrefix(cohort);
            string trimmed = studentCode.Trim().ToUpper();

            if (!trimmed.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) || trimmed.Length != prefix.Length + 5)
                return false;

            return int.TryParse(trimmed.Substring(prefix.Length), out int seq) && seq > 0;
        }

        public static string BuildCredentialEmailHtml(
            string fullName,
            string role,
            string email,
            string username,
            string initialRandomPassword,
            string loginPageUrl,
            string additionalInfo)
        {
            string displayRole = role == "Staff" ? "Student Services Officer" : role;
            return $@"
<div style='font-family: Segoe UI, Arial, sans-serif; max-width: 600px; margin: 0 auto; border: 1px solid #e2e8f0; border-radius: 14px; overflow: hidden; background-color: #ffffff;'>
    <div style='background: #0f172a; color: #ffffff; padding: 22px 28px;'>
        <div style='font-size: 11px; font-weight: 700; text-transform: uppercase; color: #38bdf8;'>UniCore International College</div>
        <h3 style='margin: 4px 0 0; font-size: 20px;'>Portal Login Credentials</h3>
    </div>
    <div style='padding: 24px 28px; color: #1e293b; line-height: 1.5;'>
        <p style='margin-top: 0;'>Dear <strong>{fullName}</strong>,</p>
        <div style='background-color: #f8fafc; border: 1px solid #cbd5e1; border-radius: 10px; padding: 16px; margin: 18px 0;'>
            <div style='margin-bottom: 8px;'><strong>Role:</strong> {displayRole}</div>
            {(string.IsNullOrEmpty(additionalInfo) ? "" : $"<div style='margin-bottom: 8px;'><strong>Class / Assignment:</strong> {additionalInfo}</div>")}
            <div style='margin-bottom: 8px;'><strong>Email:</strong> <code>{email}</code></div>
            <div style='margin-bottom: 8px;'><strong>Username / Code:</strong> <code>{username}</code></div>
            <div style='margin-bottom: 8px;'><strong>Initial Password:</strong> <code style='font-weight: 800; color: #b45309;'>{initialRandomPassword}</code></div>
            <div><strong>Portal Link:</strong> <a href='{loginPageUrl}'>{loginPageUrl}</a></div>
        </div>
        <div style='text-align: center; margin-top: 22px;'>
            <a href='{loginPageUrl}' style='display: inline-block; background: #0284c7; color: #ffffff; text-decoration: none; font-weight: 700; padding: 12px 28px; border-radius: 50px;'>
                Sign In to Portal
            </a>
        </div>
    </div>
</div>";
        }

        public static async Task<bool> SendWelcomeCredentialEmailAsync(
            AcademicMetaContainer container,
            string recipientEmail,
            string recipientName,
            string role,
            string username,
            string initialRandomPassword,
            string loginPageUrl,
            string additionalInfo = "")
        {
            string subject = $"[UniCore Portal] Login Credentials for {recipientName} ({username})";
            string htmlBody = BuildCredentialEmailHtml(recipientName, role, recipientEmail, username, initialRandomPassword, loginPageUrl, additionalInfo);

            bool deliveredViaMailServer = false;
            string statusMessage = "Archived";

            if (!string.IsNullOrWhiteSpace(container.SenderEmailAddress) &&
                !string.IsNullOrWhiteSpace(container.SenderApplicationPassword))
            {
                try
                {
                    string cleanPassword = container.SenderApplicationPassword.Replace(" ", "").Trim();
                    using var smtpClient = new SmtpClient("smtp.gmail.com", 587)
                    {
                        EnableSsl = true,
                        UseDefaultCredentials = false,
                        Credentials = new NetworkCredential(container.SenderEmailAddress.Trim(), cleanPassword),
                        Timeout = 8000
                    };

                    using var mailMessage = new MailMessage
                    {
                        From = new MailAddress(container.SenderEmailAddress.Trim(), "UniCore Administration"),
                        Subject = subject,
                        Body = htmlBody,
                        IsBodyHtml = true
                    };
                    mailMessage.To.Add(recipientEmail.Trim());

                    await smtpClient.SendMailAsync(mailMessage);
                    deliveredViaMailServer = true;
                    statusMessage = "Sent";
                }
                catch (Exception ex)
                {
                    statusMessage = $"Archived ({ex.Message})";
                }
            }

            container.DispatchedEmails ??= new List<DispatchedEmailRecord>();
            container.DispatchedEmails.RemoveAll(e => e.RecipientEmail.Equals(recipientEmail, StringComparison.OrdinalIgnoreCase));
            container.DispatchedEmails.Insert(0, new DispatchedEmailRecord
            {
                EmailId = Guid.NewGuid().ToString("N"),
                RecipientEmail = recipientEmail,
                RecipientName = recipientName,
                RecipientRole = role,
                Subject = subject,
                HtmlBody = htmlBody,
                SentAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                DeliveryStatus = statusMessage
            });

            return deliveredViaMailServer;
        }

        public static void EnsureConflictFreeSchedules(IWebHostEnvironment environment, AcademicMetaContainer container, IEnumerable<int> activeClassIds)
        {
            var distinctWeeklyCombinations = new List<(string DayPattern, string TimeSlot)>();
            foreach (var pattern in WeeklyDayPatterns)
            {
                foreach (var slot in FiveTimeSlots)
                {
                    distinctWeeklyCombinations.Add((pattern, slot));
                }
            }

            var usedScheduleKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var usedRoomSlotKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            bool modified = false;

            int index = 0;
            foreach (var classId in activeClassIds.OrderBy(id => id))
            {
                if (!container.Classes.TryGetValue(classId, out var classMeta))
                {
                    classMeta = new ClassExtendedMeta { ClassId = classId };
                    container.Classes[classId] = classMeta;
                    modified = true;
                }

                if (string.IsNullOrEmpty(classMeta.DayPattern) || !WeeklyDayPatterns.Contains(classMeta.DayPattern))
                {
                    classMeta.DayPattern = distinctWeeklyCombinations[index % distinctWeeklyCombinations.Count].DayPattern;
                    modified = true;
                }

                if (string.IsNullOrEmpty(classMeta.TimeSlot) || !FiveTimeSlots.Contains(classMeta.TimeSlot))
                {
                    classMeta.TimeSlot = distinctWeeklyCombinations[index % distinctWeeklyCombinations.Count].TimeSlot;
                    modified = true;
                }

                if (string.IsNullOrEmpty(classMeta.RoomNumber) || !TwentyRooms.Contains(classMeta.RoomNumber))
                {
                    classMeta.RoomNumber = TwentyRooms[index % TwentyRooms.Length];
                    modified = true;
                }

                if (string.IsNullOrEmpty(classMeta.StartDate))
                {
                    classMeta.StartDate = "2026-09-07";
                    modified = true;
                }

                string timeKey = $"{classMeta.DayPattern}|{classMeta.TimeSlot}";
                string roomKey = $"{classMeta.DayPattern}|{classMeta.TimeSlot}|{classMeta.RoomNumber}";

                if (usedScheduleKeys.Contains(timeKey) || usedRoomSlotKeys.Contains(roomKey))
                {
                    for (int attempt = 0; attempt < distinctWeeklyCombinations.Count; attempt++)
                    {
                        var candidate = distinctWeeklyCombinations[(index + attempt) % distinctWeeklyCombinations.Count];
                        string candidateTimeKey = $"{candidate.DayPattern}|{candidate.TimeSlot}";
                        if (!usedScheduleKeys.Contains(candidateTimeKey))
                        {
                            classMeta.DayPattern = candidate.DayPattern;
                            classMeta.TimeSlot = candidate.TimeSlot;
                            classMeta.RoomNumber = TwentyRooms[(index + attempt) % TwentyRooms.Length];
                            timeKey = candidateTimeKey;
                            roomKey = $"{classMeta.DayPattern}|{classMeta.TimeSlot}|{classMeta.RoomNumber}";
                            modified = true;
                            break;
                        }
                    }
                }

                usedScheduleKeys.Add(timeKey);
                usedRoomSlotKeys.Add(roomKey);

                string expectedScheduleInfo = $"{classMeta.DayPattern} | {classMeta.TimeSlot} | {classMeta.RoomNumber}";
                if (classMeta.ScheduleInfo != expectedScheduleInfo)
                {
                    classMeta.ScheduleInfo = expectedScheduleInfo;
                    modified = true;
                }

                index++;
            }

            if (modified) Save(environment, container);
        }

        public static (TimeOnly StartTime, TimeOnly EndTime) ParseSlotTimeRange(string timeSlot)
        {
            if (timeSlot.StartsWith("Slot 1", StringComparison.OrdinalIgnoreCase))
                return (new TimeOnly(7, 15), new TimeOnly(9, 15));
            if (timeSlot.StartsWith("Slot 2", StringComparison.OrdinalIgnoreCase))
                return (new TimeOnly(9, 25), new TimeOnly(11, 25));
            if (timeSlot.StartsWith("Slot 3", StringComparison.OrdinalIgnoreCase))
                return (new TimeOnly(12, 0), new TimeOnly(14, 0));
            if (timeSlot.StartsWith("Slot 4", StringComparison.OrdinalIgnoreCase))
                return (new TimeOnly(14, 10), new TimeOnly(16, 10));

            return (new TimeOnly(16, 20), new TimeOnly(18, 20));
        }

        public static List<ClassSessionSlotDto> GenerateThirtySessions(ClassExtendedMeta? classMeta, int classId)
        {
            string room = !string.IsNullOrEmpty(classMeta?.RoomNumber) ? classMeta.RoomNumber : TwentyRooms[(classId > 0 ? classId - 1 : 0) % 20];
            string slot = !string.IsNullOrEmpty(classMeta?.TimeSlot) ? classMeta.TimeSlot : FiveTimeSlots[(classId > 0 ? classId - 1 : 0) % 5];
            string pattern = !string.IsNullOrEmpty(classMeta?.DayPattern) ? classMeta.DayPattern : WeeklyDayPatterns[(classId > 0 ? classId - 1 : 0) % 2];
            string startStr = !string.IsNullOrEmpty(classMeta?.StartDate) ? classMeta.StartDate : "2026-09-07";

            if (!DateOnly.TryParse(startStr, out DateOnly currentDate))
                currentDate = new DateOnly(2026, 9, 7);

            var targetDays = pattern.Contains("Tuesday", StringComparison.OrdinalIgnoreCase)
                ? new[] { DayOfWeek.Tuesday, DayOfWeek.Thursday, DayOfWeek.Saturday }
                : new[] { DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday };

            var (slotStart, slotEnd) = ParseSlotTimeRange(slot);
            DateTime now = DateTime.Now;
            DateOnly today = DateOnly.FromDateTime(now);
            TimeOnly currentTime = TimeOnly.FromDateTime(now);

            var sessions = new List<ClassSessionSlotDto>();
            int safetyCounter = 0;

            while (sessions.Count < 30 && safetyCounter < 200)
            {
                if (targetDays.Contains(currentDate.DayOfWeek))
                {
                    bool isToday = currentDate == today;
                    bool isCurrentSlot = isToday && currentTime >= slotStart && currentTime <= slotEnd;
                    bool hasReached = currentDate < today || (isToday && currentTime >= slotStart);

                    sessions.Add(new ClassSessionSlotDto
                    {
                        SessionNumber = sessions.Count + 1,
                        SessionDate = currentDate.ToString("yyyy-MM-dd"),
                        DayOfWeekName = currentDate.DayOfWeek.ToString(),
                        TimeSlot = slot,
                        RoomNumber = room,
                        IsToday = isToday,
                        IsCurrentSlotTime = isCurrentSlot,
                        HasReachedSessionTime = hasReached
                    });
                }
                currentDate = currentDate.AddDays(1);
                safetyCounter++;
            }

            return sessions;
        }

        public static (string SemesterName, string DateRange, int Year) GetRealTimeSemester(DateTime now)
        {
            int month = now.Month;
            int year = now.Year;

            if (month >= 1 && month <= 4)
                return ($"Spring {year}", $"January {year} - April {year}", year);
            if (month >= 5 && month <= 8)
                return ($"Summer {year}", $"May {year} - August {year}", year);

            return ($"Fall {year}", $"September {year} - December {year}", year);
        }

        private static string GetFilePath(IWebHostEnvironment environment)
            => Path.Combine(environment.ContentRootPath, "unicore_academic_meta.json");

        public static AcademicMetaContainer Load(IWebHostEnvironment environment)
        {
            string path = GetFilePath(environment);
            if (File.Exists(path))
            {
                var json = File.ReadAllText(path);
                var data = JsonSerializer.Deserialize<AcademicMetaContainer>(json);
                if (data != null) return data;
            }
            return new AcademicMetaContainer();
        }

        public static void Save(IWebHostEnvironment environment, AcademicMetaContainer container)
        {
            string path = GetFilePath(environment);
            var json = JsonSerializer.Serialize(container, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(path, json);
        }
    }
}