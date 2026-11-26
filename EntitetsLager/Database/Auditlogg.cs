using System;
using System.Collections.Generic;

namespace EntitetsLager.Database;

public partial class Auditlogg
{
    public long AuditloggID { get; set; }

    public int? AnvandareID { get; set; }

    public DateTime HandelseDatum { get; set; }

    public string Tabellnamn { get; set; } = null!;

    public string PostID { get; set; } = null!;

    public string Atgard { get; set; } = null!;

    public string? GamlaVarden { get; set; }

    public string? NyaVarden { get; set; }

    public string? Kommentar { get; set; }

    public virtual Anvandare? Anvandare { get; set; }
}
