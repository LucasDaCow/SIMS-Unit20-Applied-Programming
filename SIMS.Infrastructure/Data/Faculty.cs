using System;
using System.Collections.Generic;

namespace SIMS.Infrastructure.Data;

public partial class Faculty
{
    public int FacultyId { get; set; }

    public string FacultyName { get; set; } = null!;

    public string? Description { get; set; }

    public virtual ICollection<Major> Majors { get; set; } = new List<Major>();
}
