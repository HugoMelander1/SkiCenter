using System;
using System.Collections.Generic;

namespace EntitetsLager.Database;

public partial class Uthyrning
{
    public int UthyrningID { get; set; }

    public int BokningsradID { get; set; }

    public DateTime FranDatumTid { get; set; }

    public DateTime TillDatumTid { get; set; }

    public string Status { get; set; } = null!;

    public byte[] RowVersion { get; set; } = null!;

    public virtual Bokningsrad Bokningsrad { get; set; } = null!;

    public virtual ICollection<UthyrdUtrustningsenhet> UthyrdUtrustningsenhets { get; set; } = new List<UthyrdUtrustningsenhet>();
}
