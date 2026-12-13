using System.Windows;
using Hotel.Admin.Dialogs;
using Hotel.Admin.Views;
using Hotel.Admin.Windows;
using Hotel.Core.Data;
using Hotel.Core.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Hotel.Admin;

public partial class App : Application
{
    public static IServiceProvider Services { get; private set; } = null!;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var sc = new ServiceCollection();
        sc.AddHotelData(DbConfig.ConnectionString());


        // Room types / rooms / images (Smail)

        sc.AddTransient<ChambresView>();
        sc.AddTransient<ChambreDialog>();
        sc.AddTransient<ImagesChambreDialog>();
        sc.AddTransient<IndisponibilitesView>();
        sc.AddTransient<IndisponibiliteDialog>();

        sc.AddTransient<ClientDialog>();
        sc.AddTransient<ClientsView>();


        sc.AddTransient<EmployesView>();
        sc.AddTransient<EmployeDialog>();

        sc.AddTransient<LoginWindow>();
        sc.AddTransient<ResetPasswordWindow>();
        
        sc.AddTransient<MainWindow>();
        
        sc.AddTransient<PaiementsView>();
        sc.AddScoped<IPaiementService, PaiementService>();
        sc.AddTransient<PaymentDialog>();
        /*
        sc.AddTransient<TarifDialog>();
        */

        sc.AddTransient<IVoucherService, VoucherService>();
        sc.AddTransient<VoucherDialog>();

        
        sc.AddTransient<ReservationCreateDialog>();
        sc.AddTransient<ReservationsView>();
        sc.AddTransient<ReservationQrDialog>();

        
        sc.AddTransient<TarifsView>();
        sc.AddTransient<TarifDialog>();
        
        
        sc.AddTransient<TypeChambresView>();
        sc.AddTransient<TypeChambreDialog>();
        
        sc.AddTransient<DashboardView>();
        sc.AddTransient<AlertesView>();
        sc.AddTransient<StatisticsView>();


        Services = sc.BuildServiceProvider();

        try
        {
            await Services.GetRequiredService<IAuthService>().EnsureDefaultAdminAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show("Database error: " + ex.Message);
            Shutdown();
            return;
        }

        Services.GetRequiredService<LoginWindow>().Show();
    }
}