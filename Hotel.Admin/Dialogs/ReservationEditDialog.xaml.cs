
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Hotel.Core.Enums;
using Hotel.Core.Models;
using Hotel.Core.Services;

namespace Hotel.Admin.Views;

public partial class ReservationEditDialog : Window
{
    private readonly IReservationService _reservationService;
    private readonly int _reservationId;

    private bool _isLoading;
    private bool _isSaving;
    private bool _isRefreshingRooms;

    private List<RoomOption> _availableRooms = new();

    public ReservationEditDialog(
        IReservationService reservationService,
        int reservationId)
    {
        InitializeComponent();

        _reservationService = reservationService;
        _reservationId = reservationId;

        Loaded += ReservationEditDialog_Loaded;
    }

    private async void ReservationEditDialog_Loaded(
        object sender,
        RoutedEventArgs e)
    {
        await LoadReservationAsync();
    }

    // -------------------------------------------------------
    // LOAD RESERVATION
    // -------------------------------------------------------

    private async Task LoadReservationAsync()
    {
        try
        {
            _isLoading = true;
            SetBusy(true);

            ErrorText.Text = string.Empty;

            var reservation =
                await _reservationService.GetWithDetailsAsync(
                    _reservationId);

            if (reservation == null)
            {
                ShowError("Réservation introuvable.");
                SaveButton.IsEnabled = false;
                return;
            }

            if (reservation.Statut == StatutReservation.Annulee ||
                reservation.Statut == StatutReservation.Terminee)
            {
                ShowError(
                    "Cette réservation ne peut plus être modifiée.");

                SaveButton.IsEnabled = false;
                return;
            }

            // Load clients
            var clients =
                await _reservationService.GetClientsAsync();

            // Keep current client even if inactive
            if (reservation.Client != null &&
                clients.All(c => c.Id != reservation.ClientId))
            {
                clients.Add(reservation.Client);
            }

            ClientComboBox.ItemsSource = clients;
            ClientComboBox.SelectedValue = reservation.ClientId;

            // Load dates and guests
            ArrivalDatePicker.SelectedDate =
                reservation.DateArrivee;

            DepartureDatePicker.SelectedDate =
                reservation.DateDepart;

            GuestsTextBox.Text =
                reservation.NombrePersonnes.ToString();

            // Load available rooms and select existing ones
            await LoadAvailableRoomsAsync(
                reservation.DateArrivee,
                reservation.DateDepart,
                reservation.Lignes.Select(l => l.ChambreId).ToList());

            UpdateRoomCount();
        }
        catch (Exception ex)
        {
            ShowError($"Erreur de chargement : {ex.Message}");
        }
        finally
        {
            _isLoading = false;
            SetBusy(false);
        }
    }

    // -------------------------------------------------------
    // LOAD AVAILABLE ROOMS
    // -------------------------------------------------------

    private async Task LoadAvailableRoomsAsync(
        DateTime arrival,
        DateTime departure,
        List<int>? selectedRoomIds = null)
    {
        if (_isRefreshingRooms)
            return;

        try
        {
            _isRefreshingRooms = true;

            var selectedIds = selectedRoomIds ??
                RoomsList.SelectedItems
                    .Cast<RoomOption>()
                    .Select(r => r.Id)
                    .ToList();

            var rooms =
                await _reservationService.GetAvailableRoomsAsync(
                    arrival,
                    departure,
                    excludeReservationId: _reservationId);

            _availableRooms = rooms.Select(room => new RoomOption
            {
                Id = room.Id,
                Numero = room.Numero,
                TypeChambre = room.TypeChambre,
                Capacity = room.TypeChambre.Capacite,
                Price = room.TypeChambre.PrixBase
            }).ToList();

            RoomsList.ItemsSource = _availableRooms;

            // Restore selected rooms
            foreach (var room in _availableRooms)
            {
                if (selectedIds.Contains(room.Id))
                {
                    RoomsList.SelectedItems.Add(room);
                }
            }

            UpdateRoomCount();
        }
        finally
        {
            _isRefreshingRooms = false;
        }
    }

    // -------------------------------------------------------
    // DATE CHANGED
    // -------------------------------------------------------

    private async void Dates_Changed(
        object sender,
        SelectionChangedEventArgs e)
    {
        if (_isLoading || _isSaving)
            return;

        if (!ArrivalDatePicker.SelectedDate.HasValue ||
            !DepartureDatePicker.SelectedDate.HasValue)
            return;

        var arrival = ArrivalDatePicker.SelectedDate.Value;
        var departure = DepartureDatePicker.SelectedDate.Value;

        if (departure <= arrival)
        {
            ShowError(
                "La date de départ doit être après la date d'arrivée.");

            return;
        }

        ErrorText.Text = string.Empty;

        var selectedIds = RoomsList.SelectedItems
            .Cast<RoomOption>()
            .Select(r => r.Id)
            .ToList();

        try
        {
            await LoadAvailableRoomsAsync(
                arrival,
                departure,
                selectedIds);
        }
        catch (Exception ex)
        {
            ShowError(
                $"Erreur lors du chargement des chambres : {ex.Message}");
        }
    }

    // -------------------------------------------------------
    // ROOM SELECTION
    // -------------------------------------------------------

    private void RoomsList_SelectionChanged(
        object sender,
        SelectionChangedEventArgs e)
    {
        UpdateRoomCount();
    }

    private void UpdateRoomCount()
    {
        int count = RoomsList.SelectedItems.Count;

        RoomsInfoText.Text =
            $"{count} chambre(s) sélectionnée(s)";
    }

    // -------------------------------------------------------
    // SAVE
    // -------------------------------------------------------

    private async void Save_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (_isSaving)
            return;

        try
        {
            ErrorText.Text = string.Empty;

            // Client validation
            if (ClientComboBox.SelectedValue == null)
            {
                ShowError("Veuillez sélectionner un client.");
                return;
            }

            // Dates validation
            if (!ArrivalDatePicker.SelectedDate.HasValue ||
                !DepartureDatePicker.SelectedDate.HasValue)
            {
                ShowError("Veuillez sélectionner les dates du séjour.");
                return;
            }

            var arrival = ArrivalDatePicker.SelectedDate.Value;
            var departure = DepartureDatePicker.SelectedDate.Value;

            if (departure <= arrival)
            {
                ShowError(
                    "La date de départ doit être après la date d'arrivée.");

                return;
            }

            // Guests validation
            if (!int.TryParse(GuestsTextBox.Text, out int guests) ||
                guests <= 0)
            {
                ShowError(
                    "Le nombre de personnes doit être supérieur à zéro.");

                return;
            }

            // Rooms validation
            var selectedRoomIds = RoomsList.SelectedItems
                .Cast<RoomOption>()
                .Select(r => r.Id)
                .Distinct()
                .ToList();

            if (selectedRoomIds.Count == 0)
            {
                ShowError(
                    "Veuillez sélectionner au moins une chambre.");

                return;
            }

            int clientId =
                Convert.ToInt32(ClientComboBox.SelectedValue);

            _isSaving = true;
            SetBusy(true);

            await _reservationService.UpdateAsync(
                _reservationId,
                clientId,
                selectedRoomIds,
                arrival,
                departure,
                guests);

            MessageBox.Show(
                "La réservation a été modifiée avec succès.",
                "Modification réussie",
                MessageBoxButton.OK,
                MessageBoxImage.Information);

            DialogResult = true;
            Close();
        }
        catch (Exception ex)
        {
            ShowError($"Erreur lors de la modification : {ex.Message}");
        }
        finally
        {
            _isSaving = false;
            SetBusy(false);
        }
    }

    // -------------------------------------------------------
    // CANCEL
    // -------------------------------------------------------

    private void Cancel_Click(
        object sender,
        RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    // -------------------------------------------------------
    // UI HELPERS
    // -------------------------------------------------------

    private void ShowError(string message)
    {
        ErrorText.Text = message;
    }

    private void SetBusy(bool busy)
    {
        SaveButton.IsEnabled = !busy;
        CancelButton.IsEnabled = !busy;
        ClientComboBox.IsEnabled = !busy;
        ArrivalDatePicker.IsEnabled = !busy;
        DepartureDatePicker.IsEnabled = !busy;
        GuestsTextBox.IsEnabled = !busy;
        RoomsList.IsEnabled = !busy;

        Cursor = busy
            ? System.Windows.Input.Cursors.Wait
            : System.Windows.Input.Cursors.Arrow;
    }

    // -------------------------------------------------------
    // ROOM OPTION
    // -------------------------------------------------------

    private sealed class RoomOption
    {
        public int Id { get; set; }

        public string Numero { get; set; } = string.Empty;

        public TypeChambre TypeChambre { get; set; } = null!;

        public int Capacity { get; set; }

        public decimal Price { get; set; }
    }
}
