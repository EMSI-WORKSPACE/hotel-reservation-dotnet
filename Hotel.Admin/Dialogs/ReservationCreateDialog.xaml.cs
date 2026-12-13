using System.Windows;
using System.Windows.Controls;
using Hotel.Core.Models;
using Hotel.Core.Services;

namespace Hotel.Admin.Dialogs;
using Client = Hotel.Core.Models.Client;
public partial class ReservationCreateDialog : Window
{
    private readonly IReservationService _reservationService;

    private List<Client> _allClients = [];

    private bool _clientsLoaded;
    private bool _loadingRooms;

    public ReservationCreateDialog(IReservationService reservationService)
    {
        InitializeComponent();

        _reservationService = reservationService
                              ?? throw new ArgumentNullException(nameof(reservationService));

        ArrivalPicker.SelectedDate = DateTime.Today;
        DeparturePicker.SelectedDate = DateTime.Today.AddDays(1);
        
        
        var workArea = SystemParameters.WorkArea;

        Width = Math.Min(1100, workArea.Width * 0.82);
        Height = workArea.Height * 0.90;

        MinWidth = Math.Min(760, workArea.Width * 0.90);
        MinHeight = Math.Min(600, workArea.Height * 0.85);
        

        Loaded += ReservationCreateDialog_Loaded;
    }

    
    
    
    private void RoomsList_SelectionChanged(
        object sender,
        SelectionChangedEventArgs e)
    {
        UpdateSelectedRoomsBadge();
    }

    private void UpdateSelectedRoomsBadge()
    {
        var count = RoomsList.SelectedItems.Count;

        SelectedRoomsBadge.Text = count == 1
            ? "1 chambre"
            : $"{count} chambres";
    }
    
    
    public Reservation? CreatedReservation { get; private set; }

    private async void ReservationCreateDialog_Loaded(
        object sender,
        RoutedEventArgs e)
    {
        Loaded -= ReservationCreateDialog_Loaded;

        try
        {
            CreateButton.IsEnabled = false;

            await LoadClientsAsync();
            await LoadRoomsAsync();
        }
        catch (Exception ex)
        {
            ErrorText.Text = ex.Message;
        }
        finally
        {
            CreateButton.IsEnabled = true;
        }
    }

    // -------------------------------------------------------
    // CLIENTS
    // -------------------------------------------------------

    private async Task LoadClientsAsync()
    {
        _allClients = await _reservationService.GetClientsAsync();

        _clientsLoaded = true;

        FilterClients();

        if (_allClients.Count == 0)
            ErrorText.Text =
                "Aucun client actif n'est disponible. Ajoutez ou activez un client d'abord.";
    }

    private void ClientSearchBox_TextChanged(
        object sender,
        TextChangedEventArgs e)
    {
        if (_clientsLoaded)
            FilterClients();
    }

    private void FilterClients()
    {
        var search = ClientSearchBox.Text.Trim();

        int? previousSelectedId =
            ClientCombo.SelectedValue is int id ? id : null;

        IEnumerable<Client> results = _allClients;

        if (!string.IsNullOrWhiteSpace(search))
            results = results.Where(c =>
                Contains(c.Nom, search) ||
                Contains(c.Prenom, search) ||
                Contains(c.Cin, search) ||
                Contains(c.Email, search) ||
                Contains(c.Telephone, search) ||
                Contains(c.Adresse, search) ||
                Contains(c.Nationalite, search));

        var filtered = results
            .OrderBy(c => c.Nom)
            .ThenBy(c => c.Prenom)
            .ToList();

        ClientCombo.ItemsSource = filtered;

        if (previousSelectedId.HasValue &&
            filtered.Any(c => c.Id == previousSelectedId.Value))
            ClientCombo.SelectedValue = previousSelectedId.Value;
        else
            ClientCombo.SelectedItem = null;

        UpdateSelectedClient();
    }

    private static bool Contains(string? source, string search)
    {
        return !string.IsNullOrWhiteSpace(source) &&
               source.Contains(
                   search,
                   StringComparison.OrdinalIgnoreCase);
    }

    private void ClientCombo_SelectionChanged(
        object sender,
        SelectionChangedEventArgs e)
    {
        UpdateSelectedClient();
    }

    private void UpdateSelectedClient()
    {
        if (ClientCombo.SelectedItem is not Client client)
        {
            SelectedClientName.Text = "Aucun client sélectionné";
            SelectedClientDetails.Text = "";
            return;
        }

        SelectedClientName.Text =
            $"{client.Prenom} {client.Nom}".Trim();

        SelectedClientDetails.Text =
            $"CIN : {client.Cin} | Email : {client.Email}\n" +
            $"Téléphone : {client.Telephone}\n" +
            $"Adresse : {client.Adresse}\n" +
            $"Nationalité : {client.Nationalite}";
    }

    // -------------------------------------------------------
    // DATES AND AVAILABLE ROOMS
    // -------------------------------------------------------

    private async void DatePicker_SelectedDateChanged(
        object sender,
        SelectionChangedEventArgs e)
    {
        if (!IsLoaded || _loadingRooms)
            return;

        await LoadRoomsAsync();
    }

    private async Task LoadRoomsAsync()
    {
        if (_loadingRooms)
            return;

        if (ArrivalPicker.SelectedDate is not DateTime arrival ||
            DeparturePicker.SelectedDate is not DateTime departure)
        {
            RoomsList.ItemsSource = null;
            RoomsInfoText.Text = "Sélectionnez les dates du séjour.";
            return;
        }

        if (departure.Date <= arrival.Date)
        {
            RoomsList.ItemsSource = null;
            RoomsInfoText.Text =
                "La date de départ doit être après la date d'arrivée.";
            return;
        }

        _loadingRooms = true;
        ErrorText.Text = "";
        RoomsInfoText.Text = "Recherche des chambres disponibles...";

        try
        {
            var selectedRoomIds = RoomsList.SelectedItems
                .Cast<Chambre>()
                .Select(c => c.Id)
                .ToHashSet();

            var rooms = await _reservationService.GetAvailableRoomsAsync(
                arrival,
                departure);

            RoomsList.ItemsSource = rooms;

            foreach (var room in rooms)
                if (selectedRoomIds.Contains(room.Id))
                    RoomsList.SelectedItems.Add(room);

            RoomsInfoText.Text = rooms.Count == 0
                ? "Aucune chambre disponible pour ces dates."
                : $"{rooms.Count} chambre(s) disponible(s).";
        }
        catch (Exception ex)
        {
            RoomsList.ItemsSource = null;
            RoomsInfoText.Text = "";
            ErrorText.Text = ex.Message;
        }
        finally
        {
            _loadingRooms = false;
        }
        
        UpdateSelectedRoomsBadge();
    }

    private async void RefreshRooms_Click(
        object sender,
        RoutedEventArgs e)
    {
        await LoadRoomsAsync();
    }

    // -------------------------------------------------------
    // CREATE RESERVATION
    // -------------------------------------------------------

    private async void Create_Click(
        object sender,
        RoutedEventArgs e)
    {
        ErrorText.Text = "";

        try
        {
            if (ClientCombo.SelectedValue is not int clientId)
                throw new InvalidOperationException(
                    "Veuillez sélectionner un client.");

            if (ArrivalPicker.SelectedDate is not DateTime arrival ||
                DeparturePicker.SelectedDate is not DateTime departure)
                throw new InvalidOperationException(
                    "Veuillez renseigner les dates du séjour.");

            if (departure.Date <= arrival.Date)
                throw new InvalidOperationException(
                    "La date de départ doit être après la date d'arrivée.");

            if (!int.TryParse(GuestsBox.Text, out var guests) ||
                guests < 1)
                throw new InvalidOperationException(
                    "Le nombre de personnes doit être supérieur à zéro.");

            var roomIds = RoomsList.SelectedItems
                .Cast<Chambre>()
                .Select(c => c.Id)
                .Distinct()
                .ToList();

            if (roomIds.Count == 0)
                throw new InvalidOperationException(
                    "Veuillez sélectionner au moins une chambre.");

            CreateButton.IsEnabled = false;

            CreatedReservation = await _reservationService.CreateAsync(
                clientId,
                roomIds,
                arrival,
                departure,
                guests);

            DialogResult = true;
        }
        catch (Exception ex)
        {
            ErrorText.Text = ex.Message;
        }
        finally
        {
            CreateButton.IsEnabled = true;
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}