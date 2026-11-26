using System;
using System.Collections.Generic;

namespace EntitetsLager.Database;

public partial class Fakturaexport
{
    public int FakturaexportID { get; set; }

    public int FaktureringsunderlagID { get; set; }

    public string Filnamn { get; set; } = null!;

    public string Filformat { get; set; } = null!;

    public DateTime ExporteradDatum { get; set; }

    public int? ExporteradAvAnvandareID { get; set; }

    public string Status { get; set; } = null!;

    public string? Filhash { get; set; }

    public string? Felmeddelande { get; set; }

    public virtual Anvandare? ExporteradAvAnvandare { get; set; }

    public virtual Faktureringsunderlag Faktureringsunderlag { get; set; } = null!;
}
