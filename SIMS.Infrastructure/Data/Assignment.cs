using System;
using System.Collections.Generic;

namespace SIMS.Infrastructure.Data;

public partial class Assignment
{
    public int AssignmentId { get; set; }

    public int ClassId { get; set; }

    public string Title { get; set; } = null!;

    public string? Description { get; set; }

    public string? AttachmentUrl { get; set; }

    public string AssignmentType { get; set; } = null!;

    public DateTime CreatedAt { get; set; }

    public DateTime DueDate { get; set; }

    public DateTime? ExtendedDueDate { get; set; }

    public double MaxScore { get; set; }

    public virtual Class Class { get; set; } = null!;

    public virtual ICollection<Submission> Submissions { get; set; } = new List<Submission>();
}
