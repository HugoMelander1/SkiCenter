using System;
using System.Collections.Generic;

namespace EntitetsLager.Database;

public partial class Foretagskund
{
    public int KundID { get; set; }

    public string Foretagsnamn { get; set; } = null!;

    public string Organisationsnummer { get; set; } = null!;

    public string Kontaktperson { get; set; } = null!;

    public string Kundstatus { get; set; } = null!;

    public decimal? Kreditgrans { get; set; }

    public DateTime? GodkandDatum { get; set; }

    public int? GodkandAvAnvandareID { get; set; }

    public virtual Anvandare? GodkandAvAnvandare { get; set; }

    public virtual Kund Kund { get; set; } = null!;
}
