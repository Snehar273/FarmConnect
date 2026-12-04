# Run ONCE from the repo root:  .\scripts\set-secrets.ps1
# Stores connection strings, the JWT signing key and the internal service key in .NET User Secrets
# (outside the repo, never committed). All three APIs get the SAME Jwt:Key so one token works everywhere.
param([string]$SqlPassword = "FarmConnect#2026")

$root = Split-Path $PSScriptRoot -Parent
function New-Secret([int]$bytes) {
    $b = New-Object byte[] $bytes
    [System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b)
    [Convert]::ToBase64String($b)
}
$jwtKey = New-Secret 48
$apiKey = New-Secret 32

$apis = [ordered]@{
    "FarmConnect.FarmerAPI"  = "FarmConnectFarmerDb"
    "FarmConnect.ProduceAPI" = "FarmConnectProduceDb"
    "FarmConnect.OrderAPI"   = "FarmConnectOrderDb"
}
foreach ($name in $apis.Keys) {
    $proj = Join-Path $root "$name\$name.csproj"
    $db = $apis[$name]
    $conn = "Server=localhost,1433;Database=$db;User Id=sa;Password=$SqlPassword;TrustServerCertificate=True;MultipleActiveResultSets=true"
    dotnet user-secrets set "ConnectionStrings:Default" $conn --project $proj | Out-Null
    dotnet user-secrets set "Jwt:Key" $jwtKey --project $proj | Out-Null
    if ($name -ne "FarmConnect.FarmerAPI") { dotnet user-secrets set "Internal:ApiKey" $apiKey --project $proj | Out-Null }
    Write-Host "Secrets saved for $name  (database: $db)"
}
Write-Host "Done."
