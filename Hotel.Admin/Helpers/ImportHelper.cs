using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using ClosedXML.Excel;
using Hotel.Core.Services;
using Microsoft.Win32;

namespace Hotel.Admin.Helpers;

/// <summary>
///     Reads .xlsx / .csv files (first row = headers) into ImportRow, and runs the "Import" button flow.
///     The import rules themselves are in Hotel.Core (IImportService).
/// </summary>
public static class ImportHelper
{
    public const string FileFilter =
        "Excel or CSV (*.xlsx;*.csv)|*.xlsx;*.csv|Excel workbook (*.xlsx)|*.xlsx|CSV file (*.csv)|*.csv";

    private const int MaxErrorsShown = 15;

    /// <summary>
    ///     Full "Import" button flow: choose a file, read it, confirm, import, show the summary.
    ///     Returns true if something was created or updated (the caller reloads its list).
    /// </summary>
    public static async Task<bool> ImportFileAsync(FrameworkElement view, UIElement button, string what,
        string expectedHeaders, Func<IReadOnlyList<ImportRow>, Task<ImportResult>> import)
    {
        var picker = new OpenFileDialog { Title = $"Import {what}", Filter = FileFilter };
        if (picker.ShowDialog(Window.GetWindow(view)) != true) return false;

        button.IsEnabled = false;
        try
        {
            var rows = await ReadAsync(picker.FileName);
            if (rows.Count == 0)
            {
                MessageBox.Show($"No data row found.\nExpected headers on the first line: {expectedHeaders}",
                    "Import", MessageBoxButton.OK, MessageBoxImage.Information);
                return false;
            }

            if (MessageBox.Show($"Import {rows.Count} row(s) of {what} from\n{Path.GetFileName(picker.FileName)}?\n\n" +
                                "Existing items with the same name / number are updated.",
                    "Confirm import", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                return false;

            var result = await import(rows);
            var summary =
                new StringBuilder(
                    $"Created: {result.Created}\nUpdated: {result.Updated}\nErrors: {result.Errors.Count}");
            if (result.Errors.Count > 0)
            {
                summary.Append("\n\n").AppendJoin("\n", result.Errors.Take(MaxErrorsShown));
                if (result.Errors.Count > MaxErrorsShown)
                    summary.Append($"\n... and {result.Errors.Count - MaxErrorsShown} more.");
            }

            MessageBox.Show(summary.ToString(), "Import finished", MessageBoxButton.OK,
                result.Errors.Count == 0 ? MessageBoxImage.Information : MessageBoxImage.Warning);
            return result.Created + result.Updated > 0;
        }
        catch (IOException ex)
        {
            MessageBox.Show("Could not read the file (is it open in Excel?)\n" + ex.Message, "Import failed",
                MessageBoxButton.OK, MessageBoxImage.Error);
            return false;
        }
        catch (Exception ex)
        {
            MessageBox.Show("Import failed: " + ex.Message, "Import failed", MessageBoxButton.OK,
                MessageBoxImage.Error);
            return false;
        }
        finally
        {
            button.IsEnabled = true;
        }
    }

    public static Task<List<ImportRow>> ReadAsync(string path)
    {
        return Task.Run(() => Path.GetExtension(path).Equals(".csv", StringComparison.OrdinalIgnoreCase)
            ? ReadCsv(path)
            : ReadXlsx(path));
    }

    private static List<ImportRow> ReadXlsx(string path)
    {
        // FileShare.ReadWrite: still readable while the file is open in Excel
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var workbook = new XLWorkbook(stream);
        var sheet = workbook.Worksheets.First();
        var used = sheet.RangeUsed();
        if (used is null) return [];

        var firstRow = used.FirstRow().RowNumber();
        var lastRow = used.LastRow().RowNumber();
        var lastCol = used.LastColumn().ColumnNumber();
        var headers = Enumerable.Range(1, lastCol).Select(c => sheet.Cell(firstRow, c).GetString().Trim()).ToList();

        var rows = new List<ImportRow>();
        for (var r = firstRow + 1; r <= lastRow; r++)
        {
            var values = new Dictionary<string, string>();
            for (var c = 1; c <= lastCol; c++)
                if (headers[c - 1].Length > 0)
                    values[headers[c - 1]] = CellText(sheet.Cell(r, c));
            if (values.Values.Any(v => v.Length > 0)) rows.Add(new ImportRow(r, values));
        }

        return rows;
    }

    // Numbers in invariant format ("450.5"), dates as yyyy-MM-dd, everything else as displayed text
    private static string CellText(IXLCell cell)
    {
        var value = cell.Value;
        if (value.IsNumber) return value.GetNumber().ToString(CultureInfo.InvariantCulture);
        if (value.IsDateTime) return value.GetDateTime().ToString("yyyy-MM-dd");
        if (value.IsBoolean) return value.GetBoolean() ? "yes" : "no";
        return cell.GetString().Trim();
    }

    private static List<ImportRow> ReadCsv(string path)
    {
        string[] lines;
        using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        using (var reader = new StreamReader(stream, Encoding.UTF8, true))
        {
            lines = reader.ReadToEnd().Replace("\r\n", "\n").Split('\n');
        }

        var headerIndex = Array.FindIndex(lines, l => l.Trim().Length > 0);
        if (headerIndex < 0) return [];

        // Separator: the one used in the header line (';' from French Excel, ',' or tab otherwise)
        var header = lines[headerIndex];
        var separator = new[] { ';', ',', '\t' }.OrderByDescending(s => header.Count(ch => ch == s)).First();
        var headers = SplitCsvLine(header, separator).Select(h => h.Trim()).ToList();

        var rows = new List<ImportRow>();
        for (var i = headerIndex + 1; i < lines.Length; i++)
        {
            if (lines[i].Trim().Length == 0) continue;
            var cells = SplitCsvLine(lines[i], separator);
            var values = new Dictionary<string, string>();
            for (var c = 0; c < headers.Count; c++)
                if (headers[c].Length > 0)
                    values[headers[c]] = c < cells.Count ? cells[c].Trim() : "";
            rows.Add(new ImportRow(i + 1, values));
        }

        return rows;
    }

    // Handles quoted values ("a;b", "say ""hi""")
    private static List<string> SplitCsvLine(string line, char separator)
    {
        var cells = new List<string>();
        var current = new StringBuilder();
        var quoted = false;
        for (var i = 0; i < line.Length; i++)
        {
            var ch = line[i];
            if (quoted)
            {
                if (ch == '"' && i + 1 < line.Length && line[i + 1] == '"')
                {
                    current.Append('"');
                    i++;
                }
                else if (ch == '"')
                {
                    quoted = false;
                }
                else
                {
                    current.Append(ch);
                }
            }
            else if (ch == '"')
            {
                quoted = true;
            }
            else if (ch == separator)
            {
                cells.Add(current.ToString());
                current.Clear();
            }
            else
            {
                current.Append(ch);
            }
        }

        cells.Add(current.ToString());
        return cells;
    }
}