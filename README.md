# Hotel Reservation (.NET)

A hotel reservation management application with two parts: an administration back-office and a client website.

## Table of contents

- [Overview](#overview)
- [Technologies](#technologies)
- [Features](#features)
- [Project structure](#project-structure)
- [Prerequisites](#prerequisites)
- [Setup](#setup)
- [Configuration](#configuration)
- [Running the applications](#running-the-applications)
- [Database migrations](#database-migrations)
- [Troubleshooting](#troubleshooting)
- [Contributing](#contributing)

## Overview

| Project | Description | Technology |
|---|---|---|
| `Hotel.Admin` | Back-office for administrators | WPF (desktop) |
| `Hotel.Client` | Front-office for clients | ASP.NET Core MVC (web) |
| `Hotel.Core` | Shared models, database context, services | Class library |

## Technologies

- .NET 10 and C#
- WPF and ASP.NET Core MVC
- Entity Framework Core with PostgreSQL (Npgsql)
- DotNetEnv for configuration
- Git and GitHub

## Features

**Back-office**
- Employee and user management with authentication
- Client management
- Room types, images and tariffs
- Rooms and availability
- Reservation management and tracking
- Payments
- Alerts and dashboard
- Excel and CSV import/export
- QR code and PDF reservation voucher
- Email notifications (asynchronous)
- Search, filtering, sorting and pagination in lists
- Log files

**Front-office**
- Account creation and login
- Room search with filters
- Room booking with email confirmation
- PDF voucher download
- Reservation history

## Project structure

```
HotelApp.sln
├── .env.example        template for configuration
├── Hotel.Core/         models, database context, shared services
│   ├── Config/         .env reader
│   ├── Data/           DbContext and database settings
│   └── Models/         entity classes
├── Hotel.Admin/        WPF back-office
└── Hotel.Client/       ASP.NET Core MVC website
```

## Prerequisites

| Tool | Version | Notes |
|---|---|---|
| .NET SDK | 10.x | Check with `dotnet --version` |
| PostgreSQL | 15 or newer | Must be running |
| Git | any recent | |
| IDE | JetBrains Rider or Visual Studio 2022+ | Optional but recommended |
| Windows | 10 or 11 | Required only for the WPF back-office |
| EF Core CLI | 10.x | Installed below |

## Setup

### 1. Clone the repository

```bash
git clone <repository-url>
cd <repository-folder>
```

### 2. Install the EF Core tool

```bash
dotnet tool install --global dotnet-ef --version 10.*
dotnet ef --version
```

### 3. Create the database

Using `psql`:

```bash
psql -U postgres -c "CREATE DATABASE hoteldb;"
```

Or create a database named `hoteldb` with pgAdmin or DBeaver.

### 4. Create your `.env` file

Copy the template next to the `.sln` file.

Windows (PowerShell):
```powershell
Copy-Item .env.example .env
```

macOS / Linux:
```bash
cp .env.example .env
```

Then edit `.env` and fill in your values (see [Configuration](#configuration)).

### 5. Restore and build

```bash
dotnet restore
dotnet build
```

### 6. Create the database tables

```bash
dotnet ef database update --project Hotel.Core --startup-project Hotel.Admin
```

## Configuration

All settings are read from the `.env` file in the solution folder. The file is ignored by Git, so your real values are never committed.

| Variable | Description | Example |
|---|---|---|
| `DB_HOST` | PostgreSQL server | `localhost` |
| `DB_PORT` | PostgreSQL port | `5432` |
| `DB_NAME` | Database name | `hoteldb` |
| `DB_USER` | Database user | `postgres` |
| `DB_PASSWORD` | Database password | |
| `SMTP_HOST` | Mail server | `smtp.gmail.com` |
| `SMTP_PORT` | Mail server port | `587` |
| `SMTP_USER` | Mail account | |
| `SMTP_PASSWORD` | Mail password or app password | |
| `SMTP_FROM_NAME` | Sender name shown in emails | `Hotel Reservation` |
| `SMTP_FROM_EMAIL` | Sender address | |
| `ADMIN_EMAIL` | First administrator account | `admin@hotel.com` |
| `ADMIN_PASSWORD` | First administrator password | |
| `APP_BASE_URL` | Public address of the website | `https://localhost:5001` |
| `LOG_PATH` | Folder for log files | `logs` |

### Email with Gmail

Gmail does not accept your normal password for apps. Turn on 2-step verification in your Google account, create an **app password**, and use it as `SMTP_PASSWORD`.

## Running the applications

Back-office (Windows only):
```bash
dotnet run --project Hotel.Admin
```

Client website:
```bash
dotnet run --project Hotel.Client
```

The website address is printed in the terminal when it starts. In an IDE, choose the project in the run configuration dropdown and press Run.

## Database migrations

After changing a model class in `Hotel.Core/Models`:

```bash
dotnet ef migrations add <MigrationName> --project Hotel.Core --startup-project Hotel.Admin
dotnet ef database update --project Hotel.Core --startup-project Hotel.Admin
```

To undo the last migration (before applying it):
```bash
dotnet ef migrations remove --project Hotel.Core --startup-project Hotel.Admin
```

## Troubleshooting

| Problem | Likely cause and fix |
|---|---|
| `Missing variable 'DB_HOST' in .env` | `.env` is missing, misnamed (for example `.env.txt`), or not in the solution folder or a parent folder |
| `password authentication failed` | Wrong `DB_PASSWORD` |
| `connection refused` | PostgreSQL is not running. Start the service |
| `database "hoteldb" does not exist` | Create the database (step 3) |
| `Unable to create a DbContext` | Add `--startup-project Hotel.Admin` to the `dotnet ef` command |
| EF tools version warning | Install the 10.x version of `dotnet-ef` (step 2) |
| `Cannot write DateTime with Kind=Local` | Use `DateTime.UtcNow` instead of `DateTime.Now` |
| Emails are not sent | Check the SMTP values and use an app password for Gmail |
| WPF project does not build | The WPF project requires Windows |

## Contributing

- Create one branch per feature, for example `feature/login`.
- Keep commits small, with clear messages.
- Open a pull request to merge into `main`.
- Do not change the database structure without telling the team.
- Never commit your `.env` file or any real password.