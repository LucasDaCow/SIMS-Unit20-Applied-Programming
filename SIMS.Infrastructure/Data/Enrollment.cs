using System;
using System.Collections.Generic;

namespace SIMS.Infrastructure.Data;

public partial class Enrollment
{
    public int EnrollmentId { get; set; }

    public int? StudentId { get; set; }

    public int? ClassId { get; set; }

    public DateTime? EnrollmentDate { get; set; }

    public double? MidtermScore { get; set; }

    public double? FinalScore { get; set; }

    public string? Status { get; set; }

    public double AttendancePercentage { get; set; }

    public double? TotalScore { get; set; }

    public bool IsGradeLocked { get; set; }

    public string AcademicStatus { get; set; } = null!;

    public bool IsRetake { get; set; }

    public virtual Class? Class { get; set; }

    public virtual Student? Student { get; set; }
}
