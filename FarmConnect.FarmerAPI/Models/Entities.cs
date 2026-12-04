using System.ComponentModel.DataAnnotations;
namespace FarmConnect.FarmerAPI.Models;

public class ApplicationUser : IdentityUser
{
    [Required, StringLength(100)] public string FullName { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
public class FarmerProfile
{
    public int Id { get; set; }
    public string UserId { get; set; }
    public ApplicationUser User { get; set; }
    [StringLength(100)] public string FarmName { get; set; }
    [StringLength(80)] public string Location { get; set; }
}
public class BuyerProfile
{
    public int Id { get; set; }
    public string UserId { get; set; }
    public ApplicationUser User { get; set; }
    [StringLength(200)] public string Address { get; set; }
}
