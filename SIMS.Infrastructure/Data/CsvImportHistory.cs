using System;
using System.Collections.Generic;

namespace SIMS.Infrastructure.Data;

public partial class CsvImportHistory
{
    public int ImportId { get; set; }

    public string FileName { get; set; } = null!;

    public DateTime? ImportDate { get; set; }

    public int TotalRows { get; set; }

    public int SuccessRows { get; set; }

    public int FailedRows { get; set; }

    public int? ImportedBy { get; set; }

    public virtual User? ImportedByNavigation { get; set; }
}
