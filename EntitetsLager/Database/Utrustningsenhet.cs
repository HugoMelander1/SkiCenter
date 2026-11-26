using System;
using System.Collections.Generic;

namespace EntitetsLager.Database;

public partial class Utrustningsenhet
{
    public int UtrustningsenhetID { get; set; }

    public int UtrustningstypID { get; set; }

    public string Inventarienummer { get; set; } = null!;

    public short? LangdCm { get; set; }

    public string? Storlek { get; set; }

    public string Status { get; set; } = null!;

    public bool Aktiv { get; set; }

    public byte[] RowVersion { get; set; } = null!;

    public virtual ICollection<UthyrdUtrustningsenhet> UthyrdUtrustningsenhets { get; set; } = new List<UthyrdUtrustningsenhet>();

    public virtual ICollection<Utrustningsstatushistorik> Utrustningsstatushistoriks { get; set; } = new List<Utrustningsstatushistorik>();

    public virtual Utrustningstyp Utrustningstyp { get; set; } = null!;
}
