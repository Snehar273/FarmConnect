namespace FarmConnect.Models;

public class ProfileVm
{
    public string FullName { get; set; }
    public string Phone { get; set; }
    public string FarmName { get; set; }
    public string Place { get; set; }     // farmer: city. buyer: delivery city or address
    public string Email { get; set; }     // shown only, never changed here
    public string Role { get; set; }      // shown only
    public DateTime Joined { get; set; }
}