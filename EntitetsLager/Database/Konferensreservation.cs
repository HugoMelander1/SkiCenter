using System;
using System.Collections.Generic;

namespace EntitetsLager.Database;

public partial class Konferensreservation
{
    public int KonferensreservationID { get; set; }

    public int BokningsradID { get; set; }

    public int KonferenslokalID { get; set; }

    public DateTime FranDatumTid { get; set; }

    public DateTime TillDatumTid { get; set; }

    public int AntalDeltagare { get; set; }

    public string Status { get; set; } = null!;

    public byte[] RowVersion { get; set; } = null!;

    public virtual Bokningsrad Bokningsrad { get; set; } = null!;

    public virtual Konferenslokal Konferenslokal { get; set; } = null!;
}
