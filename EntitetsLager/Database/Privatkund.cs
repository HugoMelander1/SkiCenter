using System;
using System.Collections.Generic;

namespace EntitetsLager.Database;

public partial class Privatkund
{
    public int KundID { get; set; }

    public string Fornamn { get; set; } = null!;

    public string Efternamn { get; set; } = null!;

    public decimal Kreditgrans { get; set; }

    public virtual Kund Kund { get; set; } = null!;
}
