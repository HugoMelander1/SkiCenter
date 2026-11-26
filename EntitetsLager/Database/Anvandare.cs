using System;
using System.Collections.Generic;

namespace EntitetsLager.Database;

public partial class Anvandare
{
    public int AnvandareID { get; set; }

    public int RollID { get; set; }

    public string Anvandarnamn { get; set; } = null!;

    public string LosenordHash { get; set; } = null!;

    public string Namn { get; set; } = null!;

    public bool Aktiv { get; set; }

    public DateTime SkapadDatum { get; set; }

    public byte[] RowVersion { get; set; } = null!;

    public virtual ICollection<Auditlogg> Auditloggs { get; set; } = new List<Auditlogg>();

    public virtual ICollection<Betalningspost> Betalningsposts { get; set; } = new List<Betalningspost>();

    public virtual ICollection<Betalningsstatushistorik> Betalningsstatushistoriks { get; set; } = new List<Betalningsstatushistorik>();

    public virtual ICollection<Bokning> Boknings { get; set; } = new List<Bokning>();

    public virtual ICollection<Bokningsstatushistorik> Bokningsstatushistoriks { get; set; } = new List<Bokningsstatushistorik>();

    public virtual ICollection<Fakturaexport> Fakturaexports { get; set; } = new List<Fakturaexport>();

    public virtual ICollection<Faktureringsunderlag> Faktureringsunderlags { get; set; } = new List<Faktureringsunderlag>();

    public virtual ICollection<Foretagskund> Foretagskunds { get; set; } = new List<Foretagskund>();

    public virtual ICollection<Kreditkontroll> Kreditkontrolls { get; set; } = new List<Kreditkontroll>();

    public virtual ICollection<Kundrabatt> Kundrabatts { get; set; } = new List<Kundrabatt>();

    public virtual Roll Roll { get; set; } = null!;

    public virtual ICollection<Utrustningsstatushistorik> Utrustningsstatushistoriks { get; set; } = new List<Utrustningsstatushistorik>();
}
