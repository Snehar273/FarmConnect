# FarmConnect Web APIs
| API | Port | Database | Owns |
|---|---|---|---|
| FarmConnect.FarmerAPI | 5101 | FarmConnectFarmerDb | Identity, login/JWT, farmer & buyer profiles |
| FarmConnect.ProduceAPI | 5102 | FarmConnectProduceDb | Produce, listings, stock, bids |
| FarmConnect.OrderAPI | 5103 | FarmConnectOrderDb | Orders, logistics, outbox |

Setup: `scripts\set-secrets.ps1` -> `scripts\add-migrations.ps1` -> `scripts\run-all.ps1`.
Postman: import `docs\postman\FarmConnect-API-Collection.json` and `FarmConnect-Local.postman_environment.json`.
