using System;
using System.Collections.Generic;

namespace EntitetsLager.Database;

public partial class Bokning
{
    public int BokningID { get; set; }

    public string Bokningsnummer { get; set; } = null!;

    public int KundID { get; set; }

    public int SkapadAvAnvandareID { get; set; }

    public DateTime SkapadDatum { get; set; }

    public DateTime SenastAndradDatum { get; set; }

    public string Bokningsstatus { get; set; } = null!;

    public bool Avbestallningsskydd { get; set; }

    public string? Kommentar { get; set; }

    public byte[] RowVersion { get; set; } = null!;

    public virtual Betalningsplan? Betalningsplan { get; set; }

    public virtual ICollection<Bokningsrad> Bokningsrads { get; set; } = new List<Bokningsrad>();

    public virtual ICollection<Bokningsstatushistorik> Bokningsstatushistoriks { get; set; } = new List<Bokningsstatushistorik>();

    public virtual ICollection<Deltagare> Deltagares { get; set; } = new List<Deltagare>();

    public virtual ICollection<Faktureringsunderlag> Faktureringsunderlags { get; set; } = new List<Faktureringsunderlag>();

    public virtual ICollection<Kreditkontroll> Kreditkontrolls { get; set; } = new List<Kreditkontroll>();

    public virtual Kund Kund { get; set; } = null!;

    public virtual Anvandare SkapadAvAnvandare { get; set; } = null!;
}
