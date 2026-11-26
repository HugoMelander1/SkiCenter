using System.Data.Common;
using DataLager;
using Microsoft.EntityFrameworkCore;

namespace SkiCenter.DemoData;

// Jämför det som EnsureCreated faktiskt skapade med EF-modellen.
// Endast läsande frågor mot systemvyerna.
internal static class SchemaKontroll
{
    public static async Task<bool> KontrolleraAsync(SkiCenterDbContext context)
    {
        var forvantade = context.Model.GetEntityTypes()
            .SelectMany(typ => typ.GetIndexes().Select(index => new
            {
                Tabell = typ.GetTableName() ?? "?",
                Namn = index.GetDatabaseName() ?? "?",
                index.IsUnique
            }))
            .OrderBy(i => i.Tabell)
            .ThenBy(i => i.Namn)
            .ToList();

        var faktiska = new Dictionary<(string Tabell, string Namn), bool>();
        int antalCheck;
        bool radbeloppBerakad;

        DbConnection anslutning = context.Database.GetDbConnection();
        await context.Database.OpenConnectionAsync();
        try
        {
            await using (var kommando = anslutning.CreateCommand())
            {
                kommando.CommandText =
                    "SELECT t.name, i.name, i.is_unique " +
                    "FROM sys.indexes i JOIN sys.tables t ON t.object_id = i.object_id " +
                    "WHERE i.name IS NOT NULL AND i.is_primary_key = 0";

                await using var lasare = await kommando.ExecuteReaderAsync();
                while (await lasare.ReadAsync())
                    faktiska[(lasare.GetString(0), lasare.GetString(1))] = lasare.GetBoolean(2);
            }

            antalCheck = await RaknaAsync(anslutning,
                "SELECT COUNT(*) FROM sys.check_constraints");

            radbeloppBerakad = await RaknaAsync(anslutning,
                "SELECT COUNT(*) FROM sys.computed_columns " +
                "WHERE name = 'Radbelopp' AND OBJECT_NAME(object_id) = 'Bokningsrad' " +
                "AND is_persisted = 1") == 1;
        }
        finally
        {
            await context.Database.CloseConnectionAsync();
        }

        Console.WriteLine();
        Console.WriteLine("Schemakontroll (index enligt EF-modellen):");

        bool allaOk = true;
        foreach (var index in forvantade)
        {
            bool finns = faktiska.TryGetValue((index.Tabell, index.Namn), out bool arUnik);
            bool ok = finns && arUnik == index.IsUnique;
            allaOk &= ok;

            string status = !finns ? "SAKNAS" : ok ? "OK" : "AVVIKER";
            string typ = index.IsUnique ? "unikt" : "index";
            Console.WriteLine($"  [{status,-7}] {index.Tabell}.{index.Namn} ({typ})");
        }

        Console.WriteLine($"  [{(radbeloppBerakad ? "OK" : "SAKNAS"),-7}] Bokningsrad.Radbelopp (beräknad, lagrad kolumn)");
        allaOk &= radbeloppBerakad;

        Console.WriteLine($"  [INFO   ] CHECK-begränsningar i databasen: {antalCheck} (EF-modellen definierar inga)");
        Console.WriteLine(allaOk
            ? "Schemakontrollen gick igenom."
            : "Schemakontrollen hittade avvikelser. Se raderna ovan.");
        Console.WriteLine();

        return allaOk;
    }

    private static async Task<int> RaknaAsync(DbConnection anslutning, string sql)
    {
        await using var kommando = anslutning.CreateCommand();
        kommando.CommandText = sql;
        return Convert.ToInt32(await kommando.ExecuteScalarAsync());
    }
}
