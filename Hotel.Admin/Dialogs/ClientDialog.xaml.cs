using System.Net.Mail;
using System.Windows;
using Hotel.Core.Models;
using Hotel.Core.Services;

namespace Hotel.Admin.Dialogs;
using Client = Hotel.Core.Models.Client;
public partial class ClientDialog : Window
{
    private readonly IClientService _clientService;
    private readonly Client? _existingClient;

    public ClientDialog(
        IClientService clientService,
        Client? client = null)
    {
        InitializeComponent();

        _clientService = clientService;
        _existingClient = client;

        if (client is not null)
        {
            DialogTitle.Text = "Modifier le client";
            SaveButton.Content = "Enregistrer les modifications";

            NomBox.Text = client.Nom;
            PrenomBox.Text = client.Prenom;
            CinBox.Text = client.Cin;
            EmailBox.Text = client.Email;
            TelephoneBox.Text = client.Telephone;
            AdresseBox.Text = client.Adresse;
            NationaliteBox.Text = client.Nationalite;
        }
    }

    private async void Save_Click(
        object sender, RoutedEventArgs e)
    {
        if (!ValidateForm())
            return;

        SaveButton.IsEnabled = false;

        try
        {
            var client = new Client
            {
                Id = _existingClient?.Id ?? 0,

                Nom = NomBox.Text.Trim(),
                Prenom = PrenomBox.Text.Trim(),
                Cin = CinBox.Text.Trim(),
                Email = EmailBox.Text.Trim(),
                Telephone = TelephoneBox.Text.Trim(),
                Adresse = AdresseBox.Text.Trim(),
                Nationalite = NationaliteBox.Text.Trim()
            };

            await _clientService.AddAsync(client);

            DialogResult = true;
            Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                ex.Message,
                "Erreur d'enregistrement",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        finally
        {
            SaveButton.IsEnabled = true;
        }
    }

    private bool ValidateForm()
    {
        if (string.IsNullOrWhiteSpace(NomBox.Text) ||
            string.IsNullOrWhiteSpace(PrenomBox.Text) ||
            string.IsNullOrWhiteSpace(CinBox.Text) ||
            string.IsNullOrWhiteSpace(EmailBox.Text))
        {
            MessageBox.Show(
                "Veuillez remplir tous les champs obligatoires.",
                "Validation",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);

            return false;
        }

        try
        {
            _ = new MailAddress(EmailBox.Text.Trim());
        }
        catch
        {
            MessageBox.Show(
                "Veuillez saisir une adresse email valide.",
                "Email invalide",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);

            EmailBox.Focus();
            return false;
        }

        return true;
    }

    private void Cancel_Click(
        object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}