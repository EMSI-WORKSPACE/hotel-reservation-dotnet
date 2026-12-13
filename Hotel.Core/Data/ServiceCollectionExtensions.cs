using Hotel.Core.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Hotel.Core.Data;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddHotelData(
        this IServiceCollection services,
        string connectionString)
    {
        // Logging
        services.AddLogging();

        // Temporary local OTP storage for password reset
        services.AddMemoryCache();

        // Database
        services.AddDbContextFactory<HotelDbContext>(
            options => options.UseMySQL(connectionString));

        // Generic services
        services.AddScoped(typeof(IService<>), typeof(Service<>));

        // Business services
        services.AddScoped<IReservationService, ReservationService>();
        services.AddScoped<IChambreService, ChambreService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<ITypeChambreService, TypeChambreService>();
        services.AddScoped<IImageChambreService, ImageChambreService>();
        services.AddScoped<IClientService, ClientService>();
        services.AddScoped<ITarifService, TarifService>();
        services.AddScoped<IIndisponibiliteService, IndisponibiliteService>();
        services.AddScoped<IImportService, ImportService>();
        services.AddScoped<IAlerteService, AlerteService>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<IClientAccountService, ClientAccountService>();
        services.AddScoped<IBookingService, BookingService>();


        services.AddScoped<IEmployeService, EmployeService>();
        services.AddScoped<IPaiementService, PaiementService>();

        // Email configuration
        services.AddSingleton(_ => EmailSettings.FromEnv());

        // General email service
        services.AddScoped<EmailService>();

        services.AddScoped<IEmailService>(
            sp => sp.GetRequiredService<EmailService>());

        services.AddScoped<IHotelEmailService>(
            sp => sp.GetRequiredService<EmailService>());

        // Voucher services
        services.AddScoped<IVoucherService, VoucherService>();
        services.AddScoped<IVoucherEmailSender, VoucherEmailSender>();
        services.AddScoped<IVoucherNotifier, VoucherNotifier>();

        return services;
    }
}