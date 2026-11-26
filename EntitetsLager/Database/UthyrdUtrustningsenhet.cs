using System;
using System.Collections.Generic;

namespace EntitetsLager.Database;

public partial class UthyrdUtrustningsenhet
{
    public int UthyrningID { get; set; }

    public int UtrustningsenhetID { get; set; }

    public string Status { get; set; } = null!;

    public DateTime? UtlamnadDatumTid { get; set; }

    public DateTime? AterlamnadDatumTid { get; set; }

    public virtual Uthyrning Uthyrning { get; set; } = null!;

    public virtual Utrustningsenhet Utrustningsenhet { get; set; } = null!;
}
