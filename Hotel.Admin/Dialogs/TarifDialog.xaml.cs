using System.Globalization;
using System.Windows;
using Hotel.Admin.Helpers;
using Hotel.Core.Models;
using Hotel.Core.Services;

namespace Hotel.Admin.Dialogs;

public partial class TarifDialog : Window
{
    private readonly ITarifService _tarifs;
    private readonly ITypeChambreService _types;
    private Tarif? _tarif;      // null = new
    private int? _defaultTypeId; // preselected type for a new tariff

    public TarifDialog(ITarifService tarifs, ITypeChambreService types)
    {
        InitializeComponent();
        _tarifs = tarifs;
        _types = types;
    }

    // Call before ShowDialog. tarif null = new tariff (defaultTypeId preselects the room type).
    public void Init(Tarif? tarif, int? defaultTypeId = null)
    {
        _tarif = tarif;
        _defaultTypeId = defaultTypeId;
        TitleText.Text = tarif is null ? "New tariff" : "Edit tariff";
        LabelBox.Text = tarif?.Libelle ?? "";
        StartPicker.SelectedDate = tarif?.DateDebut;
        EndPicker.SelectedDate = tarif?.DateFin;
        PriceBox.Text = tarif?.PrixParNuit.ToString("0.##", CultureInfo.InvariantCulture) ?? "";
    }

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            var types = (await _types.GetAllAsync()).OrderBy(t => t.Nom).ToList();
            TypeBox.ItemsSource = types;
            if (types.Count == 0)
            {
                ErrorText.Text = "No room type exists yet. Create a room type first.";
                return;
            }
            TypeBox.SelectedValue = _tarif?.TypeChambreId ?? _defaultTypeId;
            SaveButton.IsEnabled = true;
        }
        catch (Exception ex)
        {
            ErrorText.Text = "Could not load room types: " + ex.Message;
        }
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        ErrorText.Text = "";
        if (StartPicker.SelectedDate is not { } start || EndPicker.SelectedDate is not { } end)
        {
            ErrorText.Text = "Choose a start date and an end date.";
            return;
        }
        if (!InputParser.TryDecimal(PriceBox.Text, out var price))
        {
            ErrorText.Text = "Price must be a number (e.g. 650 or 650.50).";
            return;
        }

        var tarif = new Tarif
        {
            Id = _tarif?.Id ?? 0,
            Libelle = LabelBox.Text,
            DateDebut = start,
            DateFin = end,
            PrixParNuit = price,
            TypeChambreId = TypeBox.SelectedValue is int typeId ? typeId : 0
        };

        SaveButton.IsEnabled = false;
        try
        {
            if (tarif.Id == 0) await _tarifs.CreateAsync(tarif);
            else await _tarifs.SaveAsync(tarif);
            DialogResult = true;
        }
        catch (Exception ex) // validation (dates, price, overlap) and database errors
        {
            ErrorText.Text = ex.Message;
        }
        finally
        {
            SaveButton.IsEnabled = true;
        }
    }
}
