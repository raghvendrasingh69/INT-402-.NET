using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;

namespace STM.ViewModels;

public class RegisterViewModel
{
    [Required(ErrorMessage = "Please enter your full name.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "Name must be 2 to 100 characters.")]
    [Display(Name = "Full name")]
    public string FullName { get; set; } = "";

    [Required(ErrorMessage = "Please enter your email address.")]
    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    [StringLength(256)]
    [Remote(action: "IsEmailAvailable", controller: "Account",
            ErrorMessage = "This email is already registered. Try logging in.")]
    public string Email { get; set; } = "";

    [RegularExpression(@"^\+?[0-9\s\-]{10,15}$", ErrorMessage = "Enter a valid phone number (10 to 15 digits).")]
    [Display(Name = "Phone (optional)")]
    public string? Phone { get; set; }

    [Required(ErrorMessage = "Please choose a password.")]
    [DataType(DataType.Password)]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Password must be at least 8 characters.")]
    [RegularExpression(@"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d).{8,}$",
        ErrorMessage = "Use at least one uppercase letter, one lowercase letter and one number.")]
    public string Password { get; set; } = "";

    [Required(ErrorMessage = "Please confirm your password.")]
    [DataType(DataType.Password)]
    [Compare(nameof(Password), ErrorMessage = "Passwords do not match.")]
    [Display(Name = "Confirm password")]
    public string ConfirmPassword { get; set; } = "";
}

public class LoginViewModel
{
    [Required(ErrorMessage = "Please enter your email address.")]
    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Please enter your password.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = "";

    [Display(Name = "Remember me")]
    public bool RememberMe { get; set; }

    public string? ReturnUrl { get; set; }
}

public class ProfileViewModel
{
    [Required(ErrorMessage = "Please enter your full name.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "Name must be 2 to 100 characters.")]
    [Display(Name = "Full name")]
    public string FullName { get; set; } = "";

    [Display(Name = "Email")]
    public string Email { get; set; } = "";          

    [RegularExpression(@"^\+?[0-9\s\-]{10,15}$", ErrorMessage = "Enter a valid phone number (10 to 15 digits).")]
    [Display(Name = "Phone")]
    public string? Phone { get; set; }

    public DateTime? MemberSince { get; set; }       
}