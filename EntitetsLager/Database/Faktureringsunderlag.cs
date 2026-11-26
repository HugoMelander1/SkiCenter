using System;
using System.Collections.Generic;

namespace EntitetsLager.Database;

public partial class Faktureringsunderlag
{
    public int FaktureringsunderlagID { get; set; }

    public int BokningID { get; set; }

    public string Underlagsnummer { get; set; } = null!;

    public int Version { get; set; }

    public DateTime SkapadDatum { get; set; }

    public int? SkapadAvAnvandareID { get; set; }

    public string Status { get; set; } = null!;

    public decimal RabattTotal { get; set; }

    public decimal MomsTotal { get; set; }

    public decimal Totalbelopp { get; set; }

    public byte[] RowVersion { get; set; } = null!;

    // Kunduppgifter vid skapandet. Null på äldre underlag utan ögonblicksbild.
    public int? KundIDSnapshot { get; set; }

    public string? KundnummerSnapshot { get; set; }

    public string? KundtypSnapshot { get; set; }

    public string? KundnamnSnapshot { get; set; }

    public string? OrganisationsnummerSnapshot { get; set; }

    public string? KontaktpersonSnapshot { get; set; }

    public string? AdressSnapshot { get; set; }

    public string? PostnummerSnapshot { get; set; }

    public string? OrtSnapshot { get; set; }

    public string? EpostSnapshot { get; set; }

    public string? TelefonnummerSnapshot { get; set; }
    public virtual Bokning Bokning { get; set; } = null!;

    public virtual ICollection<Fakturaexport> Fakturaexports { get; set; } = new List<Fakturaexport>();

    public virtual ICollection<Fakturarad> Fakturarads { get; set; } = new List<Fakturarad>();

    public virtual Anvandare? SkapadAvAnvandare { get; set; }
}
