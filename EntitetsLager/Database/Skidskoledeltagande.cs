using System;
using System.Collections.Generic;

namespace EntitetsLager.Database;

public partial class Skidskoledeltagande
{
    public int SkidskoledeltagandeID { get; set; }

    public int SkidskoletillfalleID { get; set; }

    public int DeltagareID { get; set; }

    public int BokningsradID { get; set; }

    public string Status { get; set; } = null!;

    public byte[] RowVersion { get; set; } = null!;

    public virtual Bokningsrad Bokningsrad { get; set; } = null!;

    public virtual Deltagare Deltagare { get; set; } = null!;

    public virtual Skidskoletillfalle Skidskoletillfalle { get; set; } = null!;
}
