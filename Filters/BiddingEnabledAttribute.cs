using Microsoft.AspNetCore.Mvc.Filters;
namespace FarmConnect.Filters;

// put on any action that must not work while the global bidding flag is OFF (answers 404 server-side)
public class BiddingEnabledAttribute() : TypeFilterAttribute(typeof(BiddingEnabledFilter));

public class BiddingEnabledFilter(IOptionsMonitor<BiddingOptions> opts) : IActionFilter
{
    public void OnActionExecuting(ActionExecutingContext c) { if (!opts.CurrentValue.Enabled) c.Result = new NotFoundResult(); }
    public void OnActionExecuted(ActionExecutedContext c) { }
}