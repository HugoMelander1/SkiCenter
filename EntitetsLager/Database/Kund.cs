using System;
using System.Collections.Generic;

namespace EntitetsLager.Database;

public partial class Kund
{
    public int KundID { get; set; }

    public string Kundnummer { get; set; } = null!;

    public string Kundtyp { get; set; } = null!;

    public string? Adress { get; set; }

    public string? Postnummer { get; set; }

    public string? Ort { get; set; }

    public string? Telefonnummer { get; set; }

    public string? Epost { get; set; }

    public string? Kommentar { get; set; }

    public DateTime SkapadDatum { get; set; }

    public bool Aktiv { get; set; }

    public byte[] RowVersion { get; set; } = null!;

    public virtual ICollection<Bokning> Boknings { get; set; } = new List<Bokning>();

    public virtual Foretagskund? Foretagskund { get; set; }

    public virtual ICollection<Kreditkontroll> Kreditkontrolls { get; set; } = new List<Kreditkontroll>();

    public virtual ICollection<Kundrabatt> Kundrabatts { get; set; } = new List<Kundrabatt>();

    public virtual Privatkund? Privatkund { get; set; }
}
