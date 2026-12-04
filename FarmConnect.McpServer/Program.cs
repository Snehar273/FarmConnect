using FarmConnect.McpServer;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHttpContextAccessor();
builder.Services.AddHttpClient<FarmConnectApi>(c =>
{
    c.BaseAddress = new Uri((builder.Configuration["FarmConnect:BaseUrl"] ?? "http://localhost:5000").TrimEnd('/') + "/");
    c.Timeout = TimeSpan.FromSeconds(30);
});
builder.Services.AddMcpServer()
    .WithHttpTransport(o => o.Stateless = true)
    .WithTools<FarmConnectTools>(); // exactly two tools

var app = builder.Build();

// Every MCP request needs a key that FarmConnect accepts.
app.Use(async (ctx, next) =>
{
    if (ctx.Request.Path.StartsWithSegments("/mcp"))
    {
        var api = ctx.RequestServices.GetRequiredService<FarmConnectApi>();
        if (string.IsNullOrEmpty(ctx.Request.Headers[FarmConnectApi.KeyHeader]) || !await api.IsValidKeyAsync(ctx.RequestAborted))
        {
            ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }
    }
    await next();
});

app.MapGet("/", () => "FarmConnect MCP server is running. Endpoint: /mcp");
app.MapMcp("/mcp");
app.Run();
