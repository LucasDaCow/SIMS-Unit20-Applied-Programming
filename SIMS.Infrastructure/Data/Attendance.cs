using System;
using System.Collections.Generic;

namespace SIMS.Infrastructure.Data;

public partial class Attendance
{
    public int AttendanceId { get; set; }

    public int ScheduleId { get; set; }

    public int StudentId { get; set; }

    public string Status { get; set; } = null!;

    public DateTime? CheckInTime { get; set; }

    public string? LecturerNote { get; set; }

    public virtual ClassSchedule Schedule { get; set; } = null!;

    public virtual Student Student { get; set; } = null!;
}
