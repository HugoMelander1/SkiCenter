using AffärsLager.DTO;
using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AffarsLager;

public sealed class FakturaExportService
{
    public string SkapaJson(SparatFaktureringsunderlagDTO underlag)
    {
        if (underlag == null)
        {
            throw new ArgumentNullException(nameof(underlag));
        }

        if (underlag.FaktureringsunderlagID <= 0)
        {
            throw new ArgumentException(
                "Ett giltigt faktureringsunderlag måste anges.");
        }

        if (string.IsNullOrWhiteSpace(underlag.Underlagsnummer))
        {
            throw new ArgumentException(
                "Faktureringsunderlaget saknar underlagsnummer.");
        }

        if (!underlag.HarKundsnapshot)
        {
            throw new InvalidOperationException(
                "Faktureringsunderlaget saknar fullständiga kunduppgifter.");
        }

        if (underlag.Rader.Count == 0)
        {
            throw new InvalidOperationException(
                "Faktureringsunderlaget saknar fakturarader.");
        }

        var options = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        return JsonSerializer.Serialize(underlag, options);
    }

    public string SkapaFilnamn(SparatFaktureringsunderlagDTO underlag)
    {
        if (underlag == null)
        {
            throw new ArgumentNullException(nameof(underlag));
        }

        string nummer = string.IsNullOrWhiteSpace(underlag.Underlagsnummer)
            ? $"underlag_{underlag.FaktureringsunderlagID}"
            : underlag.Underlagsnummer;

        return $"{nummer}_v{underlag.Version}.json";
    }
}