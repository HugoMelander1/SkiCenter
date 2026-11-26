using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EntitetsLager.Database;

// Tillägg till den scaffoldade entiteten. Behåll Uthyrning.cs.
public partial class Uthyrning
{
    [MaxLength(20)]
    public string? Ekonomihantering { get; set; }

    public int? DirektbetalningspostID { get; set; }

    [ForeignKey(nameof(DirektbetalningspostID))]
    public virtual Betalningspost? Direktbetalningspost { get; set; }

    public int? EkonomihanteringAvID { get; set; }

    [ForeignKey(nameof(EkonomihanteringAvID))]
    public virtual Anvandare? EkonomihanteringAv { get; set; }

    [Column(TypeName = "datetime2(0)")]
    public DateTime? EkonomihanteringDatum { get; set; }

    public Guid? EkonomibegaranID { get; set; }
}
