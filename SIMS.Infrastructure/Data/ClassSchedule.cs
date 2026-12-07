using System;
using System.Collections.Generic;

namespace SIMS.Infrastructure.Data;

public partial class ClassSchedule
{
    public int ScheduleId { get; set; }

    public int ClassId { get; set; }

    public DateOnly SessionDate { get; set; }

    public int SlotNumber { get; set; }

    public TimeOnly StartTime { get; set; }

    public TimeOnly EndTime { get; set; }

    public string Room { get; set; } = null!;

    public string SessionType { get; set; } = null!;

    public string? Note { get; set; }

    public virtual ICollection<Attendance> Attendances { get; set; } = new List<Attendance>();

    public virtual Class Class { get; set; } = null!;
}
