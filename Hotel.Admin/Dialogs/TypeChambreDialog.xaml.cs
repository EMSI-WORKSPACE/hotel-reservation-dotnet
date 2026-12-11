using System.Globalization;
using System.Windows;
using Hotel.Admin.Helpers;
using Hotel.Core.Models;
using Hotel.Core.Services;

namespace Hotel.Admin.Dialogs;

public partial class TypeChambreDialog : Window
{
    private readonly ITypeChambreService _service;
    private int _id; // 0 = new

    public TypeChambreDialog(ITypeChambreService service)
    {
        InitializeComponent();
        _service = service;
    }

    // Call before ShowDialog. null = create a new room type.
    public void Init(TypeChambre? type)
    {
        _id = type?.Id ?? 0;
        TitleText.Text = type is null ? "New room type" : "Edit room type";
        NameBox.Text = type?.Nom ?? "";
        DescriptionBox.Text = type?.Description ?? "";
        CapacityBox.Text = type?.Capacite.ToString() ?? "";
        PriceBox.Text = type?.PrixBase.ToString("0.##", CultureInfo.InvariantCulture) ?? "";
        NameBox.Focus();
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        ErrorText.Text = "";
        if (!InputParser.TryInt(CapacityBox.Text, out var capacity))
        {
            ErrorText.Text = "Capacity must be a whole number.";
            return;
        }
        if (!InputParser.TryDecimal(PriceBox.Text, out var price))
        {
            ErrorText.Text = "Base price must be a number (e.g. 450 or 450.50).";
            return;
        }

        var type = new TypeChambre
        {
            Id = _id,
            Nom = NameBox.Text,
            Description = DescriptionBox.Text,
            Capacite = capacity,
            PrixBase = price
        };

        SaveButton.IsEnabled = false;
        try
        {
            if (_id == 0) await _service.CreateAsync(type);
            else await _service.SaveAsync(type);
            DialogResult = true;
        }
        catch (Exception ex) // validation (ArgumentException) and database errors
        {
            ErrorText.Text = ex.Message;
        }
        finally
        {
            SaveButton.IsEnabled = true;
        }
    }
}
