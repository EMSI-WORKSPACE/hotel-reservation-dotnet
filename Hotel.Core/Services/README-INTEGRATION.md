# Hotel email integration

This package is a focused integration patch for the uploaded `Hotel.Core` service files. It is not a complete solution archive because the full `.sln`, project files, models, existing `IEmailService`, and database context were not included in the upload.

## Included files

- `EmailService.cs`: MailKit SMTP sender, email database history, retry support, reservation confirmation/cancellation emails, and validated-payment receipts.
- `EmailSettings.cs`: Gmail SMTP environment configuration with safe defaults for host/port.
- `IHotelEmailService.cs`: small application-level contract used by business services.
- `ReservationService.cs`: sends confirmation after `ConfirmAsync` saves successfully and cancellation after `CancelAsync` saves successfully.
- `PaiementService.cs`: sends a receipt only after a `Valide` payment has been committed.
- `appsettings.env.example`: Gmail SMTP environment variable template.

## 1. Copy files

Replace the corresponding files in `Hotel.Core/Services` with the included files. Add `IHotelEmailService.cs` to the same folder/namespace.

## 2. Register dependencies

In `ServiceCollectionExtensions.AddHotelData(...)`, keep your existing database and service registrations. Add these registrations once:

```csharp
services.AddLogging();
services.AddSingleton(_ => EmailSettings.FromEnv());
services.AddScoped<EmailService>();
services.AddScoped<IEmailService>(sp => sp.GetRequiredService<EmailService>());
services.AddScoped<IHotelEmailService>(sp => sp.GetRequiredService<EmailService>());
```

If `EmailSettings` is already registered, do not register it a second time. If `IEmailService` is already registered, replace that registration with the mapping above so both interfaces resolve the same scoped `EmailService` instance.

Your existing voucher sender can continue to use `EmailSettings` independently. Keep its registration:

```csharp
services.AddScoped<IVoucherEmailSender, VoucherEmailSender>();
```

## 3. Configure Gmail

Set these environment variables for the process that launches `Hotel.Admin`:

```env
SMTP_HOST=smtp.gmail.com
SMTP_PORT=587
SMTP_USER=your-address@gmail.com
SMTP_PASSWORD=your-google-app-password
SMTP_FROM=your-address@gmail.com
SMTP_FROM_NAME=Hotel Reservation
```

Use a Google **App Password**, not your normal Google account password. Google requires 2-Step Verification. Never commit real credentials to Git. The sample file contains placeholders only.

## 4. Notification behavior

- Reservation confirmed: confirmation email.
- Reservation cancelled: cancellation email.
- Payment saved with `StatutPaiement.Valide`: payment receipt.
- Payment saved with `StatutPaiement.EnAttente`: no receipt email.
- SMTP errors are logged and saved as `StatutEmail.Echec`; they do not roll back the reservation/payment operation.

## 5. Build and test

From the solution directory:

```powershell
dotnet clean
dotnet restore
dotnet build
dotnet run --project Hotel.Admin
```

Then test one confirmation, one cancellation, and one validated payment using a real test recipient. Check the `Emails` table for `Envoye` or `Echec` status.

## Important compatibility notes

- The uploaded `ClientService` has no client creation/registration method, so this package does not invent a welcome-email trigger. Add that trigger when/where your application creates clients.
- The existing `IEmailService` interface was not among the uploaded files. `EmailService` preserves the commonly used existing signatures (`SendAsync`, `SendReservationConfirmationAsync`, `RetryFailedAsync`) and also implements the new `IHotelEmailService` contract. If your `IEmailService` has a different signature, align it with the existing project contract rather than creating a duplicate interface.
- The project/solution and package references were not uploaded, so this patch could not be compiled against the complete application here. Ensure MailKit, MimeKit, EF Core, and Microsoft.Extensions.Logging dependencies are already referenced as they were required by your original `EmailService`.


## Voucher PDF email integration (additional files)

The `Voucher/` folder contains the voucher implementation supplied for this project:

- `VoucherService.cs`: generates the PDF using QuestPDF and QRCoder.
- `VoucherFile.cs`: carries the PDF bytes, filename, reservation reference and recipient details.
- `VoucherEmailSender.cs`: sends the PDF as a Gmail SMTP attachment and records successful sends in `EmailNotification`.
- `VoucherNotifier.cs`: coordinates PDF generation and email delivery.

One correction was applied to `VoucherService`: it now passes `reservation.Id` into `VoucherFile`. Without this, the voucher email history row would have a null `ReservationId`.

The SMTP calls in `VoucherEmailSender` also receive the caller's `CancellationToken`.

### Required dependency registrations

Add these registrations once in your existing `AddHotelData()` method. Keep your existing `AddDbContextFactory<HotelDbContext>(...)` registration and avoid duplicate service registrations.

```csharp
services.AddLogging();

services.AddSingleton(_ => EmailSettings.FromEnv());

// Shared SMTP service for ordinary emails and business notifications.
services.AddScoped<EmailService>();
services.AddScoped<IEmailService>(sp => sp.GetRequiredService<EmailService>());
services.AddScoped<IHotelEmailService>(sp => sp.GetRequiredService<EmailService>());

// Voucher PDF generation and delivery.
services.AddScoped<IVoucherService, VoucherService>();
services.AddScoped<IVoucherEmailSender, VoucherEmailSender>();
services.AddScoped<IVoucherNotifier, VoucherNotifier>();
```

`IVoucherService`, `IVoucherEmailSender`, and `IVoucherNotifier` must already exist in your project (or be added with the same method signatures used by the supplied classes). The voucher classes use `Hotel.Core.Services` and the existing `HotelDbContext`, `EmailSettings`, `EmailNotification`, and `StatutEmail` types.

### Calling the voucher notification

Inject `IVoucherNotifier` into the WPF view/dialog service that handles voucher sending, then call:

```csharp
var voucher = await voucherNotifier.SendVoucherAsync(reservationId);
```

The notifier generates the PDF, checks that the client has an email address, sends the PDF attachment, and returns the generated `VoucherFile`.

### Gmail configuration

Set these environment variables (or load them from your existing `.env` mechanism):

```env
SMTP_HOST=smtp.gmail.com
SMTP_PORT=587
SMTP_USER=your-address@gmail.com
SMTP_PASSWORD=your-google-app-password
SMTP_FROM=your-address@gmail.com
SMTP_FROM_NAME=Hotel Reservation
```

Use a Google App Password, not your regular Gmail password. Do not commit real credentials or `.env` files.

### Important integration checks

1. Ensure `Hotel.Core` references the packages already used by the supplied code: MailKit, MimeKit (normally provided transitively by MailKit), QuestPDF, QRCoder, EF Core provider, and `Microsoft.Extensions.Logging`.
2. Ensure the `EmailNotification` entity and `StatutEmail` enum are included in your EF model and database migration.
3. The voucher sender logs a successful PDF email only after SMTP accepts the message. It deliberately does not put a failed voucher email into the generic retry queue because the generic email retry service does not retain the PDF attachment.
4. Build the full solution after copying the files. This archive is an integration patch, not a complete replacement of your entire solution; project-specific interfaces, entity property names, package versions, and method signatures must match your solution.
