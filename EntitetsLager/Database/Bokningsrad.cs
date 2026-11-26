using System;
using System.Collections.Generic;

namespace EntitetsLager.Database;

public partial class Bokningsrad
{
    public int BokningsradID { get; set; }

    public int BokningID { get; set; }

    public int ArtikelID { get; set; }

    public int? PrisregelID { get; set; }

    public string Radtyp { get; set; } = null!;

    public string Beskrivning { get; set; } = null!;

    public decimal Antal { get; set; }

    public decimal Enhetspris { get; set; }

    public decimal MomsProcent { get; set; }

    public decimal RabattProcent { get; set; }

    public decimal RabattBelopp { get; set; }

    public decimal? Radbelopp { get; set; }

    public DateTime PrisRegistreratDatum { get; set; }

    public string Status { get; set; } = null!;

    public byte[] RowVersion { get; set; } = null!;

    public virtual Artikel Artikel { get; set; } = null!;

    public virtual Boendereservation? Boendereservation { get; set; }

    public virtual Bokning Bokning { get; set; } = null!;

    public virtual ICollection<Fakturarad> Fakturarads { get; set; } = new List<Fakturarad>();

    public virtual Konferensreservation? Konferensreservation { get; set; }

    public virtual Prisregel? Prisregel { get; set; }

    public virtual ICollection<Skidskoledeltagande> Skidskoledeltagandes { get; set; } = new List<Skidskoledeltagande>();

    public virtual Uthyrning? Uthyrning { get; set; }
}
