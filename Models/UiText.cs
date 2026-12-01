namespace FarmConnect.Models;

public record NextStep(string Icon, string Text, string Link, string Tone);

public static class UiText   // plain words for everyday users
{
    public static string Status(OrderStatus s) => s switch
    {
        OrderStatus.Placed => "Waiting for farmer", OrderStatus.Accepted => "Confirmed", OrderStatus.Completed => "Completed",
        OrderStatus.Rejected => "Declined", OrderStatus.Cancelled => "Cancelled", OrderStatus.Expired => "No reply (expired)", _ => s.ToString()
    };
}