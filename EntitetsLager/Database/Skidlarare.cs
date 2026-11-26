using System;
using System.Collections.Generic;

namespace EntitetsLager.Database;

public partial class Skidlarare
{
    public int SkidlarareID { get; set; }

    public string Namn { get; set; } = null!;

    public string? Telefonnummer { get; set; }

    public string? Epost { get; set; }

    public bool Aktiv { get; set; }

    public byte[] RowVersion { get; set; } = null!;

    public virtual ICollection<Skidskoletillfalle> Skidskoletillfalles { get; set; } = new List<Skidskoletillfalle>();
}
