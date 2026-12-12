using System.Windows;
using Hotel.Core.Models;
using Hotel.Core.Services;

namespace Hotel.Admin.Dialogs;

public partial class IndisponibiliteDialog : Window
{
    private sealed record RoomOption(int Id, string Name);

    private readonly IIndisponibiliteService _service;
    private readonly IChambreService _rooms;
    private Indisponibilite? _item;  // null = new
    private int? _defaultRoomId;     // preselected room for a new period

    public IndisponibiliteDialog(IIndisponibiliteService service, IChambreService rooms)
    {
        InitializeComponent();
        _service = service;
        _rooms = rooms;
    }

    // Call before ShowDialog. item null = new period (defaultRoomId preselects the room).
    public void Init(Indisponibilite? item, int? defaultRoomId = null)
    {
        _item = item;
        _defaultRoomId = defaultRoomId;
        TitleText.Text = item is null ? "New unavailability" : "Edit unavailability";
        StartPicker.SelectedDate = item?.DateDebut ?? DateTime.Today;
        EndPicker.SelectedDate = item?.DateFin;
        ReasonBox.Text = item?.Motif ?? "";
    }

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            var rooms = (await _rooms.GetAllAsync())
                .OrderBy(r => r.Numero)
                .Select(r => new RoomOption(r.Id, "Room " + r.Numero + (r.EstActive ? "" : " (inactive)")))
                .ToList();
            RoomBox.ItemsSource = rooms;
            if (rooms.Count == 0)
            {
                ErrorText.Text = "No room exists yet. Create a room first.";
                return;
            }
            RoomBox.SelectedValue = _item?.ChambreId ?? _defaultRoomId;
            SaveButton.IsEnabled = true;
        }
        catch (Exception ex)
        {
            ErrorText.Text = "Could not load rooms: " + ex.Message;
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

        var item = new Indisponibilite
        {
            Id = _item?.Id ?? 0,
            ChambreId = RoomBox.SelectedValue is int roomId ? roomId : 0,
            DateDebut = start,
            DateFin = end,
            Motif = ReasonBox.Text
        };

        SaveButton.IsEnabled = false;
        try
        {
            if (item.Id == 0) await _service.CreateAsync(item);
            else await _service.SaveAsync(item);
            DialogResult = true;
        }
        catch (Exception ex) // validation (dates, reservation conflict) and database errors
        {
            ErrorText.Text = ex.Message;
        }
        finally
        {
            SaveButton.IsEnabled = true;
        }
    }
}
