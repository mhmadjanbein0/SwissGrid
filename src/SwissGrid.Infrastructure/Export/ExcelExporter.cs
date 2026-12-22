using ClosedXML.Excel;
using SwissGrid.Core.Models;
using SwissGrid.Core.Standings;

namespace SwissGrid.Infrastructure.Export;

/// <summary>
/// Writes the whole tournament to one Excel workbook: Standings, Crosstable, one sheet per
/// round and the player list. Every sheet starts with the tournament name and information.
/// </summary>
public static class ExcelExporter
{
    private static readonly XLColor HeaderFill = XLColor.FromHtml("#EDF1F7");
    private static readonly XLColor TitleColor = XLColor.FromHtml("#16213A");

    public static void Export(Tournament tournament, IReadOnlyList<StandingEntry> standings, string filePath)
    {
        using var workbook = new XLWorkbook();

        AddTable(workbook.AddWorksheet("Standings"), tournament, "Standings",
            ExportContent.StandingsColumns, standings.Select(ExportContent.StandingsRow), ExportContent.TieBreakLegend);

        AddCrosstable(workbook.AddWorksheet("Crosstable"), tournament, standings);

        foreach (Round round in tournament.Rounds)
        {
            AddTable(workbook.AddWorksheet($"Round {round.Number}"), tournament, $"Round {round.Number} pairings",
                ExportContent.PairingColumns, round.Matches.Select(m => ExportContent.PairingRow(m, tournament)), null);
        }

        AddTable(workbook.AddWorksheet("Players"), tournament, "Players",
            new[] { "No.", "Title", "Name", "Rating", "FIDE ID", "Nationality", "Date of birth" },
            tournament.Players.Select(p => new[]
            {
                p.Id.ToString(), p.HasTitle ? p.Title.ToString() : string.Empty, p.FullName,
                p.Rating > 0 ? p.Rating.ToString() : string.Empty, p.FideId?.ToString() ?? string.Empty,
                p.Nationality ?? string.Empty, p.DateOfBirth?.ToString("yyyy-MM-dd") ?? string.Empty
            }), null);

        workbook.SaveAs(filePath);
    }

    private static void AddCrosstable(IXLWorksheet sheet, Tournament tournament, IReadOnlyList<StandingEntry> standings)
    {
        Dictionary<int, int> rankById = standings.Select((s, i) => (s.Player.Id, Position: i + 1))
            .ToDictionary(x => x.Id, x => x.Position);

        var columns = new List<string> { "No.", "Name", "Rtg" };
        columns.AddRange(tournament.Rounds.Select(r => $"R{r.Number}"));
        columns.Add("Pts");

        IEnumerable<string[]> rows = standings.Select((s, i) =>
        {
            var row = new List<string> { (i + 1).ToString(), s.Player.DisplayName, s.Player.Rating > 0 ? s.Player.Rating.ToString() : "–" };
            row.AddRange(tournament.Rounds.Select(r => ExportContent.CrosstableCell(tournament, r, s.Player.Id, rankById)));
            row.Add(ExportContent.Points(s.Points));
            return row.ToArray();
        });

        AddTable(sheet, tournament, "Crosstable", columns.ToArray(), rows,
            "Each round: final rank of the opponent, colour (w/b) and result.");
    }

    private static void AddTable(IXLWorksheet sheet, Tournament tournament, string title, string[] columns,
                                 IEnumerable<string[]> rows, string? footnote)
    {
        sheet.Cell(1, 1).Value = tournament.Name;
        sheet.Cell(1, 1).Style.Font.SetBold().Font.SetFontSize(14).Font.SetFontColor(TitleColor);
        sheet.Cell(2, 1).Value = title;
        sheet.Cell(2, 1).Style.Font.SetFontColor(XLColor.FromHtml("#68748B"));

        // Event information in two label/value pairs per line.
        IReadOnlyList<(string Label, string Value)> info = ExportContent.InfoLines(tournament);
        int row = 3;
        for (int i = 0; i < info.Count; i += 2)
        {
            for (int pair = 0; pair < 2 && i + pair < info.Count; pair++)
            {
                int column = 1 + pair * 3;
                sheet.Cell(row, column).Value = info[i + pair].Label;
                sheet.Cell(row, column).Style.Font.SetFontColor(XLColor.FromHtml("#68748B"));
                sheet.Cell(row, column + 1).Value = info[i + pair].Value;
            }

            row++;
        }

        int headerRow = row + 1;
        for (int c = 0; c < columns.Length; c++)
        {
            IXLCell cell = sheet.Cell(headerRow, c + 1);
            cell.Value = columns[c];
            cell.Style.Font.SetBold().Fill.SetBackgroundColor(HeaderFill);
        }

        int r = headerRow + 1;
        foreach (string[] values in rows)
        {
            for (int c = 0; c < values.Length; c++)
            {
                SetValue(sheet.Cell(r, c + 1), values[c], isText: TextColumns.Contains(columns[c]));
            }

            r++;
        }

        IXLRange table = sheet.Range(headerRow, 1, Math.Max(r - 1, headerRow), columns.Length);
        table.Style.Border.SetOutsideBorder(XLBorderStyleValues.Thin).Border.SetInsideBorder(XLBorderStyleValues.Hair);
        table.Style.Border.SetOutsideBorderColor(XLColor.FromHtml("#C8D0DD")).Border.SetInsideBorderColor(XLColor.FromHtml("#E2E6EE"));

        if (footnote != null)
        {
            sheet.Cell(r + 1, 1).Value = footnote;
            sheet.Cell(r + 1, 1).Style.Font.SetFontSize(9).Font.SetFontColor(XLColor.FromHtml("#68748B"));
        }

        sheet.SheetView.FreezeRows(headerRow);
        sheet.Columns(1, columns.Length).AdjustToContents(headerRow, r);
    }

    /// <summary>Columns typed by the user: always text, even when a name looks like a number ("Nan", "1E5").</summary>
    private static readonly HashSet<string> TextColumns = new() { "Name", "White", "Black", "Title", "Nationality" };

    /// <summary>
    /// Numbers are written as numbers, so they can be sorted and summed in Excel. Points
    /// such as "3½" become 3.5.
    /// </summary>
    private static void SetValue(IXLCell cell, string text, bool isText)
    {
        if (isText)
        {
            cell.Value = text;
            return;
        }

        if (text.EndsWith('½') && (text.Length == 1 || text[..^1].All(char.IsAsciiDigit)))
        {
            text = (text.Length == 1 ? "0" : text[..^1]) + ".5";
        }

        if (double.TryParse(text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture,
                out double number))
        {
            cell.Value = number;
            if (text.StartsWith('+'))
            {
                cell.Style.NumberFormat.Format = "+0.#;-0.#;0";
            }

            return;
        }

        cell.Value = text;
    }
}
