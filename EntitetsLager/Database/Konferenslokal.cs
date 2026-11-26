using System;
using System.Collections.Generic;

namespace EntitetsLager.Database;

public partial class Konferenslokal
{
    public int KonferenslokalID { get; set; }

    public int KonferenstypID { get; set; }

    public string Lokalkod { get; set; } = null!;

    public string Status { get; set; } = null!;

    public bool Aktiv { get; set; }

    public byte[] RowVersion { get; set; } = null!;

    public virtual ICollection<Konferensreservation> Konferensreservations { get; set; } = new List<Konferensreservation>();

    public virtual Konferenstyp Konferenstyp { get; set; } = null!;
}
