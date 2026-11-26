using System;
using System.Collections.Generic;

namespace EntitetsLager.Database;

public partial class Roll
{
    public int RollID { get; set; }

    public string Namn { get; set; } = null!;

    public bool HarFullAtkomst { get; set; }

    public string? Beskrivning { get; set; }

    public virtual ICollection<Anvandare> Anvandares { get; set; } = new List<Anvandare>();
}
