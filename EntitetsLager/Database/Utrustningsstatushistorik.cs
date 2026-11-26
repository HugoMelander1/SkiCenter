using System;
using System.Collections.Generic;

namespace EntitetsLager.Database;

public partial class Utrustningsstatushistorik
{
    public long UtrustningsstatushistorikID { get; set; }

    public int UtrustningsenhetID { get; set; }

    public string? TidigareStatus { get; set; }

    public string NyStatus { get; set; } = null!;

    public DateTime AndradDatum { get; set; }

    public int? AndradAvAnvandareID { get; set; }

    public string? Kommentar { get; set; }

    public virtual Anvandare? AndradAvAnvandare { get; set; }

    public virtual Utrustningsenhet Utrustningsenhet { get; set; } = null!;
}
