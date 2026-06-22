# GoPos.TopupExtention — Solution Overview

## Purpose

This solution implements a **Point-of-Sale top-up extension** for processing mobile airtime (prepaid phone credit) transactions in the Caribbean market (Trinidad). It is invoked by a host POS system via command-line arguments, guides a cashier through collecting a customer's phone number via a hardware PIN pad, and submits the top-up request to the GoAPI backend.

## Projects

| Project | Type | Framework | Role |
|---|---|---|---|
| `GoPos.TopupExtention` | WPF EXE | net8.0-windows | Transaction UI — the main executable |
| `GoPos.Data` | Class Library | net8.0 | SQLite data layer, ORM, security utilities |
| `GoPos.Settings` | WPF EXE | net8.0-windows | Settings/configuration UI (stub — early stage) |

## Architecture Overview

```
POS System (host)
    │
    │  CLI args: --sale {uid, amt, sku}
    ▼
GoPos.TopupExtention
    ├── App.xaml.cs          ← startup, DI host, device auth
    ├── MainWindow.xaml.cs   ← transaction UI, USB monitoring
    ├── ConnectedService/
    │   ├── GoApiService     ← REST calls to GoAPI backend
    │   ├── RestRequestClient← HTTP client (RestSharp)
    │   └── CredentialManager← JWT stored in Windows Credential Manager
    └── POS/TSL/
        ├── PinPad           ← singleton, USB device detection
        ├── V3P3             ← Castle Vega3000 PIN pad driver
        └── PP1000           ← PP1000 PIN pad driver

GoPos.Data
    ├── AppStorage           ← thread-safe SQLite singleton (legacy ORM)
    ├── DbConnectionFactory  ← modern connection factory (WAL mode, shared cache)
    ├── IAppStorageORM       ← abstract base class for ORM table definitions
    ├── Services/
    │   └── ConfigRepository ← key-value config CRUD (new pattern)
    └── Models/AppConfig     ← AppConfig model (Key, Value, LastModifiedUtc)

GoPos.Settings
    └── (stub — UI not yet implemented)
```

## Transaction Flow

1. POS system launches `GoPos.TopupExtention.exe` with `--sale {json}` or positional args (`uid amt sku`)
2. App reads `config.json` to resolve SKU → carrier name + IGL product ID
3. Device authenticates against GoAPI (`/api/v2/DesktopTerminal/RegisterDevice`); JWT stored in Windows Credential Manager
4. `MainWindow` displays carrier and amount; cashier clicks **Enter Phone**
5. PIN pad prompts customer to enter their phone number; result returned over serial/USB
6. Customer confirms phone number and amount on PIN pad display
7. App posts SMS top-up to GoAPI (`/api/v2/PinVoucherSale/SMS/TopUp`)
8. Result modal shows success (TransactionId) or failure (ResponseCode / ResponseMessage)

## Configuration

- `config.json` (auto-created in working directory):
  - `CastleNo` / `VerifoneNo`: USB VID/PID strings for PIN pad detection
  - `Country`: e.g. `"Trinidad"`
  - `ProductMap`: SKU → `{ CarrierName, IglPid }` mapping
- Logs: `./Logs/yyyy-MM-dd.txt` (Serilog, 30-day retention)

## Supported PIN Pad Devices

| Model | VID | PID | Driver class |
|---|---|---|---|
| Castle V3P3 (Vega3000) | 0CA6 | A050 | `V3P3` |
| PP1000 | 193A | 1000 | `PP1000` |

Device is auto-detected at startup; first match in the list is used.

## Key Dependencies

- `RestSharp` — HTTP client for GoAPI calls
- `CredentialManagement` — Windows Credential Store for JWT persistence
- `Serilog` — structured logging
- `Otp.NET` — TOTP code generation
- `System.IdentityModel.Tokens.Jwt` — JWT parsing
- `Microsoft.Extensions.Hosting` / `DI` — generic host + DI container
- `System.IO.Ports` / `System.Management` — serial port and USB management

## Known Issues & Technical Debt

| Severity | Location | Issue |
|---|---|---|
| **High** | `GoApiService.cs:27-31` | DEBUG/RELEASE API URLs are **swapped** — DEBUG hits production, Release hits staging |
| **High** | `GoApiService.cs:113` | Null-check uses `\|\|` instead of `&&`: `if (token != null \|\| token.Length >= 1)` will NullReferenceException when token is null |
| **High** | `GoPos.Data` csproj | ORM classes (`MerchantSettings`, `UserSession`, etc.) reference `System.Data.SQLite` and `log4net`; neither is in the `.csproj` — likely a build failure |
| **Medium** | `ToptService.cs:10` | TOTP secret key is hardcoded in source |
| **Medium** | `AppStorage.cs:237` | `RawQuery` leaks `SqliteCommand` — not disposed |
| **Medium** | `GoPos.Data` | Two competing SQLite drivers: `System.Data.SQLite` (legacy ORM) vs `Microsoft.Data.Sqlite` (new `AppStorage`/`DbConnectionFactory`) |
| **Medium** | `GoPos.Data` | Most ORM files use `EzStorageORM` namespace — appears copied from an older library; namespace mismatch with `GoPos.Data` |
| **Medium** | `Denoms.cs:252` | Known bug comment: "Has bug, TODO: fix duplication issues" in `SyncWithServer` |
| **Medium** | `Denoms.cs:40` | Uses `ConfigurationManager.AppSettings` — not supported in .NET 8 without extra shim |
| **Low** | `RestRequestClient.cs:8` | Constructor ignores the DI-injected `IRestClient`; creates its own `RestClient` internally |
| **Low** | `GoApiService.cs` | `SendLog` and `CheckForUpdate` throw `NotImplementedException` |
| **Low** | `MainWindow.xaml.cs` | `ConfirmButton_OnClick` and `PhoneTextBox_TextChanged` are empty stubs |
| **Low** | `App.xaml.cs:216` | `PopulateArgsOld` is `[Obsolete]` but still present in code |

## Build & Publish

- Target: `win-x64`, single-file publish, not self-contained (requires .NET 8 runtime on host)
- Version: `1.0.1`
- Icon: `Assets/go.ico`
- Bundled SQL scripts: `digictsldtu.sql`, `exittsldtu.sql`, `bmotsldtu.sql` (copied to output)
- Batch scripts: `GoPosAddon-Desktop.bat`, `Installation.bat` (copied to output)