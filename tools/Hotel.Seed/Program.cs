// Demo data of the hotel.
//   (no option)    room types, rooms, seasonal tariffs and photos (the catalog). No client, no reservation.
//   --demo         the catalog + a rich demo data set (employees, clients, reservations, payments, alerts...),
//                  see DemoSeeder. Does nothing if the demo data already exists.
//   --reset-demo   removes only what --demo created (never the admin, types, rooms, tariffs or photos).
// Everything goes through the Hotel.Core services. Safe to run several times (no duplicates).
//
// Usage (from the repository root): dotnet run --project tools/Hotel.Seed [-- --demo | -- --reset-demo]
// Needs the .env of the repository (DB_* and IMAGES_DIR).

using Hotel.Core.Data;
using Hotel.Core.Models;
using Hotel.Core.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

var photosDir = Path.Combine(AppContext.BaseDirectory, "photos");

var catalog = new SeedType[]
{
    new("Simple", 1, 450m, "Chambre confortable pour une personne, lit simple, bureau, Wi-Fi.",
        1, ["101", "102", "103"], ["chambre1.jpeg", "bureau1.jpeg"]),
    new("Double", 2, 700m, "Chambre spacieuse avec lit double, salle de bain privée, Wi-Fi.",
        2, ["201", "202", "203", "204"], ["chambreblanche.jpeg", "detailblanche.png", "dressingblanc.jpeg"]),
    new("Twin", 2, 750m, "Deux lits séparés, idéale pour amis ou collègues.",
        2, ["205", "206"], ["chambretraditionnelle.jpeg", "cheminetraditionnelle.jpeg"]),
    new("Familiale", 4, 1100m, "Grande chambre avec un lit double et deux lits simples.",
        3, ["301", "302"], ["chambreaccueil.png", "accueilriad.png"]),
    new("Suite", 2, 1800m, "Suite avec salon séparé, vue sur la ville, minibar.",
        4, ["401", "402"], ["vue1.jpeg", "hammamtraditionnele.png"])
};

// Seasonal tariffs applied to every type: label, first night, last night (included), increase on the base price
var seasons = new (string Libelle, DateTime Debut, DateTime Fin, decimal Hausse)[]
{
    ("Fêtes de fin d'année", new DateTime(2026, 12, 20), new DateTime(2027, 1, 5), 0.20m),
    ("Été", new DateTime(2027, 7, 1), new DateTime(2027, 8, 31), 0.30m)
};

try
{
    var services = new ServiceCollection().AddHotelData(DbConfig.ConnectionString()).BuildServiceProvider();

    if (args.Contains("--reset-demo"))
        return await new DemoSeeder(services).ResetAsync();

    var factory = services.GetRequiredService<IDbContextFactory<HotelDbContext>>();
    var types = services.GetRequiredService<ITypeChambreService>();
    var rooms = services.GetRequiredService<IChambreService>();
    var tarifs = services.GetRequiredService<ITarifService>();
    var images = services.GetRequiredService<IImageChambreService>();

    var missingPhotos = catalog.SelectMany(t => t.Photos).Where(p => !File.Exists(Path.Combine(photosDir, p))).ToList();
    if (missingPhotos.Count > 0)
        throw new InvalidOperationException($"Photos not found in {photosDir}: {string.Join(", ", missingPhotos)}");
    if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("IMAGES_DIR")))
        throw new InvalidOperationException(
            "IMAGES_DIR is missing in .env (absolute path of Hotel.Client/wwwroot/uploads/rooms on this machine).");

    List<string> existing;
    await using (var db = await factory.CreateDbContextAsync())
        existing = await db.TypesChambre.Select(t => t.Nom).ToListAsync();

    int created = 0, skipped = 0;
    foreach (var t in catalog)
    {
        if (existing.Contains(t.Nom, StringComparer.OrdinalIgnoreCase))
        {
            Console.WriteLine($"- {t.Nom}: already exists, skipped");
            skipped++;
            continue;
        }

        var typeId = await types.CreateAsync(new TypeChambre
        {
            Nom = t.Nom, Capacite = t.Capacite, PrixBase = t.PrixBase, Description = t.Description
        });

        foreach (var numero in t.Rooms)
        {
            if (await rooms.NumeroExistsAsync(numero))
            {
                Console.WriteLine($"  room {numero} already exists, not created");
                continue;
            }

            await rooms.CreateAsync(new Chambre { Numero = numero, Etage = t.Etage, EstActive = true, TypeChambreId = typeId });
        }

        foreach (var s in seasons)
            await tarifs.CreateAsync(new Tarif
            {
                TypeChambreId = typeId,
                Libelle = s.Libelle,
                DateDebut = s.Debut,
                DateFin = s.Fin,
                PrixParNuit = Math.Round(t.PrixBase * (1 + s.Hausse), 2)
            });

        // Copied into IMAGES_DIR; the first photo becomes the main one
        foreach (var photo in t.Photos)
            await images.AddImageAsync(typeId, Path.Combine(photosDir, photo));

        Console.WriteLine($"+ {t.Nom}: rooms {string.Join(", ", t.Rooms)}, {seasons.Length} tariffs, {t.Photos.Length} photos");
        created++;
    }

    Console.WriteLine($"Done: {created} room type(s) created, {skipped} skipped.");
    return args.Contains("--demo") ? await new DemoSeeder(services).SeedAsync() : 0;
}
catch (Exception ex)
{
    Console.Error.WriteLine("Seed failed: " + (ex.InnerException?.Message ?? ex.Message));
    return 1;
}

internal sealed record SeedType(
    string Nom,
    int Capacite,
    decimal PrixBase,
    string Description,
    int Etage,
    string[] Rooms,
    string[] Photos);
