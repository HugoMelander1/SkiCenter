using System;
using System.Collections.Generic;

namespace AffärsLager.DTO;





// DTO för stugtyper/boendetyper i filter
public class BoendetypStatistikDTO
{
    public int BoendetypID { get; set; }
    public string Namn { get; set; } = string.Empty;
}

// Beläggningsstatistik per boendetyp/enhet
public class BelaggningRadDTO
{
    public string TypEllerEnhet { get; set; } = string.Empty;
    public int AntalEnheter { get; set; }
    public int TotaltTillgangligaDygn { get; set; }
    public int BokadeDygn { get; set; }
    public decimal BelaggningProcent { get; set; }

    // Jämförelseperiod
    public int JamforelseBokadeDygn { get; set; }
    public decimal JamforelseBelaggningProcent { get; set; }
    public decimal ProcentEnheterSkillnad => BelaggningProcent - JamforelseBelaggningProcent;
}

public class BelaggningStatistikDTO
{
    public DateTime FranDatum { get; set; }
    public DateTime TillDatum { get; set; }
    public DateTime? JamforFranDatum { get; set; }
    public DateTime? JamforTillDatum { get; set; }

    public int TotalKapacitetDygn { get; set; }
    public int TotalBokadeDygn { get; set; }
    public decimal TotalBelaggningProcent { get; set; }

    public int JamforelseTotalBokadeDygn { get; set; }
    public decimal JamforelseTotalBelaggningProcent { get; set; }
    public decimal SkillnadProcentEnheter => TotalBelaggningProcent - JamforelseTotalBelaggningProcent;

    public List<BelaggningRadDTO> Rader { get; set; } = new();
}

//Försäljningsstatistik baserad på sparade historiska priser
public class ForsaljningRadDTO
{
    public string Kategori { get; set; } = string.Empty; // Logi, Utrustning, Skidskola, Konferens
    public int AntalBokadePoster { get; set; }
    public decimal SummaExklMoms { get; set; }
    public decimal SummaMoms { get; set; }
    public decimal SummaInklMoms { get; set; }

    // Jämförelseperiod
    public decimal JamforelseSummaInklMoms { get; set; }
    public decimal DifferensKr => SummaInklMoms - JamforelseSummaInklMoms;
    public decimal ForandringProcent => JamforelseSummaInklMoms > 0
        ? (SummaInklMoms - JamforelseSummaInklMoms) / JamforelseSummaInklMoms * 100m
        : 0m;
}

public class ForsaljningStatistikDTO
{
    public DateTime FranDatum { get; set; }
    public DateTime TillDatum { get; set; }

    public decimal TotalForsaljningInklMoms { get; set; }
    public decimal TotalMoms { get; set; }
    public decimal JamforelseTotalForsaljningInklMoms { get; set; }
    public decimal TotalDifferensKr => TotalForsaljningInklMoms - JamforelseTotalForsaljningInklMoms;
    public decimal TotalForandringProcent => JamforelseTotalForsaljningInklMoms > 0
        ? (TotalForsaljningInklMoms - JamforelseTotalForsaljningInklMoms) / JamforelseTotalForsaljningInklMoms * 100m
        : 0m;

    public List<ForsaljningRadDTO> Rader { get; set; } = new();
}


// --- DTO:er för PB-042 (Utrustningsstatistik) ---
public class UtrustningRadDTO
{
    public string ArtikelEllerKategori { get; set; } = string.Empty;
    public int AntalUthyrdaEnheter { get; set; }
    public int AntalHyresdagar { get; set; }
    public decimal IntaktInklMoms { get; set; }

    public int JamforelseAntalUthyrda { get; set; }
    public decimal JamforelseIntaktInklMoms { get; set; }
    public decimal DifferensKr => IntaktInklMoms - JamforelseIntaktInklMoms;
    public decimal ForandringProcent => JamforelseIntaktInklMoms > 0
        ? (IntaktInklMoms - JamforelseIntaktInklMoms) / JamforelseIntaktInklMoms * 100m
        : 0m;
}

public class UtrustningStatistikDTO
{
    public int TotalAntalUthyrningar { get; set; }
    public decimal TotalIntaktInklMoms { get; set; }
    public decimal JamforelseTotalIntaktInklMoms { get; set; }
    public decimal TotalDifferensKr => TotalIntaktInklMoms - JamforelseTotalIntaktInklMoms;
    public decimal TotalForandringProcent => JamforelseTotalIntaktInklMoms > 0
        ? (TotalIntaktInklMoms - JamforelseTotalIntaktInklMoms) / JamforelseTotalIntaktInklMoms * 100m
        : 0m;

    public List<UtrustningRadDTO> Rader { get; set; } = new();
}

// --- DTO:er för PB-043 (Skidskolestatistik) ---
public class SkidskoleRadDTO
{
    public string NivaEllerTyp { get; set; } = string.Empty;
    public string Lektionstyp { get; set; } = string.Empty; // GRUPP eller PRIVAT
    public int AntalTillfallen { get; set; }
    public int AntalDeltagare { get; set; }
    public decimal IntaktInklMoms { get; set; }

    public int JamforelseAntalDeltagare { get; set; }
    public decimal JamforelseIntaktInklMoms { get; set; }
    public decimal DifferensKr => IntaktInklMoms - JamforelseIntaktInklMoms;
    public decimal ForandringProcent => JamforelseIntaktInklMoms > 0
        ? (IntaktInklMoms - JamforelseIntaktInklMoms) / JamforelseIntaktInklMoms * 100m
        : 0m;
}

public class SkidskoleStatistikDTO
{
    public int TotalAntalDeltagare { get; set; }
    public int TotalAntalTillfallen { get; set; }
    public decimal TotalIntaktInklMoms { get; set; }
    public decimal JamforelseTotalIntaktInklMoms { get; set; }
    public decimal TotalDifferensKr => TotalIntaktInklMoms - JamforelseTotalIntaktInklMoms;
    public decimal TotalForandringProcent => JamforelseTotalIntaktInklMoms > 0
        ? (TotalIntaktInklMoms - JamforelseTotalIntaktInklMoms) / JamforelseTotalIntaktInklMoms * 100m
        : 0m;

    public List<SkidskoleRadDTO> Rader { get; set; } = new();
}

//  DTO för PB-044 
public class LedningsrapportDTO
{
    public DateTime SkapadDatum { get; set; } = DateTime.Now;
    public DateTime FranDatum { get; set; }
    public DateTime TillDatum { get; set; }
    public DateTime? JamforFranDatum { get; set; }
    public DateTime? JamforTillDatum { get; set; }

    public BelaggningStatistikDTO Belaggning { get; set; } = new();
    public ForsaljningStatistikDTO Forsaljning { get; set; } = new();
    public UtrustningStatistikDTO Utrustning { get; set; } = new();
    public SkidskoleStatistikDTO Skidskola { get; set; } = new();
}