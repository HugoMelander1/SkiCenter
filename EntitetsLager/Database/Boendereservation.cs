using System;
using System.Collections.Generic;

namespace EntitetsLager.Database;

public partial class Boendereservation
{
    public int BoendereservationID { get; set; }

    public int BokningsradID { get; set; }

    public int BoendeenhetID { get; set; }

    public DateTime FranDatumTid { get; set; }

    public DateTime TillDatumTid { get; set; }

    public int AntalGaster { get; set; }

    public DateTime? IncheckningsDatumTid { get; set; }

    public DateTime? UtcheckningsDatumTid { get; set; }

    public DateTime? StadadDatumTid { get; set; }

    public string Status { get; set; } = null!;

    public byte[] RowVersion { get; set; } = null!;

    public virtual Boendeenhet Boendeenhet { get; set; } = null!;

    public virtual Bokningsrad Bokningsrad { get; set; } = null!;
}
