using System;
using System.Collections.Generic;

namespace EntitetsLager.Database;

public partial class Fakturarad
{
    public int FakturaradID { get; set; }

    public int FaktureringsunderlagID { get; set; }

    public int? BokningsradID { get; set; }

    public int? ArtikelID { get; set; }

    public string Artikelkod { get; set; } = null!;

    public string Beskrivning { get; set; } = null!;

    public decimal Antal { get; set; }

    public decimal Enhetspris { get; set; }

    public decimal RabattProcent { get; set; }

    public decimal RabattBelopp { get; set; }

    public decimal MomsProcent { get; set; }

    public decimal MomsBelopp { get; set; }

    public decimal Radbelopp { get; set; }

    public virtual Artikel? Artikel { get; set; }

    public virtual Bokningsrad? Bokningsrad { get; set; }

    public virtual Faktureringsunderlag Faktureringsunderlag { get; set; } = null!;
}
