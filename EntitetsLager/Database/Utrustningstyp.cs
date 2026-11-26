using System;
using System.Collections.Generic;

namespace EntitetsLager.Database;

public partial class Utrustningstyp
{
    public int UtrustningstypID { get; set; }

    public int ArtikelID { get; set; }

    public string Namn { get; set; } = null!;

    public string Kategori { get; set; } = null!;

    public bool Aktiv { get; set; }

    public byte[] RowVersion { get; set; } = null!;

    public virtual Artikel Artikel { get; set; } = null!;

    public virtual ICollection<Utrustningsenhet> Utrustningsenhets { get; set; } = new List<Utrustningsenhet>();
}
