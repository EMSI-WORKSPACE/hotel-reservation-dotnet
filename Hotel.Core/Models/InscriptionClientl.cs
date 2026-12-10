using System.ComponentModel.DataAnnotations;

namespace Hotel.Client.Models;

public class InscriptionClientl
{
    [Required(ErrorMessage = "Le prénom est obligatoire.")]
    public string Prenom { get; set; } = string.Empty;

    [Required(ErrorMessage = "Le nom est obligatoire.")]
    public string Nom { get; set; } = string.Empty;

    [Required(ErrorMessage = "L'adresse e-mail est obligatoire.")]
    [EmailAddress(ErrorMessage = "Adresse e-mail invalide.")]
    public string Email { get; set; } = string.Empty;

    public string Pays { get; set; } = "Maroc";
    public string IndicatifPays { get; set; } = "+212";

    [Required(ErrorMessage = "Le numéro de téléphone est obligatoire.")]
    public string Telephone { get; set; } = string.Empty;

    [Required(ErrorMessage = "Le mot de passe est obligatoire.")]
    [MinLength(6, ErrorMessage = "Minimum 6 caractères.")]
    public string MotDePasse { get; set; } = string.Empty;

    [Required(ErrorMessage = "Veuillez confirmer le mot de passe.")]
    [Compare(nameof(MotDePasse), ErrorMessage = "Les mots de passe ne correspondent pas.")]
    public string ConfirmationMotDePasse { get; set; } = string.Empty;

    public string? Cin { get; set; }
    public string? Adresse { get; set; }
}