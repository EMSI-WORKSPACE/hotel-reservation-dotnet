using System;
using System.Windows;
using Hotel.Core.Enums;
using Hotel.Core.Models;
using Hotel.Core.Services;

namespace Hotel.Admin.Dialogs;

// One dialog for both "new employee" (Setup(null)) and "edit employee" (Setup(employee)).
public partial class EmployeDialog : Window
{
    private readonly IEmployeService _service;
    private Employe? _existing;

    public EmployeDialog(IEmployeService service)
    {
        InitializeComponent();
        _service = service;
        Setup(null);
        Loaded += (_, _) => NomBox.Focus();
    }

    public void Setup(Employe? existing)
    {
        _existing = existing;
        ErrorText.Text = "";

        if (existing == null)
        {
            Title = "New employee";
            TitleText.Text = "New employee";
            MatriculeLabel.Text = "Employee ID (auto if empty)";
            MatriculeBox.Text = "";
            MatriculeBox.IsReadOnly = false;
            NomBox.Text = "";
            PrenomBox.Text = "";
            EmailBox.Text = "";
            PhoneBox.Text = "";
            RoleBox.SelectedIndex = 1;
            HireDatePicker.SelectedDate = DateTime.Today;
            ActiveCheck.IsChecked = true;
            PasswordPanel.Visibility = Visibility.Visible;
        }
        else
        {
            Title = "Edit employee";
            TitleText.Text = "Edit employee";
            MatriculeLabel.Text = "Employee ID";
            MatriculeBox.Text = existing.Matricule;
            MatriculeBox.IsReadOnly = true;          // the employee ID never changes
            NomBox.Text = existing.Nom;
            PrenomBox.Text = existing.Prenom;
            EmailBox.Text = existing.Email;
            PhoneBox.Text = existing.Telephone;
            RoleBox.SelectedIndex = existing.Role == RoleEmploye.Administrateur ? 0 : 1;
            HireDatePicker.SelectedDate = existing.DateEmbauche == default ? DateTime.Today : existing.DateEmbauche;
            ActiveCheck.IsChecked = existing.EstActif;
            PasswordPanel.Visibility = Visibility.Collapsed;   // use "Reset password" instead
        }
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        ErrorText.Text = "";

        var emp = new Employe
        {
            Id = _existing?.Id ?? 0,
            Matricule = MatriculeBox.Text.Trim(),
            Nom = NomBox.Text,
            Prenom = PrenomBox.Text,
            Email = EmailBox.Text,
            Telephone = PhoneBox.Text,
            Role = RoleBox.SelectedIndex == 0 ? RoleEmploye.Administrateur : RoleEmploye.Receptionniste,
            DateEmbauche = (HireDatePicker.SelectedDate ?? DateTime.Today).Date,
            EstActif = ActiveCheck.IsChecked == true
        };

        SaveButton.IsEnabled = false;
        try
        {
            if (_existing == null)
            {
                if (PasswordBox.Password != ConfirmBox.Password)
                    throw new EmployeException("The two passwords are not identical.");

                await _service.CreateAsync(emp, PasswordBox.Password);
            }
            else
            {
                await _service.UpdateAsync(emp);
            }

            DialogResult = true;   // closes the dialog; the list reloads itself
        }
        catch (EmployeException ex)
        {
            ErrorText.Text = ex.Message;
        }
        catch (Exception ex)
        {
            ErrorText.Text = "Error: " + (ex.InnerException?.Message ?? ex.Message);
        }
        finally
        {
            SaveButton.IsEnabled = true;
        }
    }
}
