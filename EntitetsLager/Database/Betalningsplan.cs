using System;
using System.Collections.Generic;

namespace EntitetsLager.Database;

public partial class Betalningsplan
{
    public int BetalningsplanID { get; set; }

    public int BokningID { get; set; }

    public decimal Totalbelopp { get; set; }

    public DateTime SkapadDatum { get; set; }

    public string Status { get; set; } = null!;

    public byte[] RowVersion { get; set; } = null!;

    public virtual ICollection<Betalningspost> Betalningsposts { get; set; } = new List<Betalningspost>();

    public virtual Bokning Bokning { get; set; } = null!;
}
