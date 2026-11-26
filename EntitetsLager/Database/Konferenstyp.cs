using System;
using System.Collections.Generic;

namespace EntitetsLager.Database;

public partial class Konferenstyp
{
    public int KonferenstypID { get; set; }

    public int ArtikelID { get; set; }

    public string Namn { get; set; } = null!;

    public int Kapacitet { get; set; }

    public string? Beskrivning { get; set; }

    public bool Aktiv { get; set; }

    public byte[] RowVersion { get; set; } = null!;

    public virtual Artikel Artikel { get; set; } = null!;

    public virtual ICollection<Konferenslokal> Konferenslokals { get; set; } = new List<Konferenslokal>();
}
