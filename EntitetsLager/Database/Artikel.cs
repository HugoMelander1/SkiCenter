using System;
using System.Collections.Generic;

namespace EntitetsLager.Database;

public partial class Artikel
{
    public int ArtikelID { get; set; }

    public string Artikelkod { get; set; } = null!;

    public string Benamning { get; set; } = null!;

    public string Kategori { get; set; } = null!;

    public decimal MomsProcent { get; set; }

    public bool Aktiv { get; set; }

    public byte[] RowVersion { get; set; } = null!;

    public virtual ICollection<Artikelkomponent> ArtikelkomponentKomponentArtikels { get; set; } = new List<Artikelkomponent>();

    public virtual ICollection<Artikelkomponent> ArtikelkomponentPaketArtikels { get; set; } = new List<Artikelkomponent>();

    public virtual Boendetyp? Boendetyp { get; set; }

    public virtual ICollection<Bokningsrad> Bokningsrads { get; set; } = new List<Bokningsrad>();

    public virtual ICollection<Fakturarad> Fakturarads { get; set; } = new List<Fakturarad>();

    public virtual Konferenstyp? Konferenstyp { get; set; }

    public virtual ICollection<Prisregel> Prisregels { get; set; } = new List<Prisregel>();

    public virtual ICollection<Skidskoletillfalle> Skidskoletillfalles { get; set; } = new List<Skidskoletillfalle>();

    public virtual Utrustningstyp? Utrustningstyp { get; set; }
}
