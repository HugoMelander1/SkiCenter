using System;
using System.Collections.Generic;
using EntitetsLager.Database;
using Microsoft.EntityFrameworkCore;

namespace DataLager;

public partial class SkiCenterDbContext : DbContext
{
    public SkiCenterDbContext(DbContextOptions<SkiCenterDbContext> options)
        : base(options)
    {
    }

    public virtual DbSet<Anvandare> Anvandares { get; set; }

    public virtual DbSet<Artikel> Artikels { get; set; }

    public virtual DbSet<Artikelkomponent> Artikelkomponents { get; set; }

    public virtual DbSet<Auditlogg> Auditloggs { get; set; }

    public virtual DbSet<Betalningsplan> Betalningsplans { get; set; }

    public virtual DbSet<Betalningspost> Betalningsposts { get; set; }

    public virtual DbSet<Betalningsstatushistorik> Betalningsstatushistoriks { get; set; }

    public virtual DbSet<Boendeenhet> Boendeenhets { get; set; }

    public virtual DbSet<Boendereservation> Boendereservations { get; set; }

    public virtual DbSet<Boendetyp> Boendetyps { get; set; }

    public virtual DbSet<Bokning> Boknings { get; set; }

    public virtual DbSet<Bokningsrad> Bokningsrads { get; set; }

    public virtual DbSet<Bokningsstatushistorik> Bokningsstatushistoriks { get; set; }

    public virtual DbSet<Deltagare> Deltagares { get; set; }

    public virtual DbSet<Fakturaexport> Fakturaexports { get; set; }

    public virtual DbSet<Fakturarad> Fakturarads { get; set; }

    public virtual DbSet<Faktureringsunderlag> Faktureringsunderlags { get; set; }

    public virtual DbSet<Foretagskund> Foretagskunds { get; set; }

    public virtual DbSet<Konferenslokal> Konferenslokals { get; set; }

    public virtual DbSet<Konferensreservation> Konferensreservations { get; set; }

    public virtual DbSet<Konferenstyp> Konferenstyps { get; set; }

    public virtual DbSet<Kreditkontroll> Kreditkontrolls { get; set; }

    public virtual DbSet<Kund> Kunds { get; set; }

    public virtual DbSet<Kundrabatt> Kundrabatts { get; set; }

    public virtual DbSet<Prisregel> Prisregels { get; set; }

    public virtual DbSet<Privatkund> Privatkunds { get; set; }

    public virtual DbSet<Roll> Rolls { get; set; }

    public virtual DbSet<Skidlarare> Skidlarares { get; set; }

    public virtual DbSet<Skidskoledeltagande> Skidskoledeltagandes { get; set; }

    public virtual DbSet<Skidskoletillfalle> Skidskoletillfalles { get; set; }

    public virtual DbSet<UthyrdUtrustningsenhet> UthyrdUtrustningsenhets { get; set; }

    public virtual DbSet<Uthyrning> Uthyrnings { get; set; }

    public virtual DbSet<Utrustningsenhet> Utrustningsenhets { get; set; }

    public virtual DbSet<Utrustningsstatushistorik> Utrustningsstatushistoriks { get; set; }

    public virtual DbSet<Utrustningstyp> Utrustningstyps { get; set; }

    public DbSet<Bekraftelse> Bekraftelse { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Anvandare>(entity =>
        {
            entity.ToTable("Anvandare");

            entity.HasIndex(e => e.Anvandarnamn, "UQ_Anvandare_Anvandarnamn").IsUnique();

            entity.Property(e => e.Aktiv).HasDefaultValue(true);
            entity.Property(e => e.Anvandarnamn).HasMaxLength(100);
            entity.Property(e => e.LosenordHash).HasMaxLength(500);
            entity.Property(e => e.Namn).HasMaxLength(150);
            entity.Property(e => e.RowVersion)
                .IsRowVersion()
                .IsConcurrencyToken();
            entity.Property(e => e.SkapadDatum)
                .HasPrecision(0)
                .HasDefaultValueSql("(sysutcdatetime())");

            entity.HasOne(d => d.Roll).WithMany(p => p.Anvandares)
                .HasForeignKey(d => d.RollID)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Anvandare_Roll");
        });

        modelBuilder.Entity<Artikel>(entity =>
        {
            entity.ToTable("Artikel");

            entity.HasIndex(e => e.Artikelkod, "UQ_Artikel_Artikelkod").IsUnique();

            entity.Property(e => e.Aktiv).HasDefaultValue(true);
            entity.Property(e => e.Artikelkod).HasMaxLength(30);
            entity.Property(e => e.Benamning).HasMaxLength(150);
            entity.Property(e => e.Kategori).HasMaxLength(30);
            entity.Property(e => e.MomsProcent)
                .HasDefaultValueSql("((12.00))")
                .HasColumnType("decimal(5, 2)");
            entity.Property(e => e.RowVersion)
                .IsRowVersion()
                .IsConcurrencyToken();
        });

        modelBuilder.Entity<Artikelkomponent>(entity =>
        {
            entity.HasKey(e => new { e.PaketArtikelID, e.KomponentArtikelID });

            entity.ToTable("Artikelkomponent");

            entity.Property(e => e.Antal).HasDefaultValue(1);

            entity.HasOne(d => d.KomponentArtikel).WithMany(p => p.ArtikelkomponentKomponentArtikels)
                .HasForeignKey(d => d.KomponentArtikelID)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Artikelkomponent_Komponent");

            entity.HasOne(d => d.PaketArtikel).WithMany(p => p.ArtikelkomponentPaketArtikels)
                .HasForeignKey(d => d.PaketArtikelID)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Artikelkomponent_Paket");
        });

        modelBuilder.Entity<Auditlogg>(entity =>
        {
            entity.ToTable("Auditlogg");

            entity.HasIndex(e => new { e.Tabellnamn, e.PostID, e.HandelseDatum }, "IX_Auditlogg_Post");

            entity.Property(e => e.Atgard).HasMaxLength(10);
            entity.Property(e => e.HandelseDatum)
                .HasPrecision(0)
                .HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.Kommentar).HasMaxLength(500);
            entity.Property(e => e.PostID).HasMaxLength(100);
            entity.Property(e => e.Tabellnamn).HasMaxLength(128);

            entity.HasOne(d => d.Anvandare).WithMany(p => p.Auditloggs)
                .HasForeignKey(d => d.AnvandareID)
                .HasConstraintName("FK_Auditlogg_Anvandare");
        });

        modelBuilder.Entity<Betalningsplan>(entity =>
        {
            entity.ToTable("Betalningsplan");

            entity.HasIndex(e => e.BokningID, "UQ_Betalningsplan_Bokning").IsUnique();

            entity.Property(e => e.RowVersion)
                .IsRowVersion()
                .IsConcurrencyToken();
            entity.Property(e => e.SkapadDatum)
                .HasPrecision(0)
                .HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.Status)
                .HasMaxLength(20)
                .HasDefaultValue("AKTIV");
            entity.Property(e => e.Totalbelopp).HasColumnType("decimal(12, 2)");

            entity.HasOne(d => d.Bokning).WithOne(p => p.Betalningsplan)
                .HasForeignKey<Betalningsplan>(d => d.BokningID)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Betalningsplan_Bokning");
        });

        modelBuilder.Entity<Betalningspost>(entity =>
        {
            entity.ToTable("Betalningspost");

            entity.HasIndex(e => new { e.Status, e.Forfallodatum }, "IX_Betalningspost_Forfallodatum_Status");

            entity.Property(e => e.Belopp).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.BetaldDatum).HasPrecision(0);
            entity.Property(e => e.ExternReferens).HasMaxLength(100);
            entity.Property(e => e.Kommentar).HasMaxLength(500);
            entity.Property(e => e.RowVersion)
                .IsRowVersion()
                .IsConcurrencyToken();
            entity.Property(e => e.Status)
                .HasMaxLength(20)
                .HasDefaultValue("VANTAR");
            entity.Property(e => e.Typ).HasMaxLength(30);

            entity.HasOne(d => d.Betalningsplan).WithMany(p => p.Betalningsposts)
                .HasForeignKey(d => d.BetalningsplanID)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Betalningspost_Plan");

            entity.HasOne(d => d.RegistreradAv).WithMany(p => p.Betalningsposts)
                .HasForeignKey(d => d.RegistreradAvID)
                .HasConstraintName("FK_Betalningspost_RegistreradAv");
        });

        modelBuilder.Entity<Betalningsstatushistorik>(entity =>
        {
            entity.ToTable("Betalningsstatushistorik");

            entity.HasIndex(e => new { e.BetalningspostID, e.AndradDatum }, "IX_Betalningshistorik_Post_Datum");

            entity.Property(e => e.AndradDatum)
                .HasPrecision(0)
                .HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.Kommentar).HasMaxLength(500);
            entity.Property(e => e.NyStatus).HasMaxLength(20);
            entity.Property(e => e.TidigareStatus).HasMaxLength(20);

            entity.HasOne(d => d.AndradAvAnvandare).WithMany(p => p.Betalningsstatushistoriks)
                .HasForeignKey(d => d.AndradAvAnvandareID)
                .HasConstraintName("FK_Betalningshistorik_Anvandare");

            entity.HasOne(d => d.Betalningspost).WithMany(p => p.Betalningsstatushistoriks)
                .HasForeignKey(d => d.BetalningspostID)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Betalningshistorik_Post");
        });

        modelBuilder.Entity<Boendeenhet>(entity =>
        {
            entity.ToTable("Boendeenhet");

            entity.HasIndex(e => new { e.BoendetypID, e.Status }, "IX_Boendeenhet_Typ_Status");

            entity.HasIndex(e => e.Enhetskod, "UQ_Boendeenhet_Enhetskod").IsUnique();

            entity.Property(e => e.Aktiv).HasDefaultValue(true);
            entity.Property(e => e.Enhetskod).HasMaxLength(20);
            entity.Property(e => e.RowVersion)
                .IsRowVersion()
                .IsConcurrencyToken();
            entity.Property(e => e.Status)
                .HasMaxLength(20)
                .HasDefaultValue("TILLGANGLIG");

            entity.HasOne(d => d.Boendetyp).WithMany(p => p.Boendeenhets)
                .HasForeignKey(d => d.BoendetypID)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Boendeenhet_Boendetyp");
        });

        modelBuilder.Entity<Boendereservation>(entity =>
        {
            entity.ToTable("Boendereservation");

            entity.HasIndex(e => new { e.BoendeenhetID, e.FranDatumTid, e.TillDatumTid }, "IX_Boendereservation_Enhet_Period");

            entity.HasIndex(e => e.BokningsradID, "UQ_Boendereservation_Bokningsrad").IsUnique();

            entity.Property(e => e.FranDatumTid).HasPrecision(0);
            entity.Property(e => e.IncheckningsDatumTid).HasPrecision(0);
            entity.Property(e => e.RowVersion)
                .IsRowVersion()
                .IsConcurrencyToken();
            entity.Property(e => e.Status)
                .HasMaxLength(20)
                .HasDefaultValue("RESERVERAD");
            entity.Property(e => e.TillDatumTid).HasPrecision(0);
            entity.Property(e => e.UtcheckningsDatumTid).HasPrecision(0);

            entity.HasOne(d => d.Boendeenhet).WithMany(p => p.Boendereservations)
                .HasForeignKey(d => d.BoendeenhetID)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Boendereservation_Boendeenhet");

            entity.HasOne(d => d.Bokningsrad).WithOne(p => p.Boendereservation)
                .HasForeignKey<Boendereservation>(d => d.BokningsradID)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Boendereservation_Bokningsrad");
        });

        modelBuilder.Entity<Boendetyp>(entity =>
        {
            entity.ToTable("Boendetyp");

            entity.HasIndex(e => e.ArtikelID, "UQ_Boendetyp_Artikel").IsUnique();

            entity.HasIndex(e => e.Namn, "UQ_Boendetyp_Namn").IsUnique();

            entity.Property(e => e.Aktiv).HasDefaultValue(true);
            entity.Property(e => e.Beskrivning).HasMaxLength(500);
            entity.Property(e => e.Namn).HasMaxLength(100);
            entity.Property(e => e.RowVersion)
                .IsRowVersion()
                .IsConcurrencyToken();
            entity.Property(e => e.YtaKvadratmeter).HasColumnType("decimal(6, 2)");

            entity.HasOne(d => d.Artikel).WithOne(p => p.Boendetyp)
                .HasForeignKey<Boendetyp>(d => d.ArtikelID)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Boendetyp_Artikel");
        });

        modelBuilder.Entity<Bokning>(entity =>
        {
            entity.ToTable("Bokning");

            entity.HasIndex(e => new { e.KundID, e.Bokningsstatus }, "IX_Bokning_Kund_Status");

            entity.HasIndex(e => e.Bokningsnummer, "UQ_Bokning_Bokningsnummer").IsUnique();

            entity.Property(e => e.Bokningsnummer).HasMaxLength(30);
            entity.Property(e => e.Bokningsstatus)
                .HasMaxLength(20)
                .HasDefaultValue("UTKAST");
            entity.Property(e => e.Kommentar).HasMaxLength(1000);
            entity.Property(e => e.RowVersion)
                .IsRowVersion()
                .IsConcurrencyToken();
            entity.Property(e => e.SenastAndradDatum)
                .HasPrecision(0)
                .HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.SkapadDatum)
                .HasPrecision(0)
                .HasDefaultValueSql("(sysutcdatetime())");

            entity.HasOne(d => d.Kund).WithMany(p => p.Boknings)
                .HasForeignKey(d => d.KundID)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Bokning_Kund");

            entity.HasOne(d => d.SkapadAvAnvandare).WithMany(p => p.Boknings)
                .HasForeignKey(d => d.SkapadAvAnvandareID)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Bokning_SkapadAv");
        });

        modelBuilder.Entity<Bokningsrad>(entity =>
        {
            entity.ToTable("Bokningsrad");

            entity.HasIndex(e => e.BokningID, "IX_Bokningsrad_Bokning");

            entity.Property(e => e.Antal).HasColumnType("decimal(10, 2)");
            entity.Property(e => e.Beskrivning).HasMaxLength(250);
            entity.Property(e => e.Enhetspris).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.MomsProcent).HasColumnType("decimal(5, 2)");
            entity.Property(e => e.PrisRegistreratDatum)
                .HasPrecision(0)
                .HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.RabattBelopp).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.RabattProcent).HasColumnType("decimal(5, 2)");
            entity.Property(e => e.Radbelopp)
                .HasComputedColumnSql("(CONVERT([decimal](12,2),[Antal]*[Enhetspris]-[RabattBelopp]))", true)
                .HasColumnType("decimal(12, 2)");
            entity.Property(e => e.Radtyp).HasMaxLength(20);
            entity.Property(e => e.RowVersion)
                .IsRowVersion()
                .IsConcurrencyToken();
            entity.Property(e => e.Status)
                .HasMaxLength(20)
                .HasDefaultValue("AKTIV");

            entity.HasOne(d => d.Artikel).WithMany(p => p.Bokningsrads)
                .HasForeignKey(d => d.ArtikelID)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Bokningsrad_Artikel");

            entity.HasOne(d => d.Bokning).WithMany(p => p.Bokningsrads)
                .HasForeignKey(d => d.BokningID)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Bokningsrad_Bokning");

            entity.HasOne(d => d.Prisregel).WithMany(p => p.Bokningsrads)
                .HasForeignKey(d => d.PrisregelID)
                .HasConstraintName("FK_Bokningsrad_Prisregel");
        });

        modelBuilder.Entity<Bokningsstatushistorik>(entity =>
        {
            entity.ToTable("Bokningsstatushistorik");

            entity.HasIndex(e => new { e.BokningID, e.AndradDatum }, "IX_Bokningshistorik_Bokning");

            entity.Property(e => e.AndradDatum)
                .HasPrecision(0)
                .HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.Kommentar).HasMaxLength(500);
            entity.Property(e => e.NyStatus).HasMaxLength(20);
            entity.Property(e => e.TidigareStatus).HasMaxLength(20);

            entity.HasOne(d => d.AndradAvAnvandare).WithMany(p => p.Bokningsstatushistoriks)
                .HasForeignKey(d => d.AndradAvAnvandareID)
                .HasConstraintName("FK_Bokningshistorik_Anvandare");

            entity.HasOne(d => d.Bokning).WithMany(p => p.Bokningsstatushistoriks)
                .HasForeignKey(d => d.BokningID)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Bokningshistorik_Bokning");
        });

        modelBuilder.Entity<Deltagare>(entity =>
        {
            entity.ToTable("Deltagare");

            entity.HasIndex(e => e.BokningID, "IX_Deltagare_Bokning");

            entity.Property(e => e.Efternamn).HasMaxLength(100);
            entity.Property(e => e.Fornamn).HasMaxLength(100);
            entity.Property(e => e.Kommentar).HasMaxLength(500);

            entity.HasOne(d => d.Bokning).WithMany(p => p.Deltagares)
                .HasForeignKey(d => d.BokningID)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Deltagare_Bokning");
        });

        modelBuilder.Entity<Fakturaexport>(entity =>
        {
            entity.ToTable("Fakturaexport");

            entity.HasIndex(e => e.FaktureringsunderlagID, "IX_Fakturaexport_FU");

            entity.Property(e => e.ExporteradDatum)
                .HasPrecision(0)
                .HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.Felmeddelande).HasMaxLength(1000);
            entity.Property(e => e.Filformat)
                .HasMaxLength(10)
                .HasDefaultValue("JSON");
            entity.Property(e => e.Filhash).HasMaxLength(128);
            entity.Property(e => e.Filnamn).HasMaxLength(260);
            entity.Property(e => e.Status)
                .HasMaxLength(20)
                .HasDefaultValue("SKAPAD");

            entity.HasOne(d => d.ExporteradAvAnvandare).WithMany(p => p.Fakturaexports)
                .HasForeignKey(d => d.ExporteradAvAnvandareID)
                .HasConstraintName("FK_Fakturaexport_Anvandare");

            entity.HasOne(d => d.Faktureringsunderlag).WithMany(p => p.Fakturaexports)
                .HasForeignKey(d => d.FaktureringsunderlagID)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Fakturaexport_FU");
        });

        modelBuilder.Entity<Fakturarad>(entity =>
        {
            entity.ToTable("Fakturarad");

            entity.HasIndex(e => e.FaktureringsunderlagID, "IX_Fakturarad_FU");

            entity.Property(e => e.Antal).HasColumnType("decimal(10, 2)");
            entity.Property(e => e.Artikelkod).HasMaxLength(30);
            entity.Property(e => e.Beskrivning).HasMaxLength(250);
            entity.Property(e => e.Enhetspris).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.MomsBelopp).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.MomsProcent).HasColumnType("decimal(5, 2)");
            entity.Property(e => e.RabattBelopp).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.RabattProcent).HasColumnType("decimal(5, 2)");
            entity.Property(e => e.Radbelopp).HasColumnType("decimal(12, 2)");

            entity.HasOne(d => d.Artikel).WithMany(p => p.Fakturarads)
                .HasForeignKey(d => d.ArtikelID)
                .HasConstraintName("FK_Fakturarad_Artikel");

            entity.HasOne(d => d.Bokningsrad).WithMany(p => p.Fakturarads)
                .HasForeignKey(d => d.BokningsradID)
                .HasConstraintName("FK_Fakturarad_Bokningsrad");

            entity.HasOne(d => d.Faktureringsunderlag).WithMany(p => p.Fakturarads)
                .HasForeignKey(d => d.FaktureringsunderlagID)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Fakturarad_FU");
        });

        modelBuilder.Entity<Faktureringsunderlag>(entity =>
        {

            entity.HasKey(e => e.FaktureringsunderlagID).HasName("PK_FU");

            entity.ToTable("Faktureringsunderlag");

            entity.HasIndex(e => new { e.BokningID, e.Version }, "IX_FU_Bokning");

            entity.HasIndex(e => new { e.BokningID, e.Version }, "UQ_FU_Bokning_Version").IsUnique();

            entity.HasIndex(e => e.Underlagsnummer, "UQ_FU_Nummer").IsUnique();

            entity.Property(e => e.MomsTotal).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.RabattTotal).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.RowVersion)
                .IsRowVersion()
                .IsConcurrencyToken();
            entity.Property(e => e.SkapadDatum)
                .HasPrecision(0)
                .HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.Status)
                .HasMaxLength(20)
                .HasDefaultValue("SKAPAT");
            entity.Property(e => e.Totalbelopp).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.Underlagsnummer).HasMaxLength(30);

            // Sparade kunduppgifter, oberoende av senare ändringar i kundregistret.
            entity.Property(e => e.KundnummerSnapshot).HasMaxLength(20);
            entity.Property(e => e.KundtypSnapshot).HasMaxLength(1);
            entity.Property(e => e.KundnamnSnapshot).HasMaxLength(300);
            entity.Property(e => e.OrganisationsnummerSnapshot).HasMaxLength(20);
            entity.Property(e => e.KontaktpersonSnapshot).HasMaxLength(150);
            entity.Property(e => e.AdressSnapshot).HasMaxLength(150);
            entity.Property(e => e.PostnummerSnapshot).HasMaxLength(10);
            entity.Property(e => e.OrtSnapshot).HasMaxLength(100);
            entity.Property(e => e.EpostSnapshot).HasMaxLength(254);
            entity.Property(e => e.TelefonnummerSnapshot).HasMaxLength(30);

            entity.HasOne(d => d.Bokning).WithMany(p => p.Faktureringsunderlags)
                .HasForeignKey(d => d.BokningID)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_FU_Bokning");

            entity.HasOne(d => d.SkapadAvAnvandare).WithMany(p => p.Faktureringsunderlags)
                .HasForeignKey(d => d.SkapadAvAnvandareID)
                .HasConstraintName("FK_FU_Anvandare");
        });

        modelBuilder.Entity<Foretagskund>(entity =>
        {
            entity.HasKey(e => e.KundID);

            entity.ToTable("Foretagskund");

            entity.HasIndex(e => e.Organisationsnummer, "UQ_Foretagskund_Organisationsnummer").IsUnique();

            entity.Property(e => e.KundID).ValueGeneratedNever();
            entity.Property(e => e.Foretagsnamn).HasMaxLength(200);
            entity.Property(e => e.GodkandDatum).HasPrecision(0);
            entity.Property(e => e.Kontaktperson).HasMaxLength(150);
            entity.Property(e => e.Kreditgrans).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.Kundstatus).HasMaxLength(30);
            entity.Property(e => e.Organisationsnummer).HasMaxLength(20);

            entity.HasOne(d => d.GodkandAvAnvandare).WithMany(p => p.Foretagskunds)
                .HasForeignKey(d => d.GodkandAvAnvandareID)
                .HasConstraintName("FK_Foretagskund_GodkandAv");

            entity.HasOne(d => d.Kund).WithOne(p => p.Foretagskund)
                .HasForeignKey<Foretagskund>(d => d.KundID)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Foretagskund_Kund");
        });

        modelBuilder.Entity<Konferenslokal>(entity =>
        {
            entity.ToTable("Konferenslokal");

            entity.HasIndex(e => new { e.KonferenstypID, e.Status }, "IX_Konferenslokal_Typ_Status");

            entity.HasIndex(e => e.Lokalkod, "UQ_Konferenslokal_Lokalkod").IsUnique();

            entity.Property(e => e.Aktiv).HasDefaultValue(true);
            entity.Property(e => e.Lokalkod).HasMaxLength(20);
            entity.Property(e => e.RowVersion)
                .IsRowVersion()
                .IsConcurrencyToken();
            entity.Property(e => e.Status)
                .HasMaxLength(20)
                .HasDefaultValue("TILLGANGLIG");

            entity.HasOne(d => d.Konferenstyp).WithMany(p => p.Konferenslokals)
                .HasForeignKey(d => d.KonferenstypID)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Konferenslokal_Konferenstyp");
        });

        modelBuilder.Entity<Konferensreservation>(entity =>
        {
            entity.ToTable("Konferensreservation");

            entity.HasIndex(e => new { e.KonferenslokalID, e.FranDatumTid, e.TillDatumTid }, "IX_Konferensreservation_Lokal_Period");

            entity.HasIndex(e => e.BokningsradID, "UQ_Konferensreservation_Bokningsrad").IsUnique();

            entity.Property(e => e.FranDatumTid).HasPrecision(0);
            entity.Property(e => e.RowVersion)
                .IsRowVersion()
                .IsConcurrencyToken();
            entity.Property(e => e.Status)
                .HasMaxLength(20)
                .HasDefaultValue("RESERVERAD");
            entity.Property(e => e.TillDatumTid).HasPrecision(0);

            entity.HasOne(d => d.Bokningsrad).WithOne(p => p.Konferensreservation)
                .HasForeignKey<Konferensreservation>(d => d.BokningsradID)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Konferensreservation_Bokningsrad");

            entity.HasOne(d => d.Konferenslokal).WithMany(p => p.Konferensreservations)
                .HasForeignKey(d => d.KonferenslokalID)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Konferensreservation_Lokal");
        });

        modelBuilder.Entity<Konferenstyp>(entity =>
        {
            entity.ToTable("Konferenstyp");

            entity.HasIndex(e => e.ArtikelID, "UQ_Konferenstyp_Artikel").IsUnique();

            entity.HasIndex(e => e.Namn, "UQ_Konferenstyp_Namn").IsUnique();

            entity.Property(e => e.Aktiv).HasDefaultValue(true);
            entity.Property(e => e.Beskrivning).HasMaxLength(500);
            entity.Property(e => e.Namn).HasMaxLength(100);
            entity.Property(e => e.RowVersion)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Artikel).WithOne(p => p.Konferenstyp)
                .HasForeignKey<Konferenstyp>(d => d.ArtikelID)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Konferenstyp_Artikel");
        });

        modelBuilder.Entity<Kreditkontroll>(entity =>
        {
            entity.ToTable("Kreditkontroll");

            entity.HasIndex(e => new { e.KundID, e.KontrolleradDatum }, "IX_Kreditkontroll_Kund_Datum");

            entity.Property(e => e.BegartBelopp).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.Kommentar).HasMaxLength(500);
            entity.Property(e => e.KontrolleradDatum)
                .HasPrecision(0)
                .HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.Kreditgrans).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.UtestaendeBelopp).HasColumnType("decimal(12, 2)");

            entity.HasOne(d => d.Bokning).WithMany(p => p.Kreditkontrolls)
                .HasForeignKey(d => d.BokningID)
                .HasConstraintName("FK_Kreditkontroll_Bokning");

            entity.HasOne(d => d.KontrolleradAv).WithMany(p => p.Kreditkontrolls)
                .HasForeignKey(d => d.KontrolleradAvID)
                .HasConstraintName("FK_Kreditkontroll_Anvandare");

            entity.HasOne(d => d.Kund).WithMany(p => p.Kreditkontrolls)
                .HasForeignKey(d => d.KundID)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Kreditkontroll_Kund");
        });

        modelBuilder.Entity<Kund>(entity =>
        {
            entity.ToTable("Kund");

            entity.HasIndex(e => e.Kundnummer, "UQ_Kund_Kundnummer").IsUnique();

            entity.Property(e => e.Adress).HasMaxLength(150);
            entity.Property(e => e.Aktiv).HasDefaultValue(true);
            entity.Property(e => e.Epost).HasMaxLength(254);
            entity.Property(e => e.Kommentar).HasMaxLength(1000);
            entity.Property(e => e.Kundnummer).HasMaxLength(20);
            entity.Property(e => e.Kundtyp)
                .HasMaxLength(1)
                .IsUnicode(false)
                .IsFixedLength();
            entity.Property(e => e.Ort).HasMaxLength(100);
            entity.Property(e => e.Postnummer).HasMaxLength(10);
            entity.Property(e => e.RowVersion)
                .IsRowVersion()
                .IsConcurrencyToken();
            entity.Property(e => e.SkapadDatum)
                .HasPrecision(0)
                .HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.Telefonnummer).HasMaxLength(30);
        });

        modelBuilder.Entity<Kundrabatt>(entity =>
        {
            entity.ToTable("Kundrabatt");

            entity.HasIndex(e => new { e.KundID, e.Aktiv, e.GiltigFran, e.GiltigTill }, "IX_Kundrabatt_Kund_Giltighet");

            entity.Property(e => e.Aktiv).HasDefaultValue(true);
            entity.Property(e => e.Orsak).HasMaxLength(500);
            entity.Property(e => e.RabattProcent).HasColumnType("decimal(5, 2)");
            entity.Property(e => e.RabattTyp).HasMaxLength(30);
            entity.Property(e => e.RowVersion)
                .IsRowVersion()
                .IsConcurrencyToken();
            entity.Property(e => e.SkapadDatum)
                .HasPrecision(0)
                .HasDefaultValueSql("(sysutcdatetime())");

            entity.HasOne(d => d.GodkandAvAnvandare).WithMany(p => p.Kundrabatts)
                .HasForeignKey(d => d.GodkandAvAnvandareID)
                .HasConstraintName("FK_Kundrabatt_GodkandAv");

            entity.HasOne(d => d.Kund).WithMany(p => p.Kundrabatts)
                .HasForeignKey(d => d.KundID)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Kundrabatt_Kund");
        });

        modelBuilder.Entity<Prisregel>(entity =>
        {
            entity.ToTable("Prisregel");

            entity.HasIndex(e => new { e.ArtikelID, e.GiltigFran, e.GiltigTill }, "IX_Prisregel_Artikel_Giltighet");

            entity.Property(e => e.Aktiv).HasDefaultValue(true);
            entity.Property(e => e.Belopp).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.Beskrivning).HasMaxLength(250);
            entity.Property(e => e.Periodkod).HasMaxLength(30);
            entity.Property(e => e.Prisenhet).HasMaxLength(20);
            entity.Property(e => e.RowVersion)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Artikel).WithMany(p => p.Prisregels)
                .HasForeignKey(d => d.ArtikelID)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Prisregel_Artikel");
        });

        modelBuilder.Entity<Privatkund>(entity =>
        {
            entity.HasKey(e => e.KundID);

            entity.ToTable("Privatkund");

            entity.Property(e => e.KundID).ValueGeneratedNever();
            entity.Property(e => e.Efternamn).HasMaxLength(100);
            entity.Property(e => e.Fornamn).HasMaxLength(100);
            entity.Property(e => e.Kreditgrans)
                .HasDefaultValueSql("((12000.00))")
                .HasColumnType("decimal(12, 2)");

            entity.HasOne(d => d.Kund).WithOne(p => p.Privatkund)
                .HasForeignKey<Privatkund>(d => d.KundID)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Privatkund_Kund");
        });

        modelBuilder.Entity<Roll>(entity =>
        {
            entity.ToTable("Roll");

            entity.HasIndex(e => e.Namn, "UQ_Roll_Namn").IsUnique();

            entity.Property(e => e.Beskrivning).HasMaxLength(250);
            entity.Property(e => e.Namn).HasMaxLength(50);
        });

        modelBuilder.Entity<Skidlarare>(entity =>
        {
            entity.ToTable("Skidlarare");

            entity.Property(e => e.Aktiv).HasDefaultValue(true);
            entity.Property(e => e.Epost).HasMaxLength(254);
            entity.Property(e => e.Namn).HasMaxLength(150);
            entity.Property(e => e.RowVersion)
                .IsRowVersion()
                .IsConcurrencyToken();
            entity.Property(e => e.Telefonnummer).HasMaxLength(30);
        });

        modelBuilder.Entity<Skidskoledeltagande>(entity =>
        {
            entity.ToTable("Skidskoledeltagande");

            entity.HasIndex(e => new { e.SkidskoletillfalleID, e.Status }, "IX_Skidskoledeltagande_Tillfalle");

            entity.HasIndex(e => new { e.SkidskoletillfalleID, e.DeltagareID }, "UQ_Skidskoledeltagande").IsUnique();

            entity.Property(e => e.RowVersion)
                .IsRowVersion()
                .IsConcurrencyToken();
            entity.Property(e => e.Status)
                .HasMaxLength(20)
                .HasDefaultValue("BOKAD");

            entity.HasOne(d => d.Bokningsrad).WithMany(p => p.Skidskoledeltagandes)
                .HasForeignKey(d => d.BokningsradID)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Skidskoledeltagande_Bokningsrad");

            entity.HasOne(d => d.Deltagare).WithMany(p => p.Skidskoledeltagandes)
                .HasForeignKey(d => d.DeltagareID)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Skidskoledeltagande_Deltagare");

            entity.HasOne(d => d.Skidskoletillfalle).WithMany(p => p.Skidskoledeltagandes)
                .HasForeignKey(d => d.SkidskoletillfalleID)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Skidskoledeltagande_Tillfalle");
        });

        modelBuilder.Entity<Skidskoletillfalle>(entity =>
        {
            entity.ToTable("Skidskoletillfalle");

            entity.HasIndex(e => new { e.SkidlarareID, e.StartDatumTid, e.SlutDatumTid }, "IX_Skidskoletillfalle_Larare_Period");

            entity.HasIndex(e => new { e.Status, e.StartDatumTid }, "IX_Skidskoletillfalle_Status_Period");

            entity.Property(e => e.Niva).HasMaxLength(20);
            entity.Property(e => e.RowVersion)
                .IsRowVersion()
                .IsConcurrencyToken();
            entity.Property(e => e.SlutDatumTid).HasPrecision(0);
            entity.Property(e => e.StartDatumTid).HasPrecision(0);
            entity.Property(e => e.Status)
                .HasMaxLength(20)
                .HasDefaultValue("PLANERAD");
            entity.Property(e => e.Typ).HasMaxLength(20);

            entity.HasOne(d => d.Artikel).WithMany(p => p.Skidskoletillfalles)
                .HasForeignKey(d => d.ArtikelID)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Skidskoletillfalle_Artikel");

            entity.HasOne(d => d.Skidlarare).WithMany(p => p.Skidskoletillfalles)
                .HasForeignKey(d => d.SkidlarareID)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Skidskoletillfalle_Skidlarare");
        });

        modelBuilder.Entity<UthyrdUtrustningsenhet>(entity =>
        {
            entity.HasKey(e => new { e.UthyrningID, e.UtrustningsenhetID });

            entity.ToTable("UthyrdUtrustningsenhet");

            entity.HasIndex(e => e.UtrustningsenhetID, "IX_UthyrdEnhet_Utrustningsenhet");

            entity.Property(e => e.AterlamnadDatumTid).HasPrecision(0);
            entity.Property(e => e.Status)
                .HasMaxLength(20)
                .HasDefaultValue("RESERVERAD");
            entity.Property(e => e.UtlamnadDatumTid).HasPrecision(0);

            entity.HasOne(d => d.Uthyrning).WithMany(p => p.UthyrdUtrustningsenhets)
                .HasForeignKey(d => d.UthyrningID)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_UthyrdEnhet_Uthyrning");

            entity.HasOne(d => d.Utrustningsenhet).WithMany(p => p.UthyrdUtrustningsenhets)
                .HasForeignKey(d => d.UtrustningsenhetID)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_UthyrdEnhet_Utrustningsenhet");
        });

        modelBuilder.Entity<Uthyrning>(entity =>
        {
            entity.ToTable("Uthyrning");

            entity.HasIndex(e => new { e.FranDatumTid, e.TillDatumTid }, "IX_Uthyrning_Period");

            entity.HasIndex(e => e.BokningsradID, "UQ_Uthyrning_Bokningsrad").IsUnique();

            entity.Property(e => e.FranDatumTid).HasPrecision(0);
            entity.Property(e => e.RowVersion)
                .IsRowVersion()
                .IsConcurrencyToken();
            entity.Property(e => e.Status)
                .HasMaxLength(20)
                .HasDefaultValue("RESERVERAD");
            entity.Property(e => e.TillDatumTid).HasPrecision(0);

            entity.HasOne(d => d.Bokningsrad).WithOne(p => p.Uthyrning)
                .HasForeignKey<Uthyrning>(d => d.BokningsradID)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Uthyrning_Bokningsrad");
        });

        modelBuilder.Entity<Utrustningsenhet>(entity =>
        {
            entity.ToTable("Utrustningsenhet");

            entity.HasIndex(e => new { e.UtrustningstypID, e.Status }, "IX_Utrustningsenhet_Typ_Status");

            entity.HasIndex(e => e.Inventarienummer, "UQ_Utrustningsenhet_Inventarienummer").IsUnique();

            entity.Property(e => e.Aktiv).HasDefaultValue(true);
            entity.Property(e => e.Inventarienummer).HasMaxLength(30);
            entity.Property(e => e.RowVersion)
                .IsRowVersion()
                .IsConcurrencyToken();
            entity.Property(e => e.Status)
                .HasMaxLength(20)
                .HasDefaultValue("TILLGANGLIG");
            entity.Property(e => e.Storlek).HasMaxLength(20);

            entity.HasOne(d => d.Utrustningstyp).WithMany(p => p.Utrustningsenhets)
                .HasForeignKey(d => d.UtrustningstypID)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Utrustningsenhet_Utrustningstyp");
        });

        modelBuilder.Entity<Utrustningsstatushistorik>(entity =>
        {
            entity.ToTable("Utrustningsstatushistorik");

            entity.HasIndex(e => new { e.UtrustningsenhetID, e.AndradDatum }, "IX_Utrustningshistorik_Enhet");

            entity.Property(e => e.AndradDatum)
                .HasPrecision(0)
                .HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.Kommentar).HasMaxLength(500);
            entity.Property(e => e.NyStatus).HasMaxLength(20);
            entity.Property(e => e.TidigareStatus).HasMaxLength(20);

            entity.HasOne(d => d.AndradAvAnvandare).WithMany(p => p.Utrustningsstatushistoriks)
                .HasForeignKey(d => d.AndradAvAnvandareID)
                .HasConstraintName("FK_Utrustningshistorik_Anvandare");

            entity.HasOne(d => d.Utrustningsenhet).WithMany(p => p.Utrustningsstatushistoriks)
                .HasForeignKey(d => d.UtrustningsenhetID)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Utrustningshistorik_Enhet");
        });

        modelBuilder.Entity<Utrustningstyp>(entity =>
        {
            entity.ToTable("Utrustningstyp");

            entity.HasIndex(e => e.ArtikelID, "UQ_Utrustningstyp_Artikel").IsUnique();

            entity.Property(e => e.Aktiv).HasDefaultValue(true);
            entity.Property(e => e.Kategori).HasMaxLength(50);
            entity.Property(e => e.Namn).HasMaxLength(100);
            entity.Property(e => e.RowVersion)
                .IsRowVersion()
                .IsConcurrencyToken();

            entity.HasOne(d => d.Artikel).WithOne(p => p.Utrustningstyp)
                .HasForeignKey<Utrustningstyp>(d => d.ArtikelID)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Utrustningstyp_Artikel");
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
