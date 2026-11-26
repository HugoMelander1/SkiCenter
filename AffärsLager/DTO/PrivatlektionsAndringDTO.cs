using System;
using System.Collections.Generic;

namespace AffärsLager.DTO;

public sealed record PrivatlektionsAndringDTO
{
    public int BokningID { get; init; }
    public int BokningsradID { get; init; }
    public int SkidskoletillfalleID { get; init; }
    public int SkidlarareID { get; init; }

    public string Bokningsnummer { get; init; } = string.Empty;

    public DateTime StartDatumTid { get; init; }
    public DateTime SlutDatumTid { get; init; }

    public decimal Lektionsbelopp { get; init; }

    public IReadOnlyList<string> Deltagarnamn { get; init; }
        = Array.Empty<string>();

    public int AntalDeltagare => Deltagarnamn.Count;

    public byte[] RowVersion { get; init; } = Array.Empty<byte>();

    public byte[] TillfalleRowVersion { get; init; } = Array.Empty<byte>();

    public string Pass =>
        StartDatumTid.TimeOfDay == TimeSpan.FromHours(8)
            ? "FM"
            : StartDatumTid.TimeOfDay == TimeSpan.FromHours(13)
                ? "EM"
                : string.Empty;
}