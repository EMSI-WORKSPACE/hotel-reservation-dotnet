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
        services.AddDbContextFactory<HotelDbContext>(options => options.UseMySQL(connectionString));

        services.AddScoped(typeof(IService<>), typeof(Service<>));

        services.AddScoped<IReservationService, ReservationService>();

        services.AddScoped<IChambreService, ChambreService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<ITypeChambreService, TypeChambreService>();
        services.AddScoped<IImageChambreService, ImageChambreService>();
        services.AddScoped<IClientService, ClientService>();
        services.AddScoped<ITarifService, TarifService>();
        services.AddScoped<IIndisponibiliteService, IndisponibiliteService>();
        services.AddScoped<IImportService, ImportService>();

        services.AddScoped<IEmployeService, EmployeService>();

        services.AddScoped<IClientService, ClientService>();

        services.AddScoped<ITarifService, TarifService>();
        
        services.AddScoped<IPaiementService, PaiementService>();
        

        
        services.AddScoped<IVoucherEmailSender, VoucherEmailSender>();
        services.AddScoped<IVoucherNotifier, VoucherNotifier>();
        
        return services;
    }
}