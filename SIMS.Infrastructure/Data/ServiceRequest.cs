using System;
using System.Collections.Generic;

namespace SIMS.Infrastructure.Data;

public partial class ServiceRequest
{
    public int RequestId { get; set; }

    public int ServiceTypeId { get; set; }

    public int? StudentId { get; set; }

    public int? ClassId { get; set; }

    public string RequesterEmail { get; set; } = null!;

    public string RequestContent { get; set; } = null!;

    public string? AttachmentUrl { get; set; }

    public string Status { get; set; } = null!;

    public string? StaffResponse { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? ResolvedAt { get; set; }

    public int? Rating { get; set; }

    public string? FeedbackComment { get; set; }

    public virtual ServiceType ServiceType { get; set; } = null!;

    public virtual Student? Student { get; set; }
}
