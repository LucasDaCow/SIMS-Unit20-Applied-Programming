using System;
using System.Collections.Generic;

namespace SIMS.Infrastructure.Data;

public partial class Course
{
    public int CourseId { get; set; }

    public string CourseCode { get; set; } = null!;

    public string CourseName { get; set; } = null!;

    public int Credits { get; set; }

    public int? MajorId { get; set; }

    public string? SyllabusUrl { get; set; }

    public string? MaterialsUrl { get; set; }

    public string? Description { get; set; }


    public virtual ICollection<Class> Classes { get; set; } = new List<Class>();

    public virtual Major? Major { get; set; }
}
