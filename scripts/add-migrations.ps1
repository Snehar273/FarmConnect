# Run ONCE from the repo root, after set-secrets.ps1:  .\scripts\add-migrations.ps1
$env:ASPNETCORE_ENVIRONMENT = "Development"
foreach ($n in "FarmConnect.FarmerAPI", "FarmConnect.ProduceAPI", "FarmConnect.OrderAPI") {
    dotnet ef migrations add InitialCreate -p $n -s $n
    if ($LASTEXITCODE -ne 0) { Write-Host "Migration failed for $n" -ForegroundColor Red; exit 1 }
}
Write-Host "Migrations created. They are applied automatically the first time each API starts."
