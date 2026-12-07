using System;
using System.Collections.Generic;

namespace SIMS.Infrastructure.Data;

public partial class Class
{
    public int ClassId { get; set; }

    public int? CourseId { get; set; }

    public int? SemesterId { get; set; }

    public int? MaxStudents { get; set; }

    public string? LecturerName { get; set; }

    public string? JoinCode { get; set; }

    public DateTime? GradeLockDate { get; set; }

    public string? LecturerEmail { get; set; }

    public virtual ICollection<Assignment> Assignments { get; set; } = new List<Assignment>();

    public virtual ICollection<ClassSchedule> ClassSchedules { get; set; } = new List<ClassSchedule>();

    public virtual Course? Course { get; set; }

    public virtual ICollection<Enrollment> Enrollments { get; set; } = new List<Enrollment>();

    public virtual Semester? Semester { get; set; }
}
