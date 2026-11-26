using System;
using System.Collections.Generic;

namespace EntitetsLager.Database;

public partial class Skidskoletillfalle
{
    public int SkidskoletillfalleID { get; set; }

    public int SkidlarareID { get; set; }

    public int ArtikelID { get; set; }

    public DateTime StartDatumTid { get; set; }

    public DateTime SlutDatumTid { get; set; }

    public string Typ { get; set; } = null!;

    public string Niva { get; set; } = null!;

    public byte MaxDeltagare { get; set; }

    public string Status { get; set; } = null!;

    public byte[] RowVersion { get; set; } = null!;

    public virtual Artikel Artikel { get; set; } = null!;

    public virtual Skidlarare Skidlarare { get; set; } = null!;

    public virtual ICollection<Skidskoledeltagande> Skidskoledeltagandes { get; set; } = new List<Skidskoledeltagande>();
}
