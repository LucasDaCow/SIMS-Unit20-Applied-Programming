using System;
using System.Collections.Generic;

namespace SIMS.Infrastructure.Data;

public partial class Student
{
    public int StudentId { get; set; }

    public string StudentCode { get; set; } = null!;

    public string FullName { get; set; } = null!;

    public DateOnly? DateOfBirth { get; set; }

    public string? Gender { get; set; }

    public string? Address { get; set; }

    public int? MajorId { get; set; }

    public int? UserId { get; set; }

    public string? ApplicationCode { get; set; }

    public string? AdmissionEmail { get; set; }

    public bool IsVerified { get; set; }

    public virtual ICollection<Attendance> Attendances { get; set; } = new List<Attendance>();

    public virtual ICollection<Enrollment> Enrollments { get; set; } = new List<Enrollment>();

    public virtual Major? Major { get; set; }

    public virtual ICollection<ServiceRequest> ServiceRequests { get; set; } = new List<ServiceRequest>();

    public virtual ICollection<Submission> Submissions { get; set; } = new List<Submission>();


    public virtual User? User { get; set; }
}
