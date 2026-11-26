using System;
using System.Collections.Generic;

namespace EntitetsLager.Database;

public partial class Boendeenhet
{
    public int BoendeenhetID { get; set; }

    public int BoendetypID { get; set; }

    public string Enhetskod { get; set; } = null!;

    public string Status { get; set; } = null!;

    public bool Aktiv { get; set; }

    public byte[] RowVersion { get; set; } = null!;

    public virtual ICollection<Boendereservation> Boendereservations { get; set; } = new List<Boendereservation>();

    public virtual Boendetyp Boendetyp { get; set; } = null!;
}
