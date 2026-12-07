using System;
using System.Collections.Generic;

namespace SIMS.Infrastructure.Data;

public partial class SystemLog
{
    public int LogId { get; set; }

    public string? LogLevel { get; set; }

    public string? Message { get; set; }

    public DateTime? CreatedAt { get; set; }
}
