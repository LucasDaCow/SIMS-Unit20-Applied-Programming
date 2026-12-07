using System;
using System.Collections.Generic;

namespace SIMS.Infrastructure.Data;

public partial class User
{
    public int UserId { get; set; }

    public string Username { get; set; } = null!;

    public string PasswordHash { get; set; } = null!;

    public string Email { get; set; } = null!;

    public bool? IsActive { get; set; }

    public DateTime? CreatedAt { get; set; }

    public string? GoogleId { get; set; }

    public string? PinCode { get; set; }

    public DateTime? PinExpiry { get; set; }

    public virtual ICollection<CsvImportHistory> CsvImportHistories { get; set; } = new List<CsvImportHistory>();

    public virtual ICollection<Student> Students { get; set; } = new List<Student>();

    public virtual ICollection<Role> Roles { get; set; } = new List<Role>();
}
