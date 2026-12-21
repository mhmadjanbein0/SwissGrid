using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using SwissGrid.Core.Models;
using SwissGrid.Core.Standings;

namespace SwissGrid.Infrastructure.Export;

/// <summary>
/// Creates PDF files (A4) of the standings, the pairings of a round and the crosstable,
/// ready to print or to send by message. Built with QuestPDF (Community license, free for
/// open-source projects and small organisations).
/// </summary>
public static class PdfExporter
{
    private const string Text = "#16213A";
    private const string Muted = "#68748B";
    private const string HeaderFill = "#EDF1F7";
    private const string Line = "#E2E6EE";
    private const string Accent = "#1C2C4C";
    /// <summary>"Segoe UI" when its files were found in the Windows fonts folder, otherwise Arial from the system fonts.</summary>
    private static readonly string FontFamily;

    static PdfExporter()
    {
        QuestPDF.Settings.License = LicenseType.Community;

        // QuestPDF adds its own Lato font to every text as a last fallback. Lato is a file next
        // to the program, and the single-file SwissGrid.exe is published alone, so a missing
        // fallback must not stop the export: the text simply uses the first font available.
        QuestPDF.Settings.ThrowOnMissingFontFamilies = false;

        if (RegisterSegoeUi())
        {
            FontFamily = "Segoe UI";
        }
        else
        {
            QuestPDF.Settings.UseSystemFonts = true;
            FontFamily = "Arial";
        }
    }

    /// <summary>
    /// Registers the Segoe UI files of Windows (regular, semibold, bold) under one family name.
    /// QuestPDF does not use system fonts by itself, and its Lato file is not inside the
    /// single-file exe, so the PDF would otherwise depend on a file next to the program.
    /// </summary>
    private static bool RegisterSegoeUi()
    {
        string folder = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        bool any = false;
        foreach (string file in new[] { "segoeui.ttf", "seguisb.ttf", "segoeuib.ttf" })
        {
            string path = Path.Combine(folder, file);
            if (!File.Exists(path))
            {
                continue;
            }

            try
            {
                using FileStream stream = File.OpenRead(path);
                QuestPDF.Drawing.FontManager.RegisterFontWithCustomName("Segoe UI", stream);
                any = true;
            }
            catch (IOException)
            {
                // Font not readable: the system fonts are used instead.
            }
        }

        return any;
    }

    public static void ExportStandings(Tournament t, IReadOnlyList<StandingEntry> standings, string subtitle, string filePath)
    {
        float[] widths = { 0.6f, 0.6f, 3.2f, 1.3f, 0.8f, 0.6f, 0.6f, 0.6f, 0.7f, 0.6f, 0.6f, 0.8f, 0.8f };
        Create(t, $"Standings – {subtitle}", ExportContent.StandingsColumns, widths, nameColumn: 2,
            standings.Select(ExportContent.StandingsRow).ToList(),
            ExportContent.TieBreakLegend +
            (standings.Any(s => s.DecidedByArbiter) ? "\n* First place decided by the arbiter (play-off or drawing of lots)." : string.Empty),
            landscape: true).GeneratePdf(filePath);
    }

    public static void ExportPairings(Tournament t, Round round, string filePath)
    {
        float[] widths = { 0.5f, 3f, 0.8f, 1f, 3f, 0.8f };
        Create(t, $"Pairings – Round {round.Number} of {t.NumberOfRounds}", ExportContent.PairingColumns, widths, nameColumn: -1,
            round.Matches.Select(m => ExportContent.PairingRow(m, t)).ToList(), null, landscape: false).GeneratePdf(filePath);
    }

    public static void ExportCrosstable(Tournament t, IReadOnlyList<StandingEntry> standings, string filePath)
    {
        Dictionary<int, int> rankById = standings.Select((s, i) => (s.Player.Id, Position: i + 1))
            .ToDictionary(x => x.Id, x => x.Position);

        var columns = new List<string> { "No.", "Name", "Rtg" };
        columns.AddRange(t.Rounds.Select(r => $"R{r.Number}"));
        columns.Add("Pts");

        var widths = new List<float> { 0.5f, 3f, 0.8f };
        widths.AddRange(t.Rounds.Select(_ => 0.8f));
        widths.Add(0.6f);

        List<string[]> rows = standings.Select((s, i) =>
        {
            var row = new List<string> { (i + 1).ToString(), s.Player.DisplayName, s.Player.Rating > 0 ? s.Player.Rating.ToString() : "–" };
            row.AddRange(t.Rounds.Select(r => ExportContent.CrosstableCell(t, r, s.Player.Id, rankById)));
            row.Add(ExportContent.Points(s.Points));
            return row.ToArray();
        }).ToList();

        Create(t, "Crosstable", columns.ToArray(), widths.ToArray(), nameColumn: 1, rows,
            "Each round: final rank of the opponent, colour (w/b) and result.", landscape: t.Rounds.Count > 7)
            .GeneratePdf(filePath);
    }

    private static Document Create(Tournament t, string title, string[] columns, float[] widths, int nameColumn,
                                   IReadOnlyList<string[]> rows, string? footnote, bool landscape)
    {
        IReadOnlyList<(string Label, string Value)> info = ExportContent.InfoLines(t);

        return Document.Create(document => document.Page(page =>
        {
            page.Size(landscape ? PageSizes.A4.Landscape() : PageSizes.A4);
            page.Margin(32);
            // Segoe UI is on every Windows PC (and matches the program), so the single-file exe
            // does not depend on the font file QuestPDF puts next to it.
            page.DefaultTextStyle(x => x.FontFamily(FontFamily).FontSize(9.5f).FontColor(Text));

            page.Header().PaddingBottom(12).Column(header =>
            {
                header.Item().Text(t.Name).FontSize(17).SemiBold().FontColor(Accent);
                header.Item().PaddingTop(1).Text(title).FontSize(11).FontColor(Muted);

                if (info.Count > 0)
                {
                    header.Item().PaddingTop(8).Table(table =>
                    {
                        table.ColumnsDefinition(c =>
                        {
                            c.ConstantColumn(78);
                            c.RelativeColumn();
                            c.ConstantColumn(78);
                            c.RelativeColumn();
                        });

                        foreach ((string label, string value) in info)
                        {
                            table.Cell().PaddingVertical(1).Text(label).FontColor(Muted);
                            table.Cell().PaddingVertical(1).Text(value);
                        }
                    });
                }

                header.Item().PaddingTop(8).LineHorizontal(1).LineColor(Line);
            });

            page.Content().Column(content =>
            {
                content.Item().Table(table =>
                {
                    table.ColumnsDefinition(c =>
                    {
                        foreach (float w in widths)
                        {
                            c.RelativeColumn(w);
                        }
                    });

                    table.Header(h =>
                    {
                        for (int i = 0; i < columns.Length; i++)
                        {
                            IContainer cell = h.Cell().Background(HeaderFill).PaddingVertical(4).PaddingHorizontal(3);
                            (IsLeft(i, nameColumn, columns) ? cell.AlignLeft() : cell.AlignCenter())
                                .Text(columns[i]).SemiBold();
                        }
                    });

                    foreach (string[] row in rows)
                    {
                        for (int i = 0; i < row.Length; i++)
                        {
                            IContainer cell = table.Cell().BorderBottom(0.5f).BorderColor(Line).PaddingVertical(3).PaddingHorizontal(3);
                            (IsLeft(i, nameColumn, columns) ? cell.AlignLeft() : cell.AlignCenter()).Text(row[i]);
                        }
                    }
                });

                if (footnote != null)
                {
                    content.Item().PaddingTop(8).Text(footnote).FontSize(7.5f).FontColor(Muted);
                }
            });

            page.Footer().Row(row =>
            {
                row.RelativeItem().Text("SwissGrid").FontSize(7.5f).FontColor(Muted);
                row.RelativeItem().AlignRight().Text(x =>
                {
                    x.DefaultTextStyle(s => s.FontSize(7.5f).FontColor(Muted));
                    x.Span("Page ");
                    x.CurrentPageNumber();
                    x.Span(" of ");
                    x.TotalPages();
                });
            });
        }));
    }

    /// <summary>Names are left-aligned, everything else centred.</summary>
    private static bool IsLeft(int index, int nameColumn, string[] columns) =>
        index == nameColumn || columns[index] is "White" or "Black" or "Name";
}
