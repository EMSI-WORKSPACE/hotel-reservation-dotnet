using Hotel.Core.Data;
using Hotel.Core.Enums;
using Hotel.Core.Models;
using Hotel.Core.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Client = Hotel.Core.Models.Client;

// Rich demo data (--demo) and its removal (--reset-demo).
// Everything goes through Hotel.Core services. Past reservations and payments use the generic
// IService<T>.AddAsync because the business services only accept future dates and record payments "now";
// availability always comes from IChambreService.GetDisponiblesAsync (same rule as the website) and prices
// from ITarifService.GetPrixParNuitAsync, so there is no double booking and totals use the real tariffs.
internal sealed class DemoSeeder(IServiceProvider services)
{
    public const string DemoEmail = "demo@example.com";
    public const string ClientPassword = "Client123!";
    public const string EmployeePassword = "Demo123!";
    private const string ClientDomain = "@example.com";
    private const string EmployeeDomain = "@palais-aymara.ma";

    // Unavailability periods created by --demo (removed by --reset-demo)
    private static readonly (string Room, int FromDays, int Nights, string Motif)[] Blocks =
    [
        ("103", -70, 4, "Maintenance plomberie"),
        ("206", -28, 3, "Peinture et rafraîchissement"),
        ("302", 30, 8, "Rénovation de la salle de bain")
    ];

    private readonly Random _rng = new(42);
    private readonly DateTime _today = DateTime.Today;
    private readonly DateTime _now = DateTime.Now;
    private readonly IDbContextFactory<HotelDbContext> _factory = services.GetRequiredService<IDbContextFactory<HotelDbContext>>();
    private readonly IChambreService _chambres = services.GetRequiredService<IChambreService>();
    private readonly ITarifService _tarifs = services.GetRequiredService<ITarifService>();
    private readonly IClientService _clients = services.GetRequiredService<IClientService>();
    private readonly IClientAccountService _accounts = services.GetRequiredService<IClientAccountService>();
    private readonly IEmployeService _employes = services.GetRequiredService<IEmployeService>();
    private readonly IIndisponibiliteService _indispos = services.GetRequiredService<IIndisponibiliteService>();
    private readonly IAlerteService _alertes = services.GetRequiredService<IAlerteService>();
    private readonly IService<Reservation> _reservations = services.GetRequiredService<IService<Reservation>>();
    private readonly IService<Paiement> _paiements = services.GetRequiredService<IService<Paiement>>();
    private readonly IService<EmailNotification> _emails = services.GetRequiredService<IService<EmailNotification>>();

    private readonly Dictionary<(int, DateTime), decimal> _priceCache = [];
    private readonly Dictionary<DateTime, int> _occupied = [];
    private readonly List<Booked> _booked = [];
    private readonly HashSet<string> _references = [];
    private List<int> _employeeIds = [];
    private int _roomCount;

    private sealed record Booked(Reservation Reservation, string ClientEmail, List<int> RoomIds);

    // ===================== --demo =====================

    public async Task<int> SeedAsync()
    {
        await using (var db = await _factory.CreateDbContextAsync())
        {
            if (await db.Clients.AnyAsync(c => c.Email == DemoEmail))
            {
                Console.WriteLine($"Demo data already present ({DemoEmail} exists): nothing created.");
                Console.WriteLine("Run with --reset-demo first to recreate it.");
                return 0;
            }

            _roomCount = await db.Chambres.CountAsync(c => c.EstActive);
            if (_roomCount == 0) throw new InvalidOperationException("No active room: run the base seed first.");
        }

        Console.WriteLine("Employees...");
        await CreateEmployeesAsync();

        Console.WriteLine("Unavailability periods...");
        await CreateBlocksAsync();

        Console.WriteLine("Clients...");
        var clients = await CreateClientsAsync();
        var demoClient = clients[0];

        // Period: the last 4 months (current one included) and the next month
        var start = new DateTime(_today.Year, _today.Month, 1).AddMonths(-3);
        var end = new DateTime(_today.Year, _today.Month, 1).AddMonths(2).AddDays(-1);
        Console.WriteLine($"Reservations from {start:dd/MM/yyyy} to {end:dd/MM/yyyy}...");

        await CreateDemoClientReservationsAsync(demoClient);
        var late = await CreateTodayReservationsAsync(clients);
        await FillPeriodAsync(start, end, clients);

        Console.WriteLine("Payments...");
        var (payments, refunds) = await CreatePaymentsAsync(late);

        Console.WriteLine("Client accounts history...");
        var inactive = await FinalizeClientsAsync(clients);

        Console.WriteLine("Emails and alerts...");
        var emails = await CreateEmailsAsync();
        var oldAlerts = await CreateOldAlertsAsync(late);
        var newAlerts = await _alertes.GenerateAsync(_today);

        PrintSummary(clients.Count, inactive, payments, refunds, emails, oldAlerts, newAlerts, start, end);
        return 0;
    }

    private async Task CreateEmployeesAsync()
    {
        var people = new (string Prenom, string Nom, string Matricule, bool Active)[]
        {
            ("Khadija", "Amrani", "EMP002", true),
            ("Youssef", "El Idrissi", "EMP003", true),
            ("Nadia", "Berrada", "EMP004", false)
        };
        var ids = new List<int>();
        await using (var db = await _factory.CreateDbContextAsync())
            ids.AddRange(await db.Employes.Where(e => e.Role == RoleEmploye.Administrateur && e.EstActif)
                .Select(e => e.Id).Take(1).ToListAsync());

        foreach (var p in people)
        {
            var email = $"{DemoNames.EmailLocalPart(p.Prenom, p.Nom)}{EmployeeDomain}";
            // Password given => the service does not e-mail a temporary password
            var e = await _employes.CreateAsync(new Employe
            {
                Prenom = p.Prenom, Nom = p.Nom, Email = email, Telephone = DemoNames.Phone(DemoNames.Maroc, _rng),
                Matricule = p.Matricule, Role = RoleEmploye.Receptionniste,
                DateEmbauche = _today.AddMonths(-_rng.Next(8, 40))
            }, EmployeePassword);
            if (!p.Active) await _employes.SetActiveAsync(e.Id, false);
            ids.Add(e.Id);
            Console.WriteLine($"  {p.Matricule} {p.Prenom} {p.Nom} <{email}> {(p.Active ? "active" : "inactive")}");
        }

        _employeeIds = ids;
    }

    private async Task CreateBlocksAsync()
    {
        var rooms = await AllRoomsAsync();
        foreach (var b in Blocks)
        {
            var room = rooms.First(r => r.Numero == b.Room);
            var from = _today.AddDays(b.FromDays);
            await _indispos.CreateAsync(new Indisponibilite
            {
                ChambreId = room.Id, DateDebut = from, DateFin = from.AddDays(b.Nights), Motif = b.Motif
            });
            Console.WriteLine($"  room {b.Room}: {b.Motif} {from:dd/MM} -> {from.AddDays(b.Nights):dd/MM}");
        }
    }

    private async Task<List<Client>> CreateClientsAsync()
    {
        var created = new List<Client>();
        var usedEmails = new HashSet<string>();

        async Task<Client> Register(string prenom, string nom, string email, DemoNames.Origin o)
        {
            var id = await _accounts.RegisterAsync(new ClientRegistration
            {
                Prenom = prenom, Nom = nom, Email = email, Telephone = DemoNames.Phone(o, _rng),
                Cin = DemoNames.Identity(o, _rng), Adresse = DemoNames.Address(o, _rng), Nationalite = o.Nationalite,
                MotDePasse = ClientPassword
            });
            var c = (await _clients.GetByIdAsync(id))!;
            created.Add(c);
            return c;
        }

        await Register("Sara", "Alaoui", DemoEmail, DemoNames.Maroc);
        usedEmails.Add(DemoEmail);

        while (created.Count < 100)
        {
            var o = DemoNames.PickOrigin(_rng);
            var prenom = o.Prenoms[_rng.Next(o.Prenoms.Length)];
            var nom = o.Noms[_rng.Next(o.Noms.Length)];
            var email = $"{DemoNames.EmailLocalPart(prenom, nom)}{ClientDomain}";
            if (!usedEmails.Add(email)) email = $"{DemoNames.EmailLocalPart(prenom, nom)}{created.Count}{ClientDomain}";
            usedEmails.Add(email);
            await Register(prenom, nom, email, o);
        }

        Console.WriteLine($"  {created.Count} clients (password {ClientPassword})");
        return created;
    }

    // demo@example.com: 1 finished stay, 1 confirmed future stay with a deposit, 1 cancelled stay
    private async Task CreateDemoClientReservationsAsync(Client demo)
    {
        await BookAsync(demo, _today.AddDays(-45), 3, 1, StatutReservation.Terminee, "Double");
        await BookAsync(demo, _today.AddDays(24), 3, 1, StatutReservation.Confirmee, "Suite");
        await BookAsync(demo, _today.AddDays(9), 2, 1, StatutReservation.Annulee, "Twin");
    }

    // Today: arrivals, departures and stays in progress (some of them not fully paid => late payment alerts)
    private async Task<HashSet<int>> CreateTodayReservationsAsync(List<Client> clients)
    {
        var late = new HashSet<int>();
        for (var i = 0; i < 3; i++) // arrivals today
            await BookAsync(Pick(clients), _today, _rng.Next(2, 5), 1, StatutReservation.Confirmee);
        for (var i = 0; i < 2; i++) // departures today
            await BookAsync(Pick(clients), _today.AddDays(-_rng.Next(2, 5)), 0, 1, StatutReservation.EnCours, departure: _today);
        for (var i = 0; i < 5; i++) // in progress
        {
            var arrival = _today.AddDays(-_rng.Next(1, 4));
            var r = await BookAsync(Pick(clients), arrival, 0, 1, StatutReservation.EnCours,
                departure: _today.AddDays(_rng.Next(1, 4)));
            if (r is not null && i < 4) late.Add(r.Id);
        }

        return late;
    }

    // Seasonal filling of the period, day by day, until each night reaches its target occupancy
    private async Task FillPeriodAsync(DateTime start, DateTime end, List<Client> clients)
    {
        // Each client gets 2 to 5 stays (the pool is consumed in random order)
        var pool = clients.Skip(1).SelectMany(c => Enumerable.Repeat(c, _rng.Next(2, 6)))
            .OrderBy(_ => _rng.Next()).ToList();
        var days = Enumerable.Range(0, (end - start).Days + 1).Select(i => start.AddDays(i)).ToList();

        for (var attempt = 0; attempt < 4000; attempt++)
        {
            var deficit = days.Where(d => Occupied(d) < Math.Round(Target(d) * _roomCount)).ToList();
            if (deficit.Count == 0) break;

            var arrival = deficit[_rng.Next(deficit.Count)];
            var nights = _rng.NextDouble() < 0.12 ? _rng.Next(5, 8) : _rng.Next(1, 5);
            var roomCount = _rng.NextDouble() < 0.12 ? 2 : 1;
            var departure = arrival.AddDays(nights);
            var inProgress = arrival < _today && departure > _today;
            var cancelled = !inProgress && arrival != _today && _rng.NextDouble() < 0.10;

            var client = pool.Count > 0 ? pool[^1] : Pick(clients);
            var r = await BookAsync(client, arrival, nights, roomCount, cancelled ? StatutReservation.Annulee : null);
            if (r is not null && pool.Count > 0) pool.RemoveAt(pool.Count - 1);
        }
    }

    // Target occupancy of the nights used to place new stays. Stays last several nights, so the real occupancy ends
    // about 12 points higher: these targets give 40-70 % by month (summer and year-end holidays the highest).
    private static double Target(DateTime d)
    {
        var rate = d.Month switch
        {
            7 or 8 => 0.55,
            9 or 6 => 0.46,
            12 => 0.40,
            10 or 4 or 5 => 0.38,
            1 => 0.35,
            _ => 0.30
        };
        if ((d.Month == 12 && d.Day >= 20) || (d.Month == 1 && d.Day <= 4)) rate = 0.62;
        if (d.DayOfWeek is DayOfWeek.Friday or DayOfWeek.Saturday) rate += 0.06;
        return Math.Min(0.85, rate);
    }

    private int Occupied(DateTime night) => _occupied.GetValueOrDefault(night);

    private Client Pick(List<Client> clients) => clients[1 + _rng.Next(clients.Count - 1)];

    // Creates one reservation on rooms free for these dates (GetDisponiblesAsync = website rule).
    // status null => decided from the dates. Returns null when no room is free.
    private async Task<Reservation?> BookAsync(Client client, DateTime arrival, int nights, int roomCount,
        StatutReservation? status, string? typeName = null, DateTime? departure = null)
    {
        var dep = departure ?? arrival.AddDays(nights);
        nights = (dep - arrival).Days;

        var free = (await _chambres.GetDisponiblesAsync(arrival, dep)).OrderBy(c => c.Numero).ToList();
        if (typeName is not null) free = free.Where(c => c.TypeChambre.Nom == typeName).ToList();
        if (free.Count < roomCount) return null;
        var rooms = free.OrderBy(_ => _rng.Next()).Take(roomCount).ToList();

        var statut = status ?? StatusFor(arrival, dep);
        var guests = rooms.Sum(r => r.TypeChambre.Capacite == 1 ? 1 : _rng.Next(1, r.TypeChambre.Capacite + 1));

        var lines = new List<LigneReservation>();
        foreach (var room in rooms)
        {
            decimal total = 0;
            for (var n = arrival; n < dep; n = n.AddDays(1)) total += await PriceAsync(room.TypeChambreId, n);
            lines.Add(new LigneReservation
            {
                ChambreId = room.Id,
                PrixParNuit = Math.Round(total / nights, 2, MidpointRounding.AwayFromZero) // same rule as the website
            });
        }

        var created = CreationDate(arrival, statut);
        var reservation = new Reservation
        {
            Reference = NewReference(created),
            DateCreation = created,
            DateArrivee = arrival,
            DateDepart = dep,
            NombrePersonnes = guests,
            Statut = statut,
            ClientId = client.Id,
            EmployeId = _rng.NextDouble() < 0.55 ? _employeeIds[_rng.Next(_employeeIds.Count)] : null,
            Lignes = lines,
            TypeRemise = DiscountKind.None
        };
        reservation.CalculerTotal();
        reservation.MontantAvantRemise = reservation.MontantTotal;

        await _reservations.AddAsync(reservation);

        if (statut != StatutReservation.Annulee)
            for (var n = arrival; n < dep; n = n.AddDays(1))
                _occupied[n] = Occupied(n) + rooms.Count;

        _booked.Add(new Booked(reservation, client.Email, rooms.Select(r => r.Id).ToList()));
        return reservation;
    }

    private StatutReservation StatusFor(DateTime arrival, DateTime departure)
    {
        if (departure < _today) return StatutReservation.Terminee;
        if (arrival < _today) return StatutReservation.EnCours; // includes departures today
        if (arrival == _today) return StatutReservation.Confirmee;
        return _rng.NextDouble() < 0.65 ? StatutReservation.Confirmee : StatutReservation.EnAttente;
    }

    // Booked 0 to 45 days before arrival, never in the future. Stays not booked yet at that rate (near future)
    // are spread over the last 2 months, and only a few were booked in the last 2 days ("new reservation" alerts).
    private DateTime CreationDate(DateTime arrival, StatutReservation statut)
    {
        var lead = _rng.NextDouble() < 0.15 ? _rng.Next(0, 3) : _rng.Next(3, 46);
        var date = arrival.AddDays(-lead).AddHours(_rng.Next(8, 22)).AddMinutes(_rng.Next(60));
        if (date <= _now) return date;
        return _rng.NextDouble() < 0.04
            ? _now.AddHours(-_rng.Next(1, 40))
            : _today.AddDays(-_rng.Next(2, 60)).AddHours(_rng.Next(8, 22)).AddMinutes(_rng.Next(60));
    }

    private string NewReference(DateTime created)
    {
        const string hex = "0123456789ABCDEF";
        string reference;
        do
        {
            var suffix = new string(Enumerable.Range(0, 6).Select(_ => hex[_rng.Next(16)]).ToArray());
            reference = $"RES-{created:yyyyMMdd}-{suffix}";
        } while (!_references.Add(reference));

        return reference;
    }

    private async Task<decimal> PriceAsync(int typeId, DateTime night)
    {
        if (!_priceCache.TryGetValue((typeId, night), out var price))
            _priceCache[(typeId, night)] = price = await _tarifs.GetPrixParNuitAsync(typeId, night);
        return price;
    }

    private async Task<List<Chambre>> AllRoomsAsync() =>
        (await _chambres.SearchAsync(null, null, null, "Numero", false, 1, 1000)).Items;

    // ===================== Payments =====================

    private async Task<(int Payments, int Refunds)> CreatePaymentsAsync(HashSet<int> late)
    {
        int count = 0, refunds = 0;

        async Task Pay(Reservation r, decimal amount, DateTime when, StatutPaiement statut = StatutPaiement.Valide)
        {
            if (amount <= 0) return;
            if (when > _now) when = _now.AddMinutes(-_rng.Next(5, 600));
            if (when < r.DateCreation) when = r.DateCreation.AddMinutes(_rng.Next(5, 120));
            await _paiements.AddAsync(new Paiement
            {
                ReservationId = r.Id, Montant = amount, DatePaiement = when, Statut = statut,
                Mode = (ModePaiement)_rng.Next(3) // Especes, Carte, Virement
            });
            count++;
        }

        decimal Deposit(Reservation r) => Math.Round(r.MontantTotal * (0.30m + 0.05m * _rng.Next(5)), 0);

        foreach (var b in _booked)
        {
            var r = b.Reservation;
            var atArrival = r.DateArrivee.AddHours(_rng.Next(14, 20));
            switch (r.Statut)
            {
                case StatutReservation.Terminee:
                case StatutReservation.EnCours when !late.Contains(r.Id):
                case StatutReservation.Confirmee when r.DateArrivee == _today:
                    if (_rng.NextDouble() < 0.5)
                    {
                        var deposit = Deposit(r);
                        await Pay(r, deposit, r.DateCreation.AddHours(_rng.Next(1, 30)));
                        await Pay(r, r.MontantTotal - deposit, atArrival);
                    }
                    else
                    {
                        await Pay(r, r.MontantTotal, r.Statut == StatutReservation.Terminee ? r.DateDepart.AddHours(10) : atArrival);
                    }

                    break;
                case StatutReservation.EnCours: // late: deposit only, or nothing
                    if (_rng.NextDouble() < 0.6) await Pay(r, Deposit(r), r.DateCreation.AddHours(_rng.Next(1, 30)));
                    break;
                case StatutReservation.Confirmee:
                    if (b.ClientEmail == DemoEmail || _rng.NextDouble() < 0.5)
                        await Pay(r, Deposit(r), r.DateCreation.AddHours(_rng.Next(1, 30)));
                    break;
                case StatutReservation.Annulee when refunds < 2:
                    await Pay(r, Deposit(r), r.DateCreation.AddHours(_rng.Next(1, 30)), StatutPaiement.Rembourse);
                    refunds++;
                    break;
            }
        }

        return (count, refunds);
    }

    // Older "client since" dates, and 4 deactivated accounts (clients with past stays only)
    private async Task<int> FinalizeClientsAsync(List<Client> clients)
    {
        var firstStay = _booked.GroupBy(b => b.Reservation.ClientId)
            .ToDictionary(g => g.Key, g => g.Min(b => b.Reservation.DateCreation));
        foreach (var c in clients)
        {
            var since = firstStay.TryGetValue(c.Id, out var first) ? first : _now.AddDays(-_rng.Next(5, 120));
            c.DateCreation = since.AddDays(-_rng.Next(1, 200));
            await _clients.UpdateAsync(c);
        }

        var pastOnly = clients.Skip(1)
            .Where(c => _booked.Any(b => b.Reservation.ClientId == c.Id) &&
                        _booked.Where(b => b.Reservation.ClientId == c.Id)
                            .All(b => b.Reservation.Statut is StatutReservation.Terminee or StatutReservation.Annulee))
            .Take(4).ToList();
        foreach (var c in pastOnly) await _clients.SetActiveAsync(c.Id, false);
        return pastOnly.Count;
    }

    // ===================== Emails (history only, nothing is sent) =====================

    private async Task<int> CreateEmailsAsync()
    {
        var count = 0;
        var recent = _booked.OrderByDescending(b => b.Reservation.DateCreation).Take(40).ToList();
        foreach (var (b, i) in recent.Select((b, i) => (b, i)))
        {
            var r = b.Reservation;
            var cancelled = r.Statut == StatutReservation.Annulee;
            var title = cancelled ? "Réservation annulée" : "Réservation confirmée";
            if (!cancelled && r.Statut == StatutReservation.EnAttente) continue;

            // Mostly sent; a few failed (Retry button) and a few still waiting
            var statut = i % 9 == 4 ? StatutEmail.Echec : i % 11 == 7 ? StatutEmail.EnAttente : StatutEmail.Envoye;
            var sentAt = r.DateCreation.AddMinutes(_rng.Next(1, 30));
            await _emails.AddAsync(new EmailNotification
            {
                ReservationId = r.Id,
                Destinataire = b.ClientEmail,
                Sujet = $"{title} - {r.Reference}",
                Corps = $"<h2>{title}</h2><p>Référence : {r.Reference}<br/>Arrivée : {r.DateArrivee:dd/MM/yyyy}<br/>" +
                        $"Départ : {r.DateDepart:dd/MM/yyyy}<br/>Total : {r.MontantTotal:N2} MAD</p>",
                Statut = statut,
                DateEnvoi = statut == StatutEmail.Envoye ? (sentAt > _now ? _now : sentAt) : null
            });
            count++;
            if (count >= 25) break;
        }

        return count;
    }

    // ===================== Alerts of the previous days =====================

    private async Task<int> CreateOldAlertsAsync(HashSet<int> late)
    {
        var count = 0;

        async Task Add(TypeAlerte type, Reservation r, DateTime when, string message, bool read)
        {
            await _alertes.AddAsync(new Alerte
            {
                Type = type, ReservationId = r.Id, DateCreation = when, Message = message, EstLue = read
            });
            count++;
        }

        string Name(Booked b) => b.ClientEmail.Split('@')[0];

        foreach (var b in _booked.Where(b => b.Reservation.DateArrivee >= _today.AddDays(-6) &&
                                             b.Reservation.DateArrivee < _today &&
                                             b.Reservation.Statut != StatutReservation.Annulee).Take(6))
        {
            var r = b.Reservation;
            await Add(TypeAlerte.ArriveeDuJour, r, r.DateArrivee.AddHours(7),
                $"Arrival today: {Name(b)}, reservation {r.Reference} ({r.NombrePersonnes} guest(s)).",
                read: r.DateArrivee < _today.AddDays(-1));
        }

        foreach (var b in _booked.Where(b => b.Reservation.DateDepart >= _today.AddDays(-5) &&
                                             b.Reservation.DateDepart < _today &&
                                             b.Reservation.Statut == StatutReservation.Terminee).Take(4))
        {
            var r = b.Reservation;
            await Add(TypeAlerte.DepartDuJour, r, r.DateDepart.AddHours(7),
                $"Departure today: {Name(b)}, reservation {r.Reference}.", read: true);
        }

        foreach (var b in _booked.Where(b => b.Reservation.DateCreation >= _now.AddDays(-7) &&
                                             b.Reservation.DateCreation < _now.AddDays(-2)).Take(5))
        {
            var r = b.Reservation;
            await Add(TypeAlerte.NouvelleReservation, r, r.DateCreation.AddMinutes(2),
                $"New reservation {r.Reference} ({r.DateArrivee:dd/MM/yyyy} - {r.DateDepart:dd/MM/yyyy}).",
                read: _rng.NextDouble() < 0.6);
        }

        // One late payment reported yesterday and already read (today's generation adds the unread ones)
        var lateOne = _booked.FirstOrDefault(b => late.Contains(b.Reservation.Id));
        if (lateOne is not null)
            await Add(TypeAlerte.PaiementEnRetard, lateOne.Reservation, _today.AddDays(-1).AddHours(9),
                $"Late payment: reservation {lateOne.Reservation.Reference}.", read: true);

        return count;
    }

    // ===================== Summary =====================

    private void PrintSummary(int clients, int inactive, int payments, int refunds, int emails, int oldAlerts,
        int newAlerts, DateTime start, DateTime end)
    {
        var res = _booked.Select(b => b.Reservation).ToList();
        Console.WriteLine();
        Console.WriteLine("===== Demo data created =====");
        Console.WriteLine($"Employees: 3 receptionists (2 active, 1 inactive), password {EmployeePassword}");
        Console.WriteLine($"Clients: {clients} ({inactive} deactivated), password {ClientPassword}");
        Console.WriteLine($"Reservations: {res.Count} ({res.Sum(r => r.Lignes.Count)} room lines, " +
                          $"{res.Count(r => r.Lignes.Count > 1)} with 2 rooms)");
        foreach (var g in res.GroupBy(r => r.Statut).OrderBy(g => g.Key))
            Console.WriteLine($"  {g.Key}: {g.Count()}");
        Console.WriteLine($"Today: {res.Count(r => r.DateArrivee == _today && r.Statut != StatutReservation.Annulee)} arrivals, " +
                          $"{res.Count(r => r.DateDepart == _today && r.Statut != StatutReservation.Annulee)} departures, " +
                          $"{res.Count(r => r.DateArrivee < _today && r.DateDepart > _today && r.Statut == StatutReservation.EnCours)} stays in progress");
        Console.WriteLine($"Payments: {payments} ({refunds} refunded)");
        Console.WriteLine($"Unavailability periods: {Blocks.Length}");
        Console.WriteLine($"Emails (history, not sent): {emails}");
        Console.WriteLine($"Alerts: {oldAlerts} from the previous days + {newAlerts} generated today");
        Console.WriteLine("Occupancy by month (room-nights booked / available):");
        for (var m = new DateTime(start.Year, start.Month, 1); m <= end; m = m.AddMonths(1))
        {
            var daysInMonth = DateTime.DaysInMonth(m.Year, m.Month);
            var booked = Enumerable.Range(0, daysInMonth).Sum(i => Occupied(m.AddDays(i)));
            Console.WriteLine($"  {m:MM/yyyy}: {booked * 100.0 / (_roomCount * daysInMonth):0} %");
        }
    }

    // ===================== --reset-demo =====================

    // Removes only what --demo created: @example.com clients and everything linked to them, the demo employees
    // and the demo unavailability periods. Never the admin, room types, rooms, tariffs or photos.
    public async Task<int> ResetAsync()
    {
        await using var db = await _factory.CreateDbContextAsync();
        await using var tx = await db.Database.BeginTransactionAsync();

        var clients = await db.Clients.Where(c => c.Email.EndsWith(ClientDomain)).ToListAsync();
        var clientIds = clients.Select(c => c.Id).ToList();
        var reservations = await db.Reservations.Where(r => clientIds.Contains(r.ClientId)).ToListAsync();
        var resIds = reservations.Select(r => r.Id).ToList();
        var employees = await db.Employes.Where(e => e.Email.EndsWith(EmployeeDomain)).ToListAsync();
        var employeeIds = employees.Select(e => e.Id).ToList();
        var motifs = Blocks.Select(b => b.Motif).ToList();

        var payments = await db.Paiements.Where(p => resIds.Contains(p.ReservationId)).ToListAsync();
        var lines = await db.LignesReservation.Where(l => resIds.Contains(l.ReservationId)).ToListAsync();
        var alerts = await db.Alertes.Where(a => a.ReservationId != null && resIds.Contains(a.ReservationId.Value)).ToListAsync();
        var emails = await db.Emails.Where(e => (e.ReservationId != null && resIds.Contains(e.ReservationId.Value)) ||
                                                e.Destinataire.EndsWith(ClientDomain)).ToListAsync();
        var sessions = await db.UserSessions.Where(s => (s.UserType == "Client" && clientIds.Contains(s.UserId)) ||
                                                        (s.UserType == "Admin" && employeeIds.Contains(s.UserId))).ToListAsync();
        var blocks = await db.Indisponibilites.Where(i => motifs.Contains(i.Motif)).ToListAsync();
        var handled = await db.Reservations.Where(r => r.EmployeId != null && employeeIds.Contains(r.EmployeId.Value) &&
                                                       !clientIds.Contains(r.ClientId)).ToListAsync();

        db.RemoveRange(payments);
        db.RemoveRange(lines);
        db.RemoveRange(alerts);
        db.RemoveRange(emails);
        db.RemoveRange(sessions);
        db.RemoveRange(blocks);
        foreach (var r in handled) r.EmployeId = null; // reservations of real clients keep existing
        await db.SaveChangesAsync();
        db.RemoveRange(reservations);
        await db.SaveChangesAsync();
        db.RemoveRange(clients);
        db.RemoveRange(employees);
        await db.SaveChangesAsync();
        await tx.CommitAsync();

        Console.WriteLine($"Demo data removed: {clients.Count} clients, {reservations.Count} reservations, " +
                          $"{payments.Count} payments, {alerts.Count} alerts, {emails.Count} emails, " +
                          $"{employees.Count} employees, {blocks.Count} unavailability periods.");
        return 0;
    }
}
