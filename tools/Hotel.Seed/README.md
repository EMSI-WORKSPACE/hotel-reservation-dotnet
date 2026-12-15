# Hotel.Seed – demo data

Console tool that fills the database through the Hotel.Core services (same rules as the admin app and the website,
no direct SQL).

| Command (from the repository root) | What it does |
|---|---|
| `dotnet run --project tools/Hotel.Seed` | Catalog: 5 room types, 13 rooms, seasonal tariffs (Fêtes +20 %, Été +30 %), 2–3 photos per type. |
| `dotnet run --project tools/Hotel.Seed -- --demo` | The catalog **plus** a full demo data set (below). |
| `dotnet run --project tools/Hotel.Seed -- --reset-demo` | Removes only what `--demo` created. |

Every command is safe to run again: existing room types are skipped, and `--demo` does nothing when
`demo@example.com` already exists (run `--reset-demo` first to recreate the data).

## Prerequisites

- MariaDB / MySQL running, database created with all the migrations.
- `.env` at the root of the repository with:
  - `DB_HOST`, `DB_PORT`, `DB_NAME`, `DB_USER`, `DB_PASSWORD`
  - `IMAGES_DIR` = absolute path of `Hotel.Client/wwwroot/uploads/rooms` on your machine
    (the photos of `tools/Hotel.Seed/photos` are copied there so the website can show them).

## `--demo` data set

Fixed random seed (`Random(42)`), dates relative to the day you run it:

- **Employees**: 3 receptionists `@palais-aymara.ma` (EMP002, EMP003 active, EMP004 inactive), password `Demo123!`.
  The admin app only accepts administrators, so they appear in the Employees screen but cannot log in.
- **Clients**: 100 fictitious clients `@example.com` (Moroccan, French, Spanish, British, German), 4 deactivated,
  password `Client123!`. Main demo account: **demo@example.com / Client123!** (1 finished stay,
  1 confirmed future stay with a deposit, 1 cancelled stay).
- **Reservations**: about 350 over the last 4 months and the next month, occupancy 40–70 % per month
  (higher at the weekend and for the year-end holidays), about 10 % cancelled, sometimes 2 rooms.
  Rooms are taken from `IChambreService.GetDisponiblesAsync` (no double booking) and prices from
  `ITarifService.GetPrixParNuitAsync` (real tariffs).
- **Today**: 3 arrivals, departures and stays in progress; 4 stays in progress not fully paid (late payment alerts).
- **Payments**: finished stays fully paid, deposits (30–50 %) on confirmed stays, 2 refunds on cancelled stays,
  cash / card / transfer. No card data.
- **Unavailability**: rooms 103, 206 (past) and 302 (future), without conflict with the reservations.
- **Alerts**: some read / unread alerts of the previous days, plus the alerts of today (`IAlerteService.GenerateAsync`).
- **Emails**: 25 history lines (sent, pending, failed). No e-mail is sent.

Past reservations and payments are inserted with the generic `IService<T>.AddAsync`: the business services only
accept future dates and record payments at the current time (and send a receipt).

`--reset-demo` deletes the `@example.com` clients with their reservations, payments, alerts, emails and sessions,
the `@palais-aymara.ma` employees and the 3 demo unavailability periods. It never touches the admin, the room types,
rooms, tariffs or photos.
