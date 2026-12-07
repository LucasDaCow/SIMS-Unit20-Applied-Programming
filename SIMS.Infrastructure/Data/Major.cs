using System;
using System.Collections.Generic;

namespace SIMS.Infrastructure.Data;

public partial class Major
{
    public int MajorId { get; set; }

    public string MajorCode { get; set; } = null!;

    public string MajorName { get; set; } = null!;

    public int? FacultyId { get; set; }

    public virtual ICollection<Course> Courses { get; set; } = new List<Course>();

    public virtual Faculty? Faculty { get; set; }

    public virtual ICollection<Student> Students { get; set; } = new List<Student>();
}
