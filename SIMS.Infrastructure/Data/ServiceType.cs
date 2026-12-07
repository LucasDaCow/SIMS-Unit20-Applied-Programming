using System;
using System.Collections.Generic;

namespace SIMS.Infrastructure.Data;

public partial class ServiceType
{
    public int ServiceTypeId { get; set; }

    public string ServiceName { get; set; } = null!;

    public string TargetRole { get; set; } = null!;

    public decimal Fee { get; set; }

    public int ProcessingDays { get; set; }

    public virtual ICollection<ServiceRequest> ServiceRequests { get; set; } = new List<ServiceRequest>();
}
