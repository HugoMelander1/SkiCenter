using AffärsLager.DTO;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PresentationsLager.Services;

public class RapportService
{
    // PB-044 Genererar ett strukturerat FlowDocument för skärmvisning och PDF
    public FlowDocument SkapaRapportDokument(LedningsrapportDTO rapport)
    {
        FlowDocument doc = new FlowDocument
        {
            PagePadding = new Thickness(45),
            ColumnWidth = 800,
            FontFamily = new FontFamily("Segoe UI")
        };

        //  header 
        doc.Blocks.Add(SkapaHeaderBlock(rapport));

        //  Summary 
        doc.Blocks.Add(SkapaExecutiveSummaryBlock(rapport));

        //  KPI-Kort i Grid-layout
        doc.Blocks.Add(SkapaKpiKortBlock(rapport));

        // Visuellt Intäktsdiagram 
        doc.Blocks.Add(SkapaDiagramBlock(rapport));

        // Sammanställningstabell
        doc.Blocks.Add(SkapaNyckeltalsTabell(rapport));

        // Automatiska Beslutsrekommendationer
        doc.Blocks.Add(SkapaBeslutsRekommendationerBlock(rapport));

        // footer
        doc.Blocks.Add(SkapaFooterBlock());

        return doc;
    }

    private Paragraph SkapaHeaderBlock(LedningsrapportDTO rapport)
    {
        Paragraph p = new Paragraph { Margin = new Thickness(0, 0, 0, 15) };

        Span title = new Span(new Run("SkiCenter AB"))
        {
            FontSize = 24,
            FontWeight = FontWeights.Bold,
            Foreground = SkapaBorste("#1E293B")
        };

        Span subTitle = new Span(new Run("\nLedningsrapproter och strategiskt beslutsunderlag"))
        {
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Foreground = SkapaBorste("#0284C7")
        };

        Span meta = new Span(new Run($"\nMätperiod: {rapport.FranDatum:yyyy-MM-dd} – {rapport.TillDatum:yyyy-MM-dd}  |  Rapportdatum: {rapport.SkapadDatum:yyyy-MM-dd HH:mm}"))
        {
            FontSize = 10,
            Foreground = SkapaBorste("#64748B")
        };

        p.Inlines.Add(title);
        p.Inlines.Add(subTitle);
        p.Inlines.Add(meta);
        return p;
    }

    private Section SkapaExecutiveSummaryBlock(LedningsrapportDTO rapport)
    {
        Section sec = new Section();
        Border box = new Border
        {
            Background = SkapaBorste("#F8FAFC"),
            BorderBrush = SkapaBorste("#E2E8F0"),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(12),
            Margin = new Thickness(0, 0, 0, 15),
            CornerRadius = new CornerRadius(6)
        };

        StackPanel sp = new StackPanel();
        sp.Children.Add(new TextBlock
        {
            Text = "Sammanfattning av mätperioden",
            FontWeight = FontWeights.Bold,
            FontSize = 13,
            Foreground = SkapaBorste("#0F172A"),
            Margin = new Thickness(0, 0, 0, 5)
        });

        decimal totIntakt = rapport.Forsaljning.TotalForsaljningInklMoms;
        decimal forandring = rapport.Forsaljning.TotalForandringProcent;
        string trendText = forandring >= 0 ? $"en ökning med {forandring:N1}%" : $"en minskning med {Math.Abs(forandring):N1}%";

        string sammanfattning = $"Under mätperioden omsatte SkiCenter totalt {totIntakt:N0} kr (inkl. moms), vilket innebär {trendText} jämfört med jämförelseperioden. " +
                                $"Logibeläggningen uppgick till {rapport.Belaggning.TotalBelaggningProcent:N1}% ({rapport.Belaggning.TotalBokadeDygn} bokade dygn). " +
                                $"Skidskolan hade {rapport.Skidskola.TotalAntalDeltagare} deltagare och utrustningsuthyrningen genererade {rapport.Utrustning.TotalIntaktInklMoms:N0} kr.";

        sp.Children.Add(new TextBlock
        {
            Text = sammanfattning,
            FontSize = 12,
            Foreground = SkapaBorste("#334155"),
            TextWrapping = TextWrapping.Wrap
        });

        box.Child = sp;
        sec.Blocks.Add(new BlockUIContainer(box));
        return sec;
    }

    private BlockUIContainer SkapaKpiKortBlock(LedningsrapportDTO rapport)
    {
        Grid grid = new Grid { Margin = new Thickness(0, 0, 0, 15) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var kpi1 = SkapaKpiKort("Total Omsättning", $"{rapport.Forsaljning.TotalForsaljningInklMoms:N0} kr", $"{rapport.Forsaljning.TotalForandringProcent:+0.0;-0.0} %", rapport.Forsaljning.TotalForandringProcent >= 0);
        var kpi2 = SkapaKpiKort("Beläggningsgrad", $"{rapport.Belaggning.TotalBelaggningProcent:N1} %", $"{rapport.Belaggning.SkillnadProcentEnheter:+0.0;-0.0} %-enh", rapport.Belaggning.SkillnadProcentEnheter >= 0);
        var kpi3 = SkapaKpiKort("Skidskoledeltagare", $"{rapport.Skidskola.TotalAntalDeltagare} st", $"{rapport.Skidskola.TotalIntaktInklMoms:N0} kr", true);

        Grid.SetColumn(kpi1, 0);
        Grid.SetColumn(kpi2, 2);
        Grid.SetColumn(kpi3, 4);

        grid.Children.Add(kpi1);
        grid.Children.Add(kpi2);
        grid.Children.Add(kpi3);

        return new BlockUIContainer(grid);
    }

    private Border SkapaKpiKort(string rubrik, string värde, string undertext, bool arPositiv)
    {
        Border b = new Border
        {
            Background = SkapaBorste("#FFFFFF"),
            BorderBrush = SkapaBorste("#CBD5E1"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(10)
        };

        StackPanel sp = new StackPanel();
        sp.Children.Add(new TextBlock { Text = rubrik, FontSize = 10, Foreground = SkapaBorste("#64748B"), FontWeight = FontWeights.SemiBold });
        sp.Children.Add(new TextBlock { Text = värde, FontSize = 16, FontWeight = FontWeights.Bold, Foreground = SkapaBorste("#0F172A"), Margin = new Thickness(0, 3, 0, 3) });
        sp.Children.Add(new TextBlock { Text = undertext, FontSize = 10, FontWeight = FontWeights.Bold, Foreground = SkapaBorste(arPositiv ? "#16A34A" : "#DC2626") });

        b.Child = sp;
        return b;
    }

    private BlockUIContainer SkapaDiagramBlock(LedningsrapportDTO rapport)
    {
        StackPanel container = new StackPanel { Margin = new Thickness(0, 0, 0, 15) };
        container.Children.Add(new TextBlock
        {
            Text = "Intäktsfördelning per område",
            FontWeight = FontWeights.Bold,
            FontSize = 12,
            Foreground = SkapaBorste("#1E293B"),
            Margin = new Thickness(0, 0, 0, 8)
        });

        decimal logi = rapport.Belaggning.TotalBokadeDygn * 1200m;
        decimal utrustning = rapport.Utrustning.TotalIntaktInklMoms;
        decimal skidskola = rapport.Skidskola.TotalIntaktInklMoms;
        decimal totalt = Math.Max(1, logi + utrustning + skidskola);

        int width = 700;
        int height = 120;
        DrawingVisual visual = new DrawingVisual();
        using (DrawingContext dc = visual.RenderOpen())
        {
            dc.DrawRectangle(SkapaBorste("#F8FAFC"), null, new Rect(0, 0, width, height));

            DrawBar(dc, "Logi", (double)(logi / totalt), 20, 15, width - 200, 22, "#0284C7", logi);
            DrawBar(dc, "Utrustning", (double)(utrustning / totalt), 20, 48, width - 200, 22, "#0D9488", utrustning);
            DrawBar(dc, "Skidskola", (double)(skidskola / totalt), 20, 81, width - 200, 22, "#8B5CF6", skidskola);
        }

        RenderTargetBitmap rtb = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(visual);

        Image img = new Image
        {
            Source = rtb,
            Width = 650,
            HorizontalAlignment = HorizontalAlignment.Left
        };

        container.Children.Add(img);
        return new BlockUIContainer(container);
    }

    private void DrawBar(DrawingContext dc, string label, double pct, double x, double y, double maxW, double h, string hexColor, decimal kr)
    {
        FormattedText ft = new FormattedText(
            $"{label}:",
            CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            new Typeface("Segoe UI"),
            11,
            SkapaBorste("#334155"),
            1.0);
        dc.DrawText(ft, new Point(x, y + 2));

        double barX = x + 90;
        double barW = Math.Max(5, maxW * pct);
        dc.DrawRectangle(SkapaBorste("#E2E8F0"), null, new Rect(barX, y, maxW, h));
        dc.DrawRectangle(SkapaBorste(hexColor), null, new Rect(barX, y, barW, h));

        FormattedText ftVal = new FormattedText(
            $"{kr:N0} kr ({pct * 100:N0}%)",
            CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            new Typeface("Segoe UI"),
            10,
            SkapaBorste("#0F172A"),
            1.0);
        dc.DrawText(ftVal, new Point(barX + maxW + 10, y + 3));
    }

    private Table SkapaNyckeltalsTabell(LedningsrapportDTO rapport)
    {
        Table table = new Table { CellSpacing = 0, Margin = new Thickness(0, 0, 0, 15) };
        table.Columns.Add(new TableColumn { Width = new GridLength(220) });
        table.Columns.Add(new TableColumn { Width = new GridLength(140) });
        table.Columns.Add(new TableColumn { Width = new GridLength(140) });
        table.Columns.Add(new TableColumn { Width = new GridLength(140) });

        TableRowGroup group = new TableRowGroup();

        TableRow head = new TableRow { Background = SkapaBorste("#1E293B") };
        head.Cells.Add(SkapaCell("Område", true, Colors.White));
        head.Cells.Add(SkapaCell("Nuvarande Period", true, Colors.White));
        head.Cells.Add(SkapaCell("Jämförelseperiod", true, Colors.White));
        head.Cells.Add(SkapaCell("Förändring", true, Colors.White));
        group.Rows.Add(head);

        group.Rows.Add(SkapaTabellRad("Logibeläggning (%)", $"{rapport.Belaggning.TotalBelaggningProcent:N1} %", $"{rapport.Belaggning.JamforelseTotalBelaggningProcent:N1} %", $"{rapport.Belaggning.SkillnadProcentEnheter:+0.0;-0.0} %-enh", false));
        group.Rows.Add(SkapaTabellRad("Total Omsättning (inkl. moms)", $"{rapport.Forsaljning.TotalForsaljningInklMoms:N0} kr", $"{rapport.Forsaljning.JamforelseTotalForsaljningInklMoms:N0} kr", $"{rapport.Forsaljning.TotalForandringProcent:+0.0;-0.0} %", true));
        group.Rows.Add(SkapaTabellRad("Utrustning (Intäkt)", $"{rapport.Utrustning.TotalIntaktInklMoms:N0} kr", $"{rapport.Utrustning.JamforelseTotalIntaktInklMoms:N0} kr", $"{rapport.Utrustning.TotalForandringProcent:+0.0;-0.0} %", false));
        group.Rows.Add(SkapaTabellRad("Skidskola (Intäkt)", $"{rapport.Skidskola.TotalIntaktInklMoms:N0} kr", $"{rapport.Skidskola.JamforelseTotalIntaktInklMoms:N0} kr", $"{rapport.Skidskola.TotalForandringProcent:+0.0;-0.0} %", true));

        table.RowGroups.Add(group);
        return table;
    }

    private TableRow SkapaTabellRad(string c1, string c2, string c3, string c4, bool arVarv)
    {
        TableRow row = new TableRow { Background = SkapaBorste(arVarv ? "#F8FAFC" : "#FFFFFF") };
        row.Cells.Add(SkapaCell(c1));
        row.Cells.Add(SkapaCell(c2));
        row.Cells.Add(SkapaCell(c3));
        row.Cells.Add(SkapaCell(c4, true));
        return row;
    }

    private TableCell SkapaCell(string text, bool isBold = false, Color? color = null)
    {
        Paragraph p = new Paragraph(new Run(text))
        {
            FontSize = 12,
            FontWeight = isBold ? FontWeights.Bold : FontWeights.Normal,
            Foreground = new SolidColorBrush(color ?? (Color)ColorConverter.ConvertFromString("#334155")!),
            Margin = new Thickness(0)
        };
        return new TableCell(p) { Padding = new Thickness(6, 5, 6, 5), BorderBrush = SkapaBorste("#E2E8F0"), BorderThickness = new Thickness(0, 0, 0, 1) };
    }

    private Section SkapaBeslutsRekommendationerBlock(LedningsrapportDTO rapport)
    {
        Section sec = new Section();
        Border box = new Border
        {
            Background = SkapaBorste("#EFF6FF"),
            BorderBrush = SkapaBorste("#BFDBFE"),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(12),
            CornerRadius = new CornerRadius(6)
        };

        StackPanel sp = new StackPanel();
        sp.Children.Add(new TextBlock
        {
            Text = "Strategiska åtgärdsförslag och beslutsstöd",
            FontWeight = FontWeights.Bold,
            FontSize = 12,
            Foreground = SkapaBorste("#1E40AF"),
            Margin = new Thickness(0, 0, 0, 6)
        });

        List<string> rekommendationer = GenereraRekommendationer(rapport);
        foreach (var rek in rekommendationer)
        {
            sp.Children.Add(new TextBlock
            {
                Text = $"• {rek}",
                FontSize = 12,
                Foreground = SkapaBorste("#1E3A8A"),
                Margin = new Thickness(0, 2, 0, 2),
                TextWrapping = TextWrapping.Wrap
            });
        }

        box.Child = sp;
        sec.Blocks.Add(new BlockUIContainer(box));
        return sec;
    }

    private List<string> GenereraRekommendationer(LedningsrapportDTO rapport)
    {
        var rek = new List<string>();

        if (rapport.Belaggning.TotalBelaggningProcent < 65m)
        {
            rek.Add("Logibeläggningen är under målnivån 65%. Överväg dynamiska sista-minuten-priser eller paketering med gratis hyrutrustning under lågtrafikveckor.");
        }
        else
        {
            rek.Add("Hög logibeläggning! Det finns utrymme att höja priserna något under högsäsongsveckor för att maximera marginalen.");
        }

        if (rapport.Skidskola.TotalAntalDeltagare > 0 && rapport.Utrustning.TotalAntalUthyrningar < rapport.Skidskola.TotalAntalDeltagare)
        {
            rek.Add("Många skidskoledeltagare hyr inte utrustning internt. Marknadsför utrustningspaketen i samband med skidskolebokningen.");
        }

        if (rapport.Forsaljning.TotalForandringProcent > 0)
        {
            rek.Add($"Positiv försäljningstrend (+{rapport.Forsaljning.TotalForandringProcent:N1}%). Fortsätt satsningen på befintliga marknadskanaler.");
        }

        return rek;
    }

    private Paragraph SkapaFooterBlock()
    {
        return new Paragraph(new Run(" "))
        {
            FontSize = 12,
            Foreground = SkapaBorste("#94A3B8"),
            TextAlignment = TextAlignment.Center,
            Margin = new Thickness(0, 15, 0, 0)
        };
    }

    private SolidColorBrush SkapaBorste(string hex) => new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)!);

    public bool ExporteraRapportTillPdf(FlowDocument dokument)
    {
        PrintDialog printDialog = new PrintDialog();
        if (printDialog.ShowDialog() == true)
        {
            IDocumentPaginatorSource paginator = dokument;
            printDialog.PrintDocument(paginator.DocumentPaginator, "SkiCenter Ledningsrapport");
            return true;
        }
        return false;
    }
}