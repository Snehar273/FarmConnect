using System.ComponentModel.DataAnnotations;
namespace FarmConnect.Models;

public class ForgotVm { [Required, EmailAddress, Display(Name = "Email address")] public string Email { get; set; } }
public class ResetVm
{
    [Required] public string UserId { get; set; }
    [Required] public string Token { get; set; }
    [Required, DataType(DataType.Password), Display(Name = "New password")] public string Password { get; set; }
    [Required, DataType(DataType.Password), Compare("Password", ErrorMessage = "Passwords do not match."), Display(Name = "Confirm new password")] public string ConfirmPassword { get; set; }
}