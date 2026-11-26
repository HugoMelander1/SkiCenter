using System;

namespace EntitetsLager.Database;

public class Bekraftelse
{
    public int BekraftelseID { get; set; }
    public string Bokningsnummer { get; set; } = string.Empty;
    public string KundEpost { get; set; } = string.Empty;
    public string Amne { get; set; } = string.Empty;
    public string Meddelande { get; set; } = string.Empty;
    public DateTime SkickatDatum { get; set; } = DateTime.UtcNow;
    public string Typ { get; set; } = "Bokning"; // "Bokning", "Ombokning" eller "Avbokning"
}