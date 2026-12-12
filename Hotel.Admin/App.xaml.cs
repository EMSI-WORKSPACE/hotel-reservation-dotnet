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
        sc.AddTransient<LoginWindow>();
        sc.AddTransient<MainWindow>();

        // Room types / rooms / images (Smail)
        sc.AddTransient<TypeChambresView>();
        sc.AddTransient<TypeChambreDialog>();
        sc.AddTransient<ChambresView>();
        sc.AddTransient<ChambreDialog>();
        sc.AddTransient<ImagesChambreDialog>();

        // Clients / tariffs / unavailability (Smail)
        sc.AddTransient<ClientsView>();
        sc.AddTransient<TarifsView>();
        sc.AddTransient<TarifDialog>();
        sc.AddTransient<IndisponibilitesView>();
        sc.AddTransient<IndisponibiliteDialog>();
        sc.AddTransient<ReservationQrDialog>();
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