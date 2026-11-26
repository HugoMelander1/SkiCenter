using System;
using System.Collections.Generic;

namespace EntitetsLager.Database;

public partial class Kreditkontroll
{
    public int KreditkontrollID { get; set; }

    public int KundID { get; set; }

    public int? BokningID { get; set; }

    public decimal Kreditgrans { get; set; }

    public decimal UtestaendeBelopp { get; set; }

    public decimal BegartBelopp { get; set; }

    public bool Godkand { get; set; }

    public DateTime KontrolleradDatum { get; set; }

    public int? KontrolleradAvID { get; set; }

    public string? Kommentar { get; set; }

    public virtual Bokning? Bokning { get; set; }

    public virtual Anvandare? KontrolleradAv { get; set; }

    public virtual Kund Kund { get; set; } = null!;
}
