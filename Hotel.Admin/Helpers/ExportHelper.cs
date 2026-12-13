using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using ClosedXML.Excel;
using Microsoft.Win32;

namespace Hotel.Admin.Helpers;

// One exported column: header text + how to read the value from a row
public sealed record ExportColumn<T>(string Header, Func<T, object?> Value);

/// <summary>
///     Excel (.xlsx) and CSV export for any list. Usage:
///     var path = ExportHelper.AskPath(Window.GetWindow(this), "clients");
///     if (path is null) return;
///     await ExportHelper.WriteAsync(path, "Clients", rows, columns);
///     CSV: UTF-8 with BOM, ';' separator, so it opens directly in Excel (French Windows).
/// </summary>
public static class ExportHelper
{
    public const string FileFilter = "Excel workbook (*.xlsx)|*.xlsx|CSV file (*.csv)|*.csv";

    // Save dialog. Returns null if the user cancels.
    public static string? AskPath(Window? owner, string baseName)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Export",
            Filter = FileFilter,
            FileName = $"{baseName}-{DateTime.Now:yyyyMMdd-HHmm}",
            AddExtension = true
        };
        return dialog.ShowDialog(owner) == true ? dialog.FileName : null;
    }

    /// <summary>
    ///     Full "Export" button flow for a list screen: asks the file, loads the rows (all pages, current
    ///     filters), writes the file and shows the result. Errors are shown in a message, never thrown.
    /// </summary>
    public static async Task ExportListAsync<T>(FrameworkElement view, UIElement button, string baseName,
        string sheetName, Func<Task<List<T>>> loadRows, IReadOnlyList<ExportColumn<T>> columns)
    {
        var owner = Window.GetWindow(view);
        var path = AskPath(owner, baseName);
        if (path is null) return;

        button.IsEnabled = false;
        try
        {
            var rows = await loadRows();
            await WriteAsync(path, sheetName, rows, columns);
            MessageBox.Show($"{rows.Count} row(s) exported to:\n{path}", "Export",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (IOException ex)
        {
            MessageBox.Show("Could not write the file (is it open in Excel?)\n" + ex.Message, "Export failed",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Export failed: " + ex.Message, "Export failed",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            button.IsEnabled = true;
        }
    }

    public static Task WriteAsync<T>(string path, string sheetName, IReadOnlyList<T> rows,
        IReadOnlyList<ExportColumn<T>> columns)
    {
        return Task.Run(() =>
        {
            if (Path.GetExtension(path).Equals(".csv", StringComparison.OrdinalIgnoreCase))
                WriteCsv(path, rows, columns);
            else
                WriteXlsx(path, sheetName, rows, columns);
        });
    }

    private static void WriteXlsx<T>(string path, string sheetName, IReadOnlyList<T> rows,
        IReadOnlyList<ExportColumn<T>> columns)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add(sheetName.Length > 31 ? sheetName[..31] : sheetName);

        for (var c = 0; c < columns.Count; c++)
            sheet.Cell(1, c + 1).Value = columns[c].Header;
        var header = sheet.Range(1, 1, 1, Math.Max(1, columns.Count));
        header.Style.Font.Bold = true;
        header.Style.Fill.BackgroundColor = XLColor.FromHtml("#1F4E78"); // Theme PrimaryColor
        header.Style.Font.FontColor = XLColor.White;

        for (var r = 0; r < rows.Count; r++)
        for (var c = 0; c < columns.Count; c++)
        {
            var cell = sheet.Cell(r + 2, c + 1);
            switch (columns[c].Value(rows[r]))
            {
                case null: break;
                case DateTime d:
                    cell.Value = d;
                    cell.Style.DateFormat.Format = d.TimeOfDay == TimeSpan.Zero ? "dd/mm/yyyy" : "dd/mm/yyyy hh:mm";
                    break;
                case decimal m:
                    cell.Value = m;
                    cell.Style.NumberFormat.Format = "0.00";
                    break;
                case int i: cell.Value = i; break;
                case bool b: cell.Value = b ? "Yes" : "No"; break;
                case var other: cell.Value = other.ToString(); break;
            }
        }

        sheet.SheetView.FreezeRows(1);
        sheet.Columns().AdjustToContents(1, Math.Min(rows.Count + 1, 500));
        workbook.SaveAs(path);
    }

    private static void WriteCsv<T>(string path, IReadOnlyList<T> rows, IReadOnlyList<ExportColumn<T>> columns)
    {
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(";", columns.Select(c => Escape(c.Header))));
        foreach (var row in rows)
            sb.AppendLine(string.Join(";", columns.Select(c => Escape(Format(c.Value(row))))));
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
    }

    private static string Format(object? value)
    {
        return value switch
        {
            null => "",
            DateTime d => d.TimeOfDay == TimeSpan.Zero ? d.ToString("dd/MM/yyyy") : d.ToString("dd/MM/yyyy HH:mm"),
            decimal m => m.ToString("0.00", CultureInfo.CurrentCulture),
            bool b => b ? "Yes" : "No",
            IFormattable f => f.ToString(null, CultureInfo.CurrentCulture),
            _ => value.ToString() ?? ""
        };
    }

    private static string Escape(string text)
    {
        return text.IndexOfAny([';', '"', '\n', '\r']) >= 0 ? "\"" + text.Replace("\"", "\"\"") + "\"" : text;
    }
}