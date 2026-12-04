using System.ComponentModel.DataAnnotations;
namespace FarmConnect.FarmerAPI.Dtos;

public class LoginDto
{
    [Required, EmailAddress] public string Email { get; set; }
    [Required] public string Password { get; set; }
}
public class TokenDto
{
    public string AccessToken { get; set; }
    public string TokenType { get; set; } = "Bearer";
    public DateTime ExpiresAtUtc { get; set; }
    public string UserId { get; set; }
    public string FullName { get; set; }
    public string Role { get; set; }
}
public class RegisterDto
{
    [Required, StringLength(100)] public string FullName { get; set; }
    [Required, EmailAddress] public string Email { get; set; }
    [Required, StringLength(100, MinimumLength = 8)] public string Password { get; set; }
    [Required, RegularExpression("^(Farmer|Buyer)$", ErrorMessage = "Role must be Farmer or Buyer.")] public string Role { get; set; }
    [Phone] public string Mobile { get; set; }
    [StringLength(100)] public string FarmName { get; set; }
    /// <summary>Farm location for farmers, delivery address for buyers.</summary>
    [Required, StringLength(200)] public string Location { get; set; }
}
public class FarmerProfileDto
{
    public string UserId { get; set; }
    public string FullName { get; set; }
    public string Email { get; set; }
    public string Phone { get; set; }
    public string FarmName { get; set; }
    public string Location { get; set; }
}
public class UpdateFarmerProfileDto
{
    [Required, StringLength(100)] public string FarmName { get; set; }
    [Required, StringLength(80)] public string Location { get; set; }
}
public class BuyerProfileDto
{
    public string UserId { get; set; }
    public string FullName { get; set; }
    public string Email { get; set; }
    public string Phone { get; set; }
    public string Address { get; set; }
}
public class UpdateBuyerProfileDto
{
    [Required, StringLength(200)] public string Address { get; set; }
}
