<div align="center">

<img src="docs/banner.svg" alt="FarmConnect animated banner" width="100%"/>

[![Typing SVG](https://readme-typing-svg.demolab.com?font=Fira+Code&weight=600&size=22&pause=1000&color=2D4A2B&center=true&vCenter=true&width=860&lines=Farmers+list+produce+%F0%9F%8C%BE;Buyers+order+or+bid+fresh+%F0%9F%9B%92;Orders+trigger+logistics+automatically+%F0%9F%9A%9A;Redis+serves+prices+fast+%E2%9A%A1;AI+suggests+where+and+when+to+sell+%F0%9F%A4%96;Secrets+live+in+Azure+Key+Vault+%F0%9F%94%90)](https://git.io/typing-svg)

![.NET](https://img.shields.io/badge/.NET-8.0-512BD4?style=for-the-badge&logo=dotnet&logoColor=white)
![SQL Server](https://img.shields.io/badge/SQL%20Server-CC2927?style=for-the-badge&logo=microsoftsqlserver&logoColor=white)
![Redis](https://img.shields.io/badge/Redis-DC382D?style=for-the-badge&logo=redis&logoColor=white)
![EF Core](https://img.shields.io/badge/EF%20Core-8-2d4a2b?style=for-the-badge)
![Bootstrap](https://img.shields.io/badge/Bootstrap-5.3-7952B3?style=for-the-badge&logo=bootstrap&logoColor=white)
![Chart.js](https://img.shields.io/badge/Chart.js-4-FF6384?style=for-the-badge&logo=chartdotjs&logoColor=white)
![Docker](https://img.shields.io/badge/Docker-2496ED?style=for-the-badge&logo=docker&logoColor=white)
![Ocelot](https://img.shields.io/badge/Ocelot-API%20Gateway-2d4a2b?style=for-the-badge)
![Azure](https://img.shields.io/badge/Azure-Key%20Vault-0078D4?style=for-the-badge&logo=microsoftazure&logoColor=white)
![Postman](https://img.shields.io/badge/Postman-tested-FF6C37?style=for-the-badge&logo=postman&logoColor=white)
![Security](https://img.shields.io/badge/Security-hardened-2d4a2b?style=for-the-badge&logo=letsencrypt&logoColor=white)

</div>

---

## 🌱 What is FarmConnect?

A farmer-to-buyer agricultural marketplace. It started as a **modular monolith** (M1, M2) and grew into **three APIs behind an Ocelot gateway** (M3, M4), with an MVC front end, a bidding mode, Azure Key Vault secrets and an AI market advisor.
**Farmers** publish produce, accept bids and get selling advice, **Buyers** search, order or bid, **Admins** monitor orders, transport, bidding and system health.

<img src="docs/flow.svg" alt="Animated order and cache flow" width="100%"/>

## ✅ What is inside

### Milestone 1: the marketplace

| # | Module | Status |
|---|--------|:------:|
| 1 | Registration, login, **Farmer / Buyer / Admin** roles (ASP.NET Core Identity) | ✅ |
| 2 | Farmer produce management: add, edit, deactivate, history-safe remove, image upload | ✅ |
| 3 | Buyer marketplace: search, grade / price / location filters, sorting, quantity picker | ✅ |
| 4 | Order placement: minimum quantity and stock validation, **atomic transaction**, stock reserve and release | ✅ |
| 5 | **Price history from a SQL view** `vw_PriceHistory` with interactive Chart.js charts | ✅ |
| 6 | Farmer earnings: daily, weekly, monthly or custom range, gross, costs, net proceeds | ✅ |

### Milestone 2: services, events and caching

| # | Module | Status |
|---|--------|:------:|
| 1 | **FarmerService, ProduceService, OrderService** (plus LogisticsService and PriceCacheService) behind interfaces and dependency injection | ✅ |
| 2 | **`OrderPlaced` event books logistics**: transactional **outbox**, background worker, idempotent handler, retries | ✅ |
| 3 | **Redis caches market prices**: cache-aside, TTLs, versioned invalidation, automatic **SQL fallback** | ✅ |

### Milestone 3: bidding, configuration and security

| # | Module | Status |
|---|--------|:------:|
| 1 | **Global bidding feature flag**: Admin switches bidding on or off for the whole marketplace | ✅ |
| 2 | **Listing-level bidding**: a farmer chooses which listings accept bids | ✅ |
| 3 | **Buyer bids** and **farmer accept / reject**, with an **accepted bid becoming a normal order** (same atomic stock check, outbox event and logistics booking) | ✅ |
| 4 | **Secret management**: User Secrets locally, environment variables in deployment, **Azure Key Vault** with RBAC and Managed Identity | ✅ |
| 5 | **Microservices split**: `FarmerAPI`, `ProduceAPI`, `OrderAPI` and `FarmConnect.Shared` (contracts), reached through an **Ocelot API Gateway** | ✅ |
| 6 | **Security hardening**: role and ownership checks, input validation, negative tests in Postman (Buyer on a Farmer-only route gets **403**) | ✅ |

### Milestone 4: AI market and selling-time advisor

| # | Module | Status |
|---|--------|:------:|
| 1 | **Historical price analysis** from the existing price-history data | ✅ |
| 2 | **Market comparison**: the same produce compared across markets | ✅ |
| 3 | **Market Pulse**: pick a vegetable and see a seven-day price graph across markets | ✅ |
| 4 | **Best market and best selling time** recommendation | ✅ |
| 5 | **Explainable advice**: every recommendation says what it is based on | ✅ |
| 6 | **Honest fallback**: with too little history it says so instead of inventing a prediction | ✅ |

## 🧭 Architecture

```mermaid
flowchart LR
  UI["Browser: Razor, Bootstrap, JS"] --> MVC["FarmConnect MVC"]
  MVC --> GW["Ocelot API Gateway"]
  GW --> FA["FarmerAPI"]
  GW --> PA["ProduceAPI"]
  GW --> OA["OrderAPI"]
  FA --> SH["FarmConnect.Shared: contracts"]
  PA --> SH
  OA --> SH
  FA --> DB[("SQL Server via EF Core")]
  PA --> DB
  OA --> DB
  PA --> R[("Redis cache")]
  DB --> V[["vw_PriceHistory view"]]
  PA --> AI["Market Advisor: trend and market analysis"]
  AI --> V
  OA -- "writes Order and Outbox event" --> DB
  W["OutboxProcessor, BackgroundService"] -- "reads pending events" --> DB
  W --> H["OrderPlacedHandler"] --> L["LogisticsService"] --> DB
  KV[("Azure Key Vault")] -. "Managed Identity" .-> MVC
  KV -. "Managed Identity" .-> GW
```

```mermaid
erDiagram
  AspNetUsers ||--o| FarmerProfiles : has
  AspNetUsers ||--o| BuyerProfiles : has
  AspNetUsers ||--o{ Listings : publishes
  Produce ||--o{ Listings : describes
  Produce ||--o{ PriceHistory : priced_in
  AspNetUsers ||--o{ Orders : places
  Orders ||--|{ OrderItems : contains
  Listings ||--o{ OrderItems : ordered_in
  Listings ||--o{ Bids : receives
  AspNetUsers ||--o{ Bids : submits
  Bids ||--o| Orders : "accepted becomes"
  Orders ||--o{ SellingExpenses : records
  Orders ||--o| LogisticsBookings : "has one"
  LogisticsPartners ||--o{ LogisticsBookings : "assigned to"
  FeatureFlags {
    string Name
    bool IsEnabled
  }
  Bids {
    guid BidId
    decimal OfferedUnitPrice
    decimal Quantity
    string Status
  }
  OutboxEvents {
    guid EventId
    string EventType
    string Status
    int RetryCount
  }
```

## 🔒 Order flow: concurrency-safe, with an outbox

```mermaid
sequenceDiagram
  participant Buyer
  participant App as OrderService
  participant DB as SQL Server
  participant W as Outbox worker
  participant L as LogisticsService
  Buyer->>App: place order (quantity)
  App->>App: validate active listing, minimum quantity, stock
  App->>DB: BEGIN TRANSACTION
  App->>DB: UPDATE stock WHERE enough stock and still active
  alt 0 rows updated
    App->>DB: ROLLBACK
    App-->>Buyer: stock changed, please retry
  else 1 row updated
    App->>DB: INSERT Order, OrderItem (price snapshot), OutboxEvent
    App->>DB: COMMIT
    App-->>Buyer: order placed
  end
  loop every 2 seconds
    W->>DB: claim pending OrderPlaced event
    W->>L: book transport for the order
    L->>DB: one booking per order (unique OrderId)
    W->>DB: mark event Processed, or retry up to 5 times
  end
```

```mermaid
stateDiagram-v2
  [*] --> Placed
  Placed --> Accepted: farmer accepts
  Placed --> Rejected: farmer rejects
  Placed --> Cancelled: buyer cancels
  Accepted --> Completed: farmer completes
  Accepted --> Cancelled: farmer cancels
  Completed --> [*]
```

**Stock rules:** reserved when an order is *Placed*, released if it is *Rejected* or *Cancelled*, counted as *sold* when *Completed*. A database `CHECK` constraint prevents negative stock, and `AgreedUnitPrice` is stored per order item so old revenue never changes when prices change.

## 🤝 Bidding (M3)

Bidding is **off until an Admin turns it on**, and even then only listings the farmer opened for bids accept them.

```mermaid
flowchart TD
  A["Buyer opens a listing"] --> B{"Global bidding flag ON?"}
  B -- no --> O["Normal fixed-price order only"]
  B -- yes --> C{"Listing allows bids?"}
  C -- no --> O
  C -- yes --> D["Buyer submits bid: price and quantity"]
  D --> E{"Valid? minimum quantity, stock, positive price"}
  E -- no --> X["Bid rejected with a clear message"]
  E -- yes --> F["Bid saved as Pending"]
  F --> G{"Farmer decision"}
  G -- reject --> H["Bid Rejected, buyer notified"]
  G -- accept --> I["OrderService: same atomic stock transaction"]
  I --> J{"Stock still enough?"}
  J -- no --> K["Bid fails safely, nothing reserved"]
  J -- yes --> L["Order created at the bid price + OutboxEvent"]
  L --> M["Logistics booked automatically"]
```

```mermaid
stateDiagram-v2
  [*] --> Pending
  Pending --> Accepted: farmer accepts
  Pending --> Rejected: farmer rejects
  Pending --> Withdrawn: buyer withdraws
  Pending --> Expired: flag turned off or listing closed
  Accepted --> OrderPlaced: order created
  OrderPlaced --> [*]
  Rejected --> [*]
  Withdrawn --> [*]
  Expired --> [*]
```

- **One path to an order.** An accepted bid goes through the *same* `OrderService` transaction as a normal order, so stock checks, the price snapshot, the outbox event and logistics all behave identically.
- **Server-side truth.** The bid price, quantity, role and ownership are validated on the server, never trusted from the browser.

## 🔑 Secret management (M3)

```mermaid
flowchart LR
  subgraph Local["Local development"]
    US["dotnet user-secrets"]
  end
  subgraph Cloud["Azure deployment"]
    MI["Managed Identity"] --> KV[("Azure Key Vault, RBAC")]
  end
  US --> CFG["IConfiguration"]
  KV --> CFG
  ENV["Environment variables"] --> CFG
  CFG --> APP["MVC, Gateway and APIs"]
```

| Secret in Key Vault | Used for |
|---------------------|----------|
| `ConnectionStrings--Default` | SQL Server connection |
| `Redis--Configuration` | Redis connection |
| `Seed--AdminPassword` | First Admin account password |
| `Groq--ApiKey` | AI service key |
| `AiApi--Keys--0--Key` | AI API key |

- A double dash `--` in a secret name becomes the `:` configuration separator, so `ConnectionStrings--Default` is read as `ConnectionStrings:Default`.
- The vault uses **Azure RBAC**. The developer holds *Key Vault Secrets Officer* and the deployed app holds *Key Vault Secrets User* through its **Managed Identity**, so no key is stored in code or in committed `appsettings`.
- Precedence: Key Vault and environment variables override User Secrets, which override `appsettings.json`.

## 🤖 AI market and selling-time advisor (M4)

Helps a farmer answer three questions: **which market**, **when to sell**, and **why**.

```mermaid
flowchart TD
  A["Farmer picks a produce"] --> B["Load history from vw_PriceHistory"]
  B --> C{"Enough history?"}
  C -- no --> N["Say so honestly: not enough data, show what exists, no invented forecast"]
  C -- yes --> D["Compare average price per market"]
  D --> E["Trend: moving average and slope per market"]
  E --> F["Day-of-week pattern: which days price best"]
  F --> G["Score markets: level + trend + stability"]
  G --> H["Best market and best selling window"]
  H --> I["Build explanation: data range, averages, trend, days used"]
  I --> J["Show recommendation card + charts"]
```

```mermaid
sequenceDiagram
  participant F as Farmer
  participant UI as Market Pulse page
  participant GW as Gateway
  participant P as ProduceAPI
  participant R as Redis
  participant DB as SQL Server
  F->>UI: choose vegetable
  UI->>GW: GET /advice?produce=...
  GW->>P: forward request
  P->>R: cached prices?
  alt hit
    R-->>P: rows
  else miss or Redis down
    P->>DB: query vw_PriceHistory
    DB-->>P: rows
  end
  P->>P: analyse trend, compare markets, choose window
  P-->>UI: recommendation + reasons + confidence
  UI-->>F: best market, best time, why
```

- **Explainable by design.** Each recommendation lists the period used, per-market averages, the trend direction and the days that scored best.
- **Honest about limits.** If a produce or market has too few data points, the advisor says *not enough history* rather than guessing. A recommendation is **guidance from past prices, not a guarantee**.
- **Market Pulse.** Pick a vegetable and compare its **seven-day price movement across markets** on one chart.
- **Starts simple.** Trend and market comparison are plain C# analysis. A learning model such as ML.NET is only worth adding once there is enough reliable history.
- Prices come from the clearly labelled **sample dataset**, so advice quality depends on the data you plug in.

## 🚚 Logistics booking (M2)

- After an order is saved, an `OrderPlaced` event sits in the **outbox table in the same transaction**, so a crash cannot lose it.
- A background worker processes events. A **unique `OrderId`** on bookings means processing an event twice still creates **one** booking.
- A partner is chosen if it is **active and available**, covers the **pickup and delivery** areas, has enough **capacity**, and has the lowest rate. Units kg, quintal and ton convert to kg.
- If nobody fits, the booking becomes **PendingAssignment**. Admin can assign manually or press **Re-match**. A rejected or cancelled order cancels its booking.
- Partners are **demo records**, costs are **estimates**, and no real vehicle is dispatched.

## ⚡ Redis price cache (M2)

```mermaid
flowchart TD
  A["Price request"] --> B{"Redis reachable?"}
  B -- yes --> C{"Key in cache?"}
  C -- hit --> R["Return cached rows"]
  C -- miss --> D["Query vw_PriceHistory"] --> E["Store with TTL"] --> R
  B -- no --> F["Query SQL Server directly"] --> R
```

- Keys look like `farmconnect:prices:{produceId}:{market}:{from}:{to}:v{version}`. TTLs: today **30 min**, history **60 min**, static lists **6 h** (configurable).
- Adding a price bumps a **version number**, so stale keys are never read again. Admins can also flush the cache.
- If Redis fails, the app logs it, uses SQL Server, and skips Redis for 30 seconds. Redis never blocks the marketplace.
- Only public price data is cached. **Stock is never cached**; order placement always checks SQL Server.

## 🛡️ Security and data protection

| Area | What FarmConnect does |
|------|-----------------------|
| **Passwords** | ASP.NET Core Identity **salted PBKDF2 hashes**, never stored or logged in plain text. Minimum 8 characters with upper, lower, digit, symbol and 4 distinct characters. |
| **Brute force** | Account **lockout** after 5 failed logins (15 minutes) and a **rate limit** of 12 login or register requests per minute per IP. |
| **Sessions** | `HttpOnly`, `SameSite=Lax` cookies, 8-hour sliding expiry, `Secure` over HTTPS. Locking a user **signs them out within about a minute**. |
| **CSRF** | Anti-forgery token on every POST, with a `SameSite=Strict` anti-forgery cookie. |
| **XSS and injection** | Razor output encoding, HTML-escaped JSON in pages, a **Content-Security-Policy**, and EF Core parameterised queries (the only raw SQL is fixed DDL). |
| **Headers** | `X-Content-Type-Options`, `X-Frame-Options: DENY`, `Referrer-Policy`, `Permissions-Policy`, HSTS in production, and `Cache-Control: no-store` for signed-in pages. |
| **Authorization** | Role checks plus **ownership checks**: farmers touch only their listings and bids, buyers see only their orders and bids, and admin pages are Admin-only. Prices, bid amounts and quantities are never trusted from the browser. |
| **Registration** | Only **Farmer** and **Buyer** can be chosen at sign-up. Admin is never selectable and is created only through the seed with your own password. |
| **Privacy** | Login and register never reveal whether an email exists. No card, ID or payment data is collected. |
| **Uploads** | Type, size and **file-signature** checks, random file names, `nosniff`. |
| **Secrets** | Nothing sensitive in source. **User Secrets** locally, **environment variables** or **Azure Key Vault** in deployment. Outside Development the app refuses to create an admin without your own password, and **demo accounts exist only in Development**. |

**Known limits (honest list):** no email verification or MFA yet, no payment gateway, run behind HTTPS in production, and keep database backups and key storage per your host.

## 🚀 Quick start on Windows

```powershell
# 1) tools: .NET 8 SDK, VS Code, Docker Desktop
winget install Microsoft.DotNet.SDK.8

# 2) SQL Server and Redis in Docker
docker run -e "ACCEPT_EULA=Y" -e "MSSQL_SA_PASSWORD=FarmConnect#2026" -p 1433:1433 --name farmconnect-sql -d mcr.microsoft.com/mssql/server:2022-latest
docker run -d --name farmconnect-redis -p 6379:6379 redis:7

# 3) keep secrets out of the project (run inside each project that needs them)
cd FarmConnect
dotnet user-secrets init
dotnet user-secrets set "Seed:AdminPassword" "ChooseAStrongAdminPassword!9"
dotnet user-secrets set "ConnectionStrings:Default" "<your SQL Server connection string>"
dotnet user-secrets set "Redis:Configuration" "localhost:6379"

# 4) run the services (one terminal each)
dotnet run --project FarmerAPI
dotnet run --project ProduceAPI
dotnet run --project OrderAPI
dotnet run --project Gateway
$env:ASPNETCORE_ENVIRONMENT="Development"
dotnet run --project FarmConnect --urls "http://localhost:5000"
```

The first start creates the database, roles, the price-history view, the M2 and M3 tables and sample data. Change `ConnectionStrings:Default` or `Redis:Configuration` for other servers.

### ☁️ Azure Key Vault setup

```powershell
az login
az group create --name FarmConnect-RG --location <your-region>
az keyvault create --name <your-vault-name> --resource-group FarmConnect-RG --enable-rbac-authorization true

# give yourself rights to write secrets
az role assignment create --assignee <your-user-id> --role "Key Vault Secrets Officer" --scope <vault-resource-id>

# store secrets (-- becomes : in configuration)
az keyvault secret set --vault-name <your-vault-name> --name "ConnectionStrings--Default" --value "<value>"
az keyvault secret set --vault-name <your-vault-name> --name "Redis--Configuration" --value "<value>"
az keyvault secret set --vault-name <your-vault-name> --name "Seed--AdminPassword" --value "<value>"

# give the deployed app read-only access through its Managed Identity
az role assignment create --assignee <app-managed-identity-id> --role "Key Vault Secrets User" --scope <vault-resource-id>
```

Set `KeyVault:Uri` to your vault address in the app settings and the app reads secrets with `DefaultAzureCredential`.

### 🔑 Development demo accounts (Development only)

| Role | Email | Password |
|------|-------|----------|
| 🛡️ Admin | `admin@farmconnect.com` | the value you set in `Seed:AdminPassword`, or `Admin@12345` if unset |
| 🧑‍🌾 Farmer | `farmer@demo.com` | `Demo@12345` |
| 🛒 Buyer | `buyer@demo.com` | `Demo@12345` |

## ✨ UI highlights

- 🌄 **Living farm scene**: moving sun, clouds, birds, parallax hills, a tractor, a live listing carousel, and light and dark themes
- 🧭 Animated header and footer, scroll progress bar, back-to-top, and an interactive FAQ with search
- 📊 **Dashboards**: animated KPI cards, gauges, charts, action inbox, stock bars, and order timelines
- 💹 **Price History and Earnings**: switchable charts, waterfall, heat strip, profit margin and money-flow views
- 🤖 **Market Pulse and Advisor**: vegetable picker, seven-day multi-market chart, and a recommendation card with its reasons
- 🤝 **Bidding**: bid box on listings, farmer bid inbox with accept and reject, and live bid status
- 🛡️ **Admin control room**: auto-refreshing numbers, live order feed, alerts, health gauges and the bidding on/off switch
- 🚚 **Logistics**: animated route map, filterable booking cards, partner switches and the event pipeline
- 📝 **Register wizard**: role cards, live validity ticks, password generator and checklist, and a review card

## 📁 Structure

```
FarmConnect/
├─ FarmConnect/            MVC app: Controllers · Views · wwwroot · Services
│  ├─ Controllers/         Account · Dashboard · Listings · Market · Orders · Bids · Price · Advisor · Earnings · Admin · Logistics
│  ├─ Services/            Farmer, Produce, Order, Bidding, Logistics, Outbox, Redis cache, Market advisor
│  ├─ Models/              Entities.cs · ViewModels.cs
│  ├─ Data/                ApplicationDbContext · DbSeeder
│  ├─ Views/               Razor pages and partials
│  └─ wwwroot/             css · js · uploads
├─ FarmerAPI/              Farmer endpoints
├─ ProduceAPI/             Produce, prices and advisor endpoints
├─ OrderAPI/               Orders, bids and logistics endpoints
├─ FarmConnect.Shared/     Shared contracts and common code
├─ docs/                   banner.svg · flow.svg
└─ Database/               vw_PriceHistory.sql
```

## 🧪 Test checklist

**M1**
- [ ] Farmer lists 500 kg, minimum 50 kg at ₹25/kg
- [ ] Buyer orders 20 kg is rejected, 600 kg is rejected, 100 kg succeeds and stock becomes 400 kg
- [ ] Farmer accepts and completes, and the sale appears in Earnings
- [ ] Rejecting or cancelling restores stock
- [ ] Another farmer cannot open `/Listings/Edit/{id}` of this listing (404)

**M2**
- [ ] A new order creates an `OrderPlaced` event that becomes **Processed**, and a booking appears
- [ ] A route no partner covers shows **PendingAssignment**, and **Re-match** or manual assignment fixes it
- [ ] Cancelling the order cancels its booking
- [ ] Price History: first load is a cache **miss**, the refresh is a **hit**, and adding a price invalidates it
- [ ] `docker stop farmconnect-redis` still serves prices from SQL Server

**M3**
- [ ] With the bidding flag **off**, no bid box appears and a direct bid request is refused
- [ ] With the flag **on**, only listings opened for bids accept bids
- [ ] Buyer submits a valid bid and the farmer sees it in the inbox
- [ ] Farmer **rejects** a bid and the buyer sees *Rejected*
- [ ] Farmer **accepts** a bid and an order is created at the bid price, stock is reserved and a logistics booking appears
- [ ] Two bids for the last stock: only one can be accepted, the other fails safely
- [ ] A Buyer calling a Farmer-only endpoint gets **403**, and an unauthenticated call gets **401**
- [ ] Farmer, Buyer and Admin logins return **200** in Postman
- [ ] Admin cannot be chosen on the register page
- [ ] The app starts with secrets coming only from User Secrets or Key Vault, and none in `appsettings.json`
- [ ] Requests through the **gateway** reach FarmerAPI, ProduceAPI and OrderAPI correctly

**M4**
- [ ] Choosing a vegetable shows the seven-day multi-market chart
- [ ] The advisor names a best market and a best selling window, with its reasons
- [ ] A produce with too little history shows *not enough data* and no forecast
- [ ] Changing the sample prices changes the recommendation
- [ ] With Redis stopped, advice still loads from SQL Server

**Security**
- [ ] More than 12 rapid login attempts returns **429**
- [ ] A locked user is signed out within about a minute
- [ ] Renaming a `.txt` file to `.jpg` and uploading it is rejected
- [ ] Registering an existing email gives a generic message
- [ ] After logout, the browser Back button does not show private pages

## 🗺️ Notes

- Price data is a **clearly labelled sample dataset**. Plug in AGMARKNET later, and never mix ₹/kg with ₹/quintal.
- *Net proceeds* = gross − recorded selling costs. It is **not** farm profit.
- Advisor output is **guidance from past prices**, not a promise of future prices.

<div align="center">

![wave](https://capsule-render.vercel.app/api?type=waving&color=2D4A2B&height=110&section=footer)

<sub>Built with purpose. Delivered with care. 🌾</sub>

</div>
