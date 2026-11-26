using Microsoft.Data.SqlClient;

namespace SkiCenter.DemoData;

// Spärr som ser till att verktyget bara kan arbeta mot den lokala demodatabasen.
// Målet är fast angivet här. Verktyget läser aldrig appens anslutningssträng,
// User Secrets, miljövariabler eller kommandoradsargument för att välja databas.
internal static class Malsparr
{
    public const string Server = @"(localdb)\MSSQLLocalDB";
    public const string Databas = "SkiCenterDemo";

    // Bygger anslutningssträngen enbart från konstanterna ovan och kontrollerar den.
    public static string SkapaAnslutningsstrang()
    {
        var builder = new SqlConnectionStringBuilder
        {
            DataSource = Server,
            InitialCatalog = Databas,
            IntegratedSecurity = true,
            TrustServerCertificate = true,
            ApplicationName = "SkiCenter.DemoData"
        };

        string anslutningsstrang = builder.ConnectionString;
        Kontrollera(anslutningsstrang);
        return anslutningsstrang;
    }

    // Kastar MalsparrException om anslutningssträngen pekar på något annat
    // än exakt (localdb)\MSSQLLocalDB och databasen SkiCenterDemo med Windows-inloggning.
    public static void Kontrollera(string? anslutningsstrang)
    {
        if (string.IsNullOrWhiteSpace(anslutningsstrang))
            throw new MalsparrException("Anslutningssträng saknas.");

        SqlConnectionStringBuilder builder;
        try
        {
            builder = new SqlConnectionStringBuilder(anslutningsstrang);
        }
        catch (ArgumentException)
        {
            throw new MalsparrException("Anslutningssträngen kunde inte tolkas.");
        }

        if (!string.Equals(builder.DataSource, Server, StringComparison.Ordinal))
            throw new MalsparrException($"Servern måste vara exakt {Server}.");

        if (!string.Equals(builder.InitialCatalog, Databas, StringComparison.Ordinal))
            throw new MalsparrException($"Databasen måste vara exakt {Databas}.");

        if (!builder.IntegratedSecurity ||
            !string.IsNullOrEmpty(builder.UserID) ||
            !string.IsNullOrEmpty(builder.Password))
            throw new MalsparrException("Endast Windows-inloggning är tillåten.");

        if (!string.IsNullOrEmpty(builder.AttachDBFilename))
            throw new MalsparrException("AttachDBFilename är inte tillåtet.");

        if (!string.IsNullOrEmpty(builder.FailoverPartner))
            throw new MalsparrException("Failover Partner är inte tillåtet.");
    }
}

internal sealed class MalsparrException : Exception
{
    public MalsparrException(string meddelande)
        : base("Spärren stoppade körningen: " + meddelande)
    {
    }
}
