# FarmConnect M4: add, run, connect, demo

## 0. Back up first
```powershell
# in the folder that CONTAINS FarmConnect
Copy-Item FarmConnect FarmConnect-backup-M3 -Recurse
```

## 1. Copy the files
```
YourFolder/
├─ FarmConnect/              <- your existing app; MERGE the new files into it
│  ├─ Models/AiModels.cs
│  ├─ Data/AiDbContext.cs
│  ├─ Services/Ai/  (MarketAnalyzer, MarketRecommendationService, RecommendationStore,
│  │                 KnowledgeBase, HelpAssistant, ApiKeyAuthHandler, AiSetup).cs
│  ├─ Controllers/AiController.cs, MarketAnalysisController.cs
│  ├─ Views/Ai/MarketAdvisor.cshtml, Help.cshtml
│  ├─ wwwroot/css/ai.css, wwwroot/js/ai.js
│  ├─ AI/KnowledgeBase/*.pdf   (6 guides)
│  ├─ tools/make_guides.py
│  ├─ docs/Responsible-AI.md, Copilot-Evidence.md, foundry-agent-instructions.md, ai-flow.svg
│  └─ .vscode/mcp.json         (if you already have one, add only the "farmconnect" server)
├─ FarmConnect.McpServer/    <- new, NEXT TO FarmConnect (not inside it)
└─ FarmConnect.Tests/        <- new, NEXT TO FarmConnect (not inside it)
```
No existing file is overwritten (check `.vscode/mcp.json` and `docs/` if you have them).

## 2. Four small edits

### Edit 1: `Program.cs` (add two lines, replace nothing)
Directly **above** `var app = builder.Build();`
```csharp
builder.AddFarmConnectAi();
```
Directly **below** the block that calls `DbSeeder.InitAsync(...)`:
```csharp
await app.InitFarmConnectAiAsync();
```
`app.UseRateLimiter();`, `app.UseAuthentication();` and `app.UseAuthorization();` must already be there (M2).

### Edit 2: `Views/Shared/_Layout.cshtml` (menu links)
Add just **above** `<li class="nav-ind" aria-hidden="true"></li>`:
```cshtml
@if (User.IsInRole("Farmer")) { <li class="nav-item"><a class="nav-link @(ctl == "Ai" && (string)ViewContext.RouteData.Values["action"] == "MarketAdvisor" ? "active" : "")" asp-controller="Ai" asp-action="MarketAdvisor">✨ AI Advisor</a></li> }
@if (auth) { <li class="nav-item"><a class="nav-link @(ctl == "Ai" && (string)ViewContext.RouteData.Values["action"] == "Help" ? "active" : "")" asp-controller="Ai" asp-action="Help">💬 Help</a></li> }
```

### Edit 3: `_Layout.cshtml` (banner emoji and subtitle)
In `var emoji = ctl switch { ... }` add `"Ai" => "🤖",` before `_ =>`.
In `var sub = ctl switch { ... }` add this line before `_ =>`:
```csharp
"Ai" => "Smart help from real records, in simple pictures.",
```

### Edit 4: `Views/Dashboard/Farmer.cshtml` (dashboard card)
Inside `<div class="qas">`, add as the **first** card:
```cshtml
<a class="qa reveal" asp-controller="Ai" asp-action="MarketAdvisor"><span class="ar">→</span><span class="e">✨</span><h3>AI Market Advisor</h3><p>Where and when to sell.</p></a>
```

## 3. Package, secrets, run
```powershell
cd FarmConnect
dotnet add package PdfPig

# make a long random API key and keep it for Postman, MCP and Foundry
$key = [guid]::NewGuid().ToString("N") + [guid]::NewGuid().ToString("N")
dotnet user-secrets init
dotnet user-secrets set "AiApi:Keys:0:Key" $key
dotnet user-secrets set "AiApi:Keys:0:FarmerEmail" "farmer@demo.com"
$key

# SQL Server and Redis (the containers you already use)
docker start farmconnect-sql farmconnect-redis

$env:ASPNETCORE_ENVIRONMENT="Development"
dotnet build
dotnet run --urls "http://localhost:5000"
```
If M3 loads configuration from **Key Vault** and user-secrets are not picked up, add secrets named
`AiApi--Keys--0--Key`, `AiApi--Keys--0--FarmerEmail`, `Foundry--ApiKey`, `Foundry--Endpoint`, `Foundry--Deployment`.

Sign in as `farmer@demo.com` / `Demo@12345`, open **✨ AI Advisor**, press `Ctrl+Shift+R`.

### Optional: old sample prices
The advisor warns when the newest price is old. To move **only the sample rows** to end today (they stay labelled sample data), run in your SQL tool:
```sql
DECLARE @d int = DATEDIFF(day, (SELECT MAX(PriceDate) FROM dbo.PriceHistory WHERE Source LIKE 'Sample%'), CAST(GETDATE() AS date));
UPDATE dbo.PriceHistory SET PriceDate = DATEADD(day, @d, PriceDate) WHERE Source LIKE 'Sample%';
```
Then sign in as admin and flush the price cache on the Price History page.

## 4. Tests
Stop the app first (`Ctrl+C`), then:
```powershell
cd ..
dotnet test FarmConnect.Tests
```

## 5. Test the two REST APIs (Postman or PowerShell)
App running. Header on every call: `x-api-key: <your key>`.
```powershell
$h = @{ "x-api-key" = "<your key>" }
Invoke-RestMethod "http://localhost:5000/api/ai/market-analysis?produceId=1" -Headers $h | ConvertTo-Json -Depth 5

$body = @{ produceId = 1; quantity = 100; farmerLocation = "Coimbatore"; confirm = $false } | ConvertTo-Json
Invoke-RestMethod "http://localhost:5000/api/ai/sell-recommendations" -Method Post -Headers $h -ContentType "application/json" -Body $body | ConvertTo-Json -Depth 6
```
Expected: `confirm=false` → `saved: false`; `confirm=true` → status 201, `saved: true`; no or wrong key → 401; quantity 0 → 400.
If `produceId=1` is not tomato, use `?produce=Tomato` and take `produceId` from the answer.

## 6. MCP server
Second terminal (app still running):
```powershell
cd FarmConnect.McpServer
dotnet run --urls "http://localhost:5100"
```
Test in VS Code: open `.vscode/mcp.json` in the FarmConnect folder → **Start** → paste the key → in Copilot Chat (Agent mode) ask
"Use farmconnect to compare tomato prices". You should see only two tools.

## 7. Give Foundry a public address (dev tunnel)
Third terminal:
```powershell
winget install Microsoft.devtunnel
# reopen the terminal after installing
devtunnel user login
devtunnel host -p 5100 --allow-anonymous
```
Copy the `https://....devtunnels.ms` URL. Your MCP endpoint is that URL **+ `/mcp`**.
"Anonymous" only opens the tunnel; the MCP server still rejects requests without your key. Close the tunnel after the demo.

## 8. Microsoft Foundry (portal names can change slightly)
Check your credits, model availability and pricing first: model tokens and file search can cost money.
1. Go to https://ai.azure.com → create a **project**.
2. **Deploy a model** (pick a small chat model available to you). Note the deployment name.
3. **Agents → create** `FarmConnect Market Advisor`, choose that model.
4. Paste the text from `docs/foundry-agent-instructions.md` into **Instructions**.
5. **Tools → Add → Custom → Model Context Protocol (MCP)**
   - Name: `farmconnect`
   - Remote MCP server endpoint: `https://<tunnel>/mcp`
   - Authentication: **Key-based**, key `x-api-key`, value = your key
   - Allowed tools: only `get_market_price_analysis`, `generate_sell_recommendation`
   - Approval: **always**
6. **Tools / Knowledge → File search** → upload the 6 PDFs from `AI/KnowledgeBase`.
7. In the **Playground** ask: `I have 100 kg of tomatoes in Coimbatore. Which market should I sell in, and when?`
8. Approve tool 1, then tool 2 (preview). Answer `Yes, save it`. Approve the save.
9. Reload **AI Advisor** in the app: the saved card shows **🤖 Agent**. That is your end-to-end proof.

## 9. Help Assistant with a Foundry model (optional but recommended for the rubric)
Without this the assistant still searches the PDFs and shows the matching guide text.
```powershell
cd FarmConnect
dotnet user-secrets set "Foundry:Endpoint" "https://<resource>.openai.azure.com"
dotnet user-secrets set "Foundry:ApiKey" "<foundry key>"
dotnet user-secrets set "Foundry:Deployment" "<deployment name>"
```
Restart. Ask in **Help**: "What is the minimum order quantity?" and "Do you give farm loans?" (the second must say it cannot find it).
If it keeps showing raw guide text, the terminal shows the model's error status.

## 10. Demo order (about 5 minutes)
1. Advisor: tomato → 100 kg → Coimbatore → result → save (show the confirm box).
2. Help: one answered question, one "cannot find".
3. Postman: both APIs, plus a 401.
4. Foundry playground: tool calls, approval, saved card in the app.
5. Show `dotnet test`, Copilot screenshots, `docs/Responsible-AI.md`.

## 11. README addition (paste into `FarmConnect/README.md`)
````markdown
## 🤖 Milestone 4: AI decision support
<img src="docs/ai-flow.svg" alt="Animated AI request flow" width="100%"/>

```mermaid
flowchart LR
F["Farmer"] --> UI["AI Advisor and Help pages"]
UI --> S["MarketRecommendationService"]
UI --> H["HelpAssistant"] --> K["PDF guides"]
H --> M["Foundry model"]
A["Foundry agent"] --> MCP["MCP server: 2 tools"] --> API["2 REST APIs"] --> S
S --> V[("vw_PriceHistory and Redis")]
```
Responsible use: [docs/Responsible-AI.md](docs/Responsible-AI.md)
````

## If something fails
| Message | Fix |
|---|---|
| `AddFarmConnectAi` not found | Check the `Services/Ai` files are inside `FarmConnect`; run `dotnet build` |
| `UglyToad` not found | `dotnet add package PdfPig` |
| Duplicate attribute / strange errors after copying | `FarmConnect.McpServer` or `.Tests` was put inside `FarmConnect`; move it out |
| API returns 401 | Key under 24 characters, wrong email, locked account, or secrets not loaded (use Development) |
| "Not enough recent price records" | Add prices (admin) or use the sample-date script |
| Foundry cannot reach MCP | App, MCP server and tunnel must all be running; URL ends in `/mcp` |
| `dotnet ef` asks for a context | Add `--context ApplicationDbContext` |
