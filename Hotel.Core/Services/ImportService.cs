using System.Globalization;
using Hotel.Core.Models;

namespace Hotel.Core.Services;

public class ImportService(ITypeChambreService types, IChambreService rooms) : IImportService
{
    public async Task<ImportResult> ImportTypesChambreAsync(IReadOnlyList<ImportRow> rows)
    {
        var result = new ImportResult();
        var existing = await LoadTypeIdsAsync();

        foreach (var row in rows)
            try
            {
                var name = row.Get("Name", "Nom");
                if (!TryInt(row.Get("Capacity", "Capacite", "Capacité"), out var capacity))
                    throw new ArgumentException("Capacity must be a whole number.");
                if (!TryDecimal(row.Get("BasePrice", "PrixBase", "Price", "Prix"), out var price))
                    throw new ArgumentException("BasePrice must be a number.");

                var type = new TypeChambre
                {
                    Nom = name,
                    Description = row.Get("Description"),
                    Capacite = capacity,
                    PrixBase = price
                };

                if (existing.TryGetValue(name, out var id))
                {
                    type.Id = id;
                    await types.SaveAsync(type);
                    result.Updated++;
                }
                else
                {
                    existing[name.Trim()] = await types.CreateAsync(type); // a later duplicate line updates it
                    result.Created++;
                }
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
            {
                result.Errors.Add($"Line {row.LineNumber}: {ex.Message}");
            }

        return result;
    }

    public async Task<ImportResult> ImportChambresAsync(IReadOnlyList<ImportRow> rows)
    {
        var result = new ImportResult();
        var typeIds = await LoadTypeIdsAsync();
        var roomIds = (await rooms.GetAllAsync())
            .GroupBy(c => c.Numero.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().Id, StringComparer.OrdinalIgnoreCase);

        foreach (var row in rows)
            try
            {
                var number = row.Get("Number", "Numero", "Numéro");
                if (!TryInt(row.Get("Floor", "Etage", "Étage"), out var floor))
                    throw new ArgumentException("Floor must be a whole number.");
                var typeName = row.Get("RoomType", "Type", "TypeChambre");
                if (typeName.Length == 0)
                    throw new ArgumentException("RoomType is required.");
                if (!typeIds.TryGetValue(typeName, out var typeId))
                    throw new ArgumentException(
                        $"Unknown room type \"{typeName}\". Import or create the room types first.");
                var activeText = row.Get("Active", "EstActive", "Actif");
                if (!TryBool(activeText, out var active))
                    throw new ArgumentException($"Active must be Yes or No (found \"{activeText}\").");

                var room = new Chambre { Numero = number, Etage = floor, TypeChambreId = typeId, EstActive = active };
                if (roomIds.TryGetValue(number, out var id))
                {
                    room.Id = id;
                    await rooms.SaveAsync(room);
                    result.Updated++;
                }
                else
                {
                    roomIds[number.Trim()] = await rooms.CreateAsync(room); // validates number, floor and uniqueness
                    result.Created++;
                }
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
            {
                result.Errors.Add($"Line {row.LineNumber}: {ex.Message}");
            }

        return result;
    }

    private async Task<Dictionary<string, int>> LoadTypeIdsAsync()
    {
        return (await types.GetAllAsync())
            .GroupBy(t => t.Nom.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().Id, StringComparer.OrdinalIgnoreCase);
    }

    // "12,5" and "12.5" both accepted
    private static bool TryDecimal(string text, out decimal value)
    {
        return decimal.TryParse(text.Replace(" ", "").Replace(',', '.'), NumberStyles.Number,
            CultureInfo.InvariantCulture, out value);
    }

    // "3" and "3.0" (Excel numbers) both accepted
    private static bool TryInt(string text, out int value)
    {
        value = 0;
        if (!TryDecimal(text, out var d) || d != Math.Floor(d) || d is < int.MinValue or > int.MaxValue) return false;
        value = (int)d;
        return true;
    }

    // Empty = yes (new rooms are active by default)
    private static bool TryBool(string text, out bool value)
    {
        switch (text.Trim().ToLowerInvariant())
        {
            case "" or "yes" or "y" or "true" or "1" or "oui" or "o" or "vrai":
                value = true;
                return true;
            case "no" or "n" or "false" or "0" or "non" or "faux":
                value = false;
                return true;
            default:
                value = false;
                return false;
        }
    }
}