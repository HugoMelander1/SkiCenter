using System;
using System.Collections.Generic;

namespace EntitetsLager.Database;

public partial class Deltagare
{
    public int DeltagareID { get; set; }

    public int BokningID { get; set; }

    public string Fornamn { get; set; } = null!;

    public string Efternamn { get; set; } = null!;

    public DateOnly? Fodelsedatum { get; set; }

    public string? Kommentar { get; set; }

    public virtual Bokning Bokning { get; set; } = null!;

    public virtual ICollection<Skidskoledeltagande> Skidskoledeltagandes { get; set; } = new List<Skidskoledeltagande>();
}
