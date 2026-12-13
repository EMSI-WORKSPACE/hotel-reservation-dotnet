using System.ComponentModel.DataAnnotations;

namespace Hotel.Client.Models;

public sealed class LoginViewModel
{
    [Required(ErrorMessage = "L'adresse e-mail est obligatoire.")]
    [EmailAddress(ErrorMessage = "L'adresse e-mail n'est pas valide.")]
    [Display(Name = "Adresse e-mail")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Le mot de passe est obligatoire.")]
    [DataType(DataType.Password)]
    [Display(Name = "Mot de passe")]
    public string Password { get; set; } = "";

    public string? ReturnUrl { get; set; }
}

public sealed class RegisterViewModel
{
    [Required(ErrorMessage = "Le nom est obligatoire.")]
    [StringLength(100)]
    [Display(Name = "Nom")]
    public string Nom { get; set; } = "";

    [Required(ErrorMessage = "Le prénom est obligatoire.")]
    [StringLength(100)]
    [Display(Name = "Prénom")]
    public string Prenom { get; set; } = "";

    [Required(ErrorMessage = "L'adresse e-mail est obligatoire.")]
    [EmailAddress(ErrorMessage = "L'adresse e-mail n'est pas valide.")]
    [StringLength(150)]
    [Display(Name = "Adresse e-mail")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Le téléphone est obligatoire.")]
    [Phone(ErrorMessage = "Le numéro de téléphone n'est pas valide.")]
    [StringLength(30)]
    [Display(Name = "Téléphone")]
    public string Telephone { get; set; } = "";

    [Required(ErrorMessage = "Le CIN (ou numéro de passeport) est obligatoire.")]
    [StringLength(30)]
    [Display(Name = "CIN / Passeport")]
    public string Cin { get; set; } = "";

    [Required(ErrorMessage = "L'adresse est obligatoire.")]
    [StringLength(250)]
    [Display(Name = "Adresse")]
    public string Adresse { get; set; } = "";

    [Required(ErrorMessage = "La nationalité est obligatoire.")]
    [StringLength(80)]
    [Display(Name = "Nationalité")]
    public string Nationalite { get; set; } = "";

    [Required(ErrorMessage = "Le mot de passe est obligatoire.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Le mot de passe doit contenir au moins 8 caractères.")]
    [DataType(DataType.Password)]
    [Display(Name = "Mot de passe")]
    public string MotDePasse { get; set; } = "";

    [Required(ErrorMessage = "Confirmez le mot de passe.")]
    [Compare(nameof(MotDePasse), ErrorMessage = "Les deux mots de passe ne correspondent pas.")]
    [DataType(DataType.Password)]
    [Display(Name = "Confirmation du mot de passe")]
    public string ConfirmationMotDePasse { get; set; } = "";

    public string? ReturnUrl { get; set; }
}

public sealed class ProfileViewModel
{
    [Required(ErrorMessage = "Le nom est obligatoire.")]
    [StringLength(100)]
    [Display(Name = "Nom")]
    public string Nom { get; set; } = "";

    [Required(ErrorMessage = "Le prénom est obligatoire.")]
    [StringLength(100)]
    [Display(Name = "Prénom")]
    public string Prenom { get; set; } = "";

    [Required(ErrorMessage = "L'adresse e-mail est obligatoire.")]
    [EmailAddress(ErrorMessage = "L'adresse e-mail n'est pas valide.")]
    [StringLength(150)]
    [Display(Name = "Adresse e-mail")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Le téléphone est obligatoire.")]
    [Phone(ErrorMessage = "Le numéro de téléphone n'est pas valide.")]
    [StringLength(30)]
    [Display(Name = "Téléphone")]
    public string Telephone { get; set; } = "";

    [Required(ErrorMessage = "Le CIN (ou numéro de passeport) est obligatoire.")]
    [StringLength(30)]
    [Display(Name = "CIN / Passeport")]
    public string Cin { get; set; } = "";

    [Required(ErrorMessage = "L'adresse est obligatoire.")]
    [StringLength(250)]
    [Display(Name = "Adresse")]
    public string Adresse { get; set; } = "";

    [Required(ErrorMessage = "La nationalité est obligatoire.")]
    [StringLength(80)]
    [Display(Name = "Nationalité")]
    public string Nationalite { get; set; } = "";

    public DateTime DateCreation { get; set; }
}

public sealed class ChangePasswordViewModel
{
    [Required(ErrorMessage = "Le mot de passe actuel est obligatoire.")]
    [DataType(DataType.Password)]
    [Display(Name = "Mot de passe actuel")]
    public string CurrentPassword { get; set; } = "";

    [Required(ErrorMessage = "Le nouveau mot de passe est obligatoire.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Le mot de passe doit contenir au moins 8 caractères.")]
    [DataType(DataType.Password)]
    [Display(Name = "Nouveau mot de passe")]
    public string NewPassword { get; set; } = "";

    [Required(ErrorMessage = "Confirmez le nouveau mot de passe.")]
    [Compare(nameof(NewPassword), ErrorMessage = "Les deux mots de passe ne correspondent pas.")]
    [DataType(DataType.Password)]
    [Display(Name = "Confirmation")]
    public string ConfirmNewPassword { get; set; } = "";
}

