# # Starts the three APIs, each in its own PowerShell window:  .\scripts\run-all.ps1
# $root = Split-Path $PSScriptRoot -Parent
# foreach ($n in "FarmConnect.FarmerAPI", "FarmConnect.ProduceAPI", "FarmConnect.OrderAPI") {
#     Start-Process powershell -ArgumentList "-NoExit", "-Command", "`$host.UI.RawUI.WindowTitle='$n'; cd '$root\$n'; dotnet run"
# }
# Write-Host "Farmer  : http://localhost:5101/swagger"
# Write-Host "Produce : http://localhost:5102/swagger"
# Write-Host "Order   : http://localhost:5103/swagger"



# FarmConnect - Start all three APIs

$root = Split-Path $PSScriptRoot -Parent

$apis = @(
    @{ Name = "FarmConnect.FarmerAPI"; Port = 5101 },
    @{ Name = "FarmConnect.ProduceAPI"; Port = 5102 },
    @{ Name = "FarmConnect.OrderAPI"; Port = 5103 }
)

foreach ($api in $apis) {
    $projectPath = Join-Path $root $api.Name

    Start-Process powershell -ArgumentList @(
        "-NoExit",
        "-Command",
        "`$host.UI.RawUI.WindowTitle='$($api.Name)'; Set-Location '$projectPath'; dotnet run"
    )
}

Write-Host ""
Write-Host "FarmConnect APIs are being started..."
Write-Host "Farmer API : http://localhost:5101"
Write-Host "Produce API: http://localhost:5102"
Write-Host "Order API  : http://localhost:5103"
Write-Host ""
Write-Host "Wait for all three API terminals to show 'Application started'."