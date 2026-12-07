using System;
using System.Collections.Generic;

namespace SIMS.Infrastructure.Data;

public partial class Submission
{
    public int SubmissionId { get; set; }

    public int AssignmentId { get; set; }

    public int StudentId { get; set; }

    public string FileUrl { get; set; } = null!;

    public string? StudentNote { get; set; }

    public DateTime SubmittedAt { get; set; }

    public double? Score { get; set; }

    public string? LecturerFeedback { get; set; }

    public DateTime? GradedAt { get; set; }

    public virtual Assignment Assignment { get; set; } = null!;

    public virtual Student Student { get; set; } = null!;
}
