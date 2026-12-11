using System.Windows;
using Hotel.Admin.Helpers;
using Hotel.Core.Models;
using Hotel.Core.Services;

namespace Hotel.Admin.Dialogs;

public partial class ChambreDialog : Window
{
    private readonly IChambreService _rooms;
    private readonly ITypeChambreService _types;
    private Chambre? _room; // null = new

    public ChambreDialog(IChambreService rooms, ITypeChambreService types)
    {
        InitializeComponent();
        _rooms = rooms;
        _types = types;
    }

    // Call before ShowDialog. null = create a new room.
    public void Init(Chambre? room)
    {
        _room = room;
        TitleText.Text = room is null ? "New room" : $"Edit room {room.Numero}";
        NumberBox.Text = room?.Numero ?? "";
        FloorBox.Text = room?.Etage.ToString() ?? "";
        ActiveBox.IsChecked = room?.EstActive ?? true;
        NumberBox.Focus();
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
            if (_room is not null) TypeBox.SelectedValue = _room.TypeChambreId;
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
        if (!InputParser.TryInt(FloorBox.Text, out var floor))
        {
            ErrorText.Text = "Floor must be a whole number.";
            return;
        }

        var room = new Chambre
        {
            Id = _room?.Id ?? 0,
            Numero = NumberBox.Text,
            Etage = floor,
            EstActive = ActiveBox.IsChecked == true,
            TypeChambreId = TypeBox.SelectedValue is int typeId ? typeId : 0
        };

        SaveButton.IsEnabled = false;
        try
        {
            if (room.Id == 0) await _rooms.CreateAsync(room);
            else await _rooms.SaveAsync(room);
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
