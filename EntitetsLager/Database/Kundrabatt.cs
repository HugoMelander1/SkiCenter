using System;
using System.Collections.Generic;

namespace EntitetsLager.Database;

public partial class Kundrabatt
{
    public int KundrabattID { get; set; }

    public int KundID { get; set; }

    public decimal RabattProcent { get; set; }

    public string RabattTyp { get; set; } = null!;

    public DateOnly GiltigFran { get; set; }

    public DateOnly? GiltigTill { get; set; }

    public string? Orsak { get; set; }

    public int? GodkandAvAnvandareID { get; set; }

    public DateTime SkapadDatum { get; set; }

    public bool Aktiv { get; set; }

    public byte[] RowVersion { get; set; } = null!;

    public virtual Anvandare? GodkandAvAnvandare { get; set; }

    public virtual Kund Kund { get; set; } = null!;
}
