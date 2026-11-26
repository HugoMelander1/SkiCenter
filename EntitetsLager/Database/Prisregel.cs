using System;
using System.Collections.Generic;

namespace EntitetsLager.Database;

public partial class Prisregel
{
    public int PrisregelID { get; set; }

    public int ArtikelID { get; set; }

    public decimal Belopp { get; set; }

    public string Prisenhet { get; set; } = null!;

    public DateOnly GiltigFran { get; set; }

    public DateOnly? GiltigTill { get; set; }

    public int? MinAntal { get; set; }

    public int? MaxAntal { get; set; }

    public byte? VeckaFran { get; set; }

    public byte? VeckaTill { get; set; }

    public byte? VeckodagFran { get; set; }

    public byte? VeckodagTill { get; set; }

    public string? Beskrivning { get; set; }

    public bool Aktiv { get; set; }

    public byte[] RowVersion { get; set; } = null!;

    public string? Periodkod { get; set; }

    public virtual Artikel Artikel { get; set; } = null!;

    public virtual ICollection<Bokningsrad> Bokningsrads { get; set; } = new List<Bokningsrad>();
}
