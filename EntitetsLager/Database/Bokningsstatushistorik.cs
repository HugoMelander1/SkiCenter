using System;
using System.Collections.Generic;

namespace EntitetsLager.Database;

public partial class Bokningsstatushistorik
{
    public long BokningsstatushistorikID { get; set; }

    public int BokningID { get; set; }

    public string? TidigareStatus { get; set; }

    public string NyStatus { get; set; } = null!;

    public DateTime AndradDatum { get; set; }

    public int? AndradAvAnvandareID { get; set; }

    public string? Kommentar { get; set; }

    public virtual Anvandare? AndradAvAnvandare { get; set; }

    public virtual Bokning Bokning { get; set; } = null!;
}
