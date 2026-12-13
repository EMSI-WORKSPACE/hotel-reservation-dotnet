# Hotel.Seed – demo data

Creates the hotel demo data in the database through the Hotel.Core services:
5 room types (Simple, Double, Twin, Familiale, Suite), 13 active rooms, 2 seasonal tariffs per type
(Fêtes de fin d'année +20 %, Été +30 %) and 2–3 photos per type. No client and no reservation.

Safe to run again: a room type that already exists (same name) is skipped, so nothing is duplicated.

## Prerequisites

- MariaDB / MySQL running, database created with the migrations.
- `.env` at the root of the repository with:
  - `DB_HOST`, `DB_PORT`, `DB_NAME`, `DB_USER`, `DB_PASSWORD`
  - `IMAGES_DIR` = absolute path of `Hotel.Client/wwwroot/uploads/rooms` on your machine
    (the photos are copied there so the website can show them).

## Run

From the root of the repository:

```
dotnet run --project tools/Hotel.Seed
```

The photos come from `tools/Hotel.Seed/photos`.
