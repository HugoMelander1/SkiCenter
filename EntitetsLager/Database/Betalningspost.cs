using System;
using System.Collections.Generic;

namespace EntitetsLager.Database;

public partial class Betalningspost
{
    public int BetalningspostID { get; set; }

    public int BetalningsplanID { get; set; }

    public string Typ { get; set; } = null!;

    public decimal Belopp { get; set; }

    public DateOnly Forfallodatum { get; set; }

    public string Status { get; set; } = null!;

    public DateTime? BetaldDatum { get; set; }

    public string? ExternReferens { get; set; }

    public int? RegistreradAvID { get; set; }

    public string? Kommentar { get; set; }

    public byte[] RowVersion { get; set; } = null!;

    public virtual Betalningsplan Betalningsplan { get; set; } = null!;

    public virtual ICollection<Betalningsstatushistorik> Betalningsstatushistoriks { get; set; } = new List<Betalningsstatushistorik>();

    public virtual Anvandare? RegistreradAv { get; set; }
}
