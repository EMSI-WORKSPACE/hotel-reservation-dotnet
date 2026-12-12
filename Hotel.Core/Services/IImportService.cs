namespace Hotel.Core.Services;

// One data row read from an Excel / CSV file (header -> cell text). LineNumber is the line in the file.
public sealed class ImportRow(int lineNumber, IReadOnlyDictionary<string, string> values)
{
    public int LineNumber { get; } = lineNumber;

    // First non-empty value among the accepted header names (case-insensitive), "" if none.
    public string Get(params string[] headers)
    {
        foreach (var h in headers)
            foreach (var (key, value) in values)
                if (string.Equals(key.Trim(), h, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(value))
                    return value.Trim();
        return "";
    }
}

public sealed class ImportResult
{
    public int Created { get; set; }
    public int Updated { get; set; }
    public List<string> Errors { get; } = [];
    public int Total => Created + Updated + Errors.Count;
}

// Imports rows produced by the Excel / CSV export (same headers; French headers also accepted).
// Every row goes through the same validation as the add / edit dialogs. A bad row is reported and skipped.
public interface IImportService
{
    // Headers: Name (Nom), Description, Capacity (Capacite), BasePrice (PrixBase).
    // A type with the same name is updated, otherwise created.
    Task<ImportResult> ImportTypesChambreAsync(IReadOnlyList<ImportRow> rows);

    // Headers: Number (Numero), Floor (Etage), RoomType (Type), Active (EstActive, optional, default yes).
    // A room with the same number is updated, otherwise created. The room type must already exist.
    Task<ImportResult> ImportChambresAsync(IReadOnlyList<ImportRow> rows);
}
