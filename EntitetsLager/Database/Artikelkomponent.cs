using System;
using System.Collections.Generic;

namespace EntitetsLager.Database;

public partial class Artikelkomponent
{
    public int PaketArtikelID { get; set; }

    public int KomponentArtikelID { get; set; }

    public int Antal { get; set; }

    public virtual Artikel KomponentArtikel { get; set; } = null!;

    public virtual Artikel PaketArtikel { get; set; } = null!;
}
