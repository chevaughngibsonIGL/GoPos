# GoPos TopupExtention — Developer Reference

This document explains how the application works end-to-end. It is intended for developers who are new to the codebase and need to understand architecture, data flow, and how the components relate. Keep this file up to date whenever behaviour changes.

---

## Solution Overview

The solution contains five projects. Two are executable WPF applications; three are shared libraries.

```
GoPos.TopupExtention.sln
├── GoPos.TopupExtention   — Transaction app launched by the POS system (WPF, net8.0-windows)
├── GoPos.Settings         — Configuration app run standalone by administrators (WPF, net8.0-windows)
├── GoPos.Data             — SQLite data layer, shared by both apps (net8.0-windows)
├── GoPos.Networking       — HTTP/API client, shared by both apps (net8.0-windows)
└── GoPos.Logger           — Centralised Serilog wrapper, shared by both apps (net8.0)
```

The two applications run as separate processes and communicate indirectly: `GoPos.Settings` writes configuration to a shared SQLite database and Windows Credential Manager; `GoPos.TopupExtention` reads from those stores at startup.

---

## GoPos.TopupExtention

### Purpose

This is the cashier-facing transaction window. The POS system launches it as a subprocess when a cashier scans a top-up product barcode. It handles PIN pad interaction, collects the customer phone number, sends the top-up request to the GoPos API, and reports the result.

### How it is launched

The POS passes transaction parameters on the command line in one of two formats:

```
GoPos.TopupExtention.exe --sale {"uid":"CLERKID","amt":"50.00","sku":"BARCODE"}
GoPos.TopupExtention.exe CLERKID 50.00 BARCODE           ← legacy positional format
```

`App.xaml.cs → PopulateArgs()` normalises both formats into a `TopUpArgs` object (`uid`, `amt`, `sku`).

### Startup sequence

`App.cs → OnStartup()` runs in this order:

1. `GoLogger.Initialize("GoPos.TopupAddon")` — sets up the Serilog pipeline. Starts at Fatal level (logging off).
2. `InitializeLoggingFromStorage()` — opens the shared SQLite database and reads `LogEnabled`/`LogLevel` keys (written by GoPos.Settings DeveloperView). If logging is enabled, calls `GoLogger.Enable(level)` before any business logic runs. On startup failure (DB not found) logging stays off silently.
3. `GoLogger.WatchForChanges()` — starts a `FileSystemWatcher` on the JSON log-config file. If a developer changes the level in GoPos.Settings while TopupExtention is running, the change propagates immediately via `LevelSwitch`.
4. `ConfigureHost()` — builds a `Microsoft.Extensions.Hosting` DI container. Services registered:
   - `IConfigRepository → ConfigRepository` (GoPos.Data — shared SQLite store, same DB as GoPos.Settings)
   - `GoNetworkingOptions` — reads `Country`, `ApiBaseUrl`, and `HttpTimeoutSeconds` from the shared SQLite `AppConfig` table; defaults to 120 s and production URL.
   - `ICredentialManager → CredentialManagerService` (GoPos.Networking — Windows Credential Store wrapper)
   - `IGoHttpClient → GoHttpClient` (GoPos.Networking — RestSharp wrapper)
   - `IGoApiService → GoPos.Networking.GoApi.GoApiService`
   - `MainWindow`, `TopUpArgs`
5. `AuthenticateDevice()` — calls `credentialManager.GetClaims()`. If claims are null or the JWT is expired, calls `apiService.AuthorizeDevice()` which POSTs to `/api/v2/DesktopTerminal/RegisterDevice`. Returns `ApiResult<RegistrationResponse>`. A valid JWT is required before the main window opens.
6. `MainWindow` is resolved from DI and shown.

**First-run requirement:** GoPos.TopupExtention has no fallback data. The `PluConfig` table must be populated by running Retrieve Details in GoPos.Settings before the extension can process any transactions. If `PluConfig` is empty, the extension shuts down immediately with an error when any SKU lookup fails.

If a PIN pad is not found during DI resolution, a `DeviceNotFoundException` is thrown, a message is shown, and the application shuts down.

### Product lookup (SQLite PluConfig)

`MainWindow → PopulateFieldsFromCliInput()` reads the SKU from `TopUpArgs.sku` and looks it up in the `PluConfig` SQLite table:

```csharp
var pluConfig = new GoPos.Data.PluConfig();
pluConfig.LoadSettings();
var match = pluConfig.ConfigData.FirstOrDefault(
    p => string.Equals(p.PluCode, sku, StringComparison.OrdinalIgnoreCase));
```

`match.CarrierName` is displayed in the UI. `match.ProductType` (the GoAPI IGL product identifier) is passed in the transaction request. If the SKU is not found the application shuts down immediately with an error.

**PluConfig column naming invariant:** The `ProductType` column holds the IGL product ID (e.g. `"1223"`). All raw SQL statements in the codebase reference this column as `"ProductType"`. The ORM constant `C_IGLProductId` and the `PluConfigProperties.IGLProductId` property are aliases — `LoadSettings()` reads from `"ProductType"` and populates all three (`ProductType`, `IGLProductId`, `ProductName`) for backward compatibility. Do not rename this column.

**API mapping:** The Setup API returns `productName` as the PLU barcode (e.g. `"0000000009232"`) and `productId` as the IGL product ID (e.g. `1223`). `NetworkingView.PopulateFromSetupResponse` maps `productName → PluCode` and `productId → ProductType`. This is correct — do not change it.

### Transaction flow

```
Cashier clicks "Enter Phone Number"
    → PinPadWorker (BackgroundWorker, off UI thread)
        → AppRoutines.GetUsersPhoneNumber()
            → opens serial COM port to PIN pad
            → PIN pad prompts customer to enter phone number
            → customer enters number on PIN pad keypad
            → phone number string returned
        → AppRoutines.GetUserPhoneConfirmation()
            → PIN pad shows: "Phone: XXXXXXXXXX  Amount: $50.00  Confirm?"
            → customer presses OK or Cancel
            → returns bool
    → PinPadWorker_RunWorkerCompleted (back on UI thread)
        → if confirmed: shows phone number, reveals "Top Up" button
        → if cancelled: clears phone, shows error

Cashier clicks "Top Up"
    → TopUpWorker (BackgroundWorker, off UI thread)
        → GoApiService.SendTopUp(SMSTopupRequest)
            → loads JWT from Credential Manager
            → if JWT null: calls AuthorizeDevice() to get a new one
            → reads TerminalId, ClerkId, MerchantCode from JWT claims
            → reads DeviceToken from Credential Manager (GoPos_DeviceToken)
            → POST /api/v2/PinVoucherSale/SMS/TopUp
              Headers: X-Authorization: Bearer <jwt>
                       X-Device-Token: <device_token>
    → TopUpWorker_RunWorkerCompleted (back on UI thread)
        → ResponseCode "00" = success: shows transaction ID, closes on dismiss
        → anything else = failure: shows error code and message
```

### PIN pad integration

The application supports two hardware devices, resolved in priority order:

| Device | Class | VID | PID |
|---|---|---|---|
| Castle Vega 3000 | `V3P3` | 0CA6 | A050 |
| Verifone P1000 | `PP1000` | 193A | 1000 |

`POS.TSL.PinPad` is a singleton (`GetInstance()`). On construction it calls `checkDeviceListForActiveDevice()` which iterates the device list and uses `USBClassLibrary.USBClass.GetUSBDevice()` to find the first connected device.

Communication uses the EzTopup ECR serial protocol over a COM port. The port number is discovered from the USB device properties and auto-configured on first connection. Port settings (baud rate, data bits, parity, stop bits) are cached in `%COMMONAPPDATA%\[Company]\[Product]\config.dat` (binary serialised `ConfigObject`) to avoid re-probing on every run.

`AppRoutines.SyncComPort()` is called whenever a device is attached or detached. If the COM port has changed it runs `AutoConfigurePinPad()` which opens the port, tests communication with the device, and saves the new settings.

USB hot-plug is detected via Win32 `WM_DEVICECHANGE` messages. `MainWindow` hooks `WndProc` through `HwndSource` and delegates to `USBClass.ProcessWindowsMessage()`.

### Networking in GoPos.TopupExtention

`GoPos.TopupExtention` uses `GoPos.Networking.GoApi.GoApiService` exclusively. The legacy `ConnectedService/GoApi/GoApiService.cs` is retained as dead code (not registered in DI) for reference but is not called. All API calls go through the shared `GoPos.Networking` library.

`TopUpWorker_RunWorkerCompleted` receives `ApiResult<VoucherTopDto>` — unwrap `.Success` and `.Data` before reading response fields. ResponseCode `"00"` = success.

---

## GoPos.Settings

### Purpose

A standalone WPF administration tool. Administrators use it to configure the device for the first time, manage store settings, and diagnose issues. It is not launched by the POS.

### Navigation

The left sidebar has radio-button nav items. Each maps to a `UserControl`:

| Nav item | View | Class |
|---|---|---|
| Device Config | `DeviceConfigView` | Store, merchant, PIN pad, min/max settings |
| Networking | `NetworkingView` | Device token entry and initial API setup |
| Users | `UserView` | User session management |
| Products & Carriers | `ProductCarrierView` | Read-only for regular users; full CRUD in developer mode |
| Developer *(hidden)* | `DeveloperView` | System info, network logs, PIN pad device list |

### First-run detection

`MainWindow.IsFirstRun()` checks whether `MerchantSettings.MerchantID` is empty. If it is, the app navigates directly to the Networking page on startup so the administrator knows where to begin.

### Developer mode

Clicking the version label 5 times within 5 seconds triggers a PIN overlay (`PinOverlay`). The correct PIN is `5678` (constant `DeveloperPin` in `MainWindow.xaml.cs`). On success:

- The Developer nav item becomes visible.
- A "DEVELOPER MODE" indicator badge appears in the sidebar.
- `DeveloperView` is constructed (lazily — not built until first unlock).
- `ProductCarrierView.SetDeveloperMode(true)` is called whenever the Products page is navigated to, enabling add/delete controls.

Locking (via the "Lock & Exit" button in `DeveloperView`) reverses all of the above.

### Networking page and initial setup

The first action for any new installation. The administrator:

1. Enters the **device token** provided by the GoPos server administrator.
2. Clicks **Retrieve Details**.

`NetworkingView.RetrieveDetails_Click()` calls `GoApiService.RetrieveSetup(token)` (from `GoPos.Networking`). On success, `PopulateFromSetupResponse()` writes to the database:

- `MerchantSettings` — merchant ID, terminal ID, terminal name, terminal password (DPAPI-encrypted). Read-only in all UI after this.
- `StoreConfig` — branch ID, branch name, first available lane, device token (DPAPI-encrypted as `ApiKey`).
- `AppConfig["AvailableLanes"]` — comma-separated lane list for the lane selector.
- `AppConfig["AvailableLanes"]` — comma-separated lane list.
- `Carriers` table — replaced entirely from the server response.
- `PluConfig` table — replaced entirely; maps carrier/product to IGL PID.

The JWT returned in the response is stored silently in Windows Credential Manager (`GoPos_JWT`) and is never shown in any UI. The device token is stored in Credential Manager under `GoPos_DeviceToken` so `GoPos.TopupExtention` can include it in transaction headers.

The show/hide button on the device token field works by overlaying a read-only `TextBox` on top of the `PasswordBox` and toggling their `Visibility`. A `PasswordChanged` event keeps the internal `_clearToken` field in sync as the administrator types.

### Device Config page

| Section | What it does |
|---|---|
| Merchant Settings | Populated from the server on setup. All fields are `IsReadOnly`. Terminal password can be revealed with Show/Hide but not changed. |
| Store Settings | Lane number, PIN pad timeout (seconds), confirm prompt toggle, min/max transaction amounts. Saved to `StoreConfig` and `AppConfig`. |
| PIN Pad Device | Dropdown of configured device types. Selected device name saved to `AppConfig["SelectedPinPad"]`; developer adds/removes device types in Developer Mode. |

### Developer view — tabs

**System Config tab** — Shows the SQLite database path, application directory, .NET runtime version, log file path. Lets the developer toggle Serilog logging on/off and choose level (Verbose → Error). Also shows/edits the raw `AppConfig` key-value table.

**Network Logs tab** — Shows error log entries from `GoPos.Data.ErrorLog`. Entries are DPAPI-encrypted per line in daily rolling files at `%COMMONAPPDATA%\GoPos\TopupAddon\ErrorLogs\errors-yyyy-MM-dd.log`. Provides Refresh, Export CSV, and Clear All.

**PIN Pad Devices tab** — Full CRUD for the `PinPadDevices` JSON list stored in `AppConfig`. Each entry has a name and a USB VID/PID string (e.g. `USB\VID_0CA6&PID_A050`). The Device Config page shows only the selector.

---

## GoPos.Data

### Database location

Both `GoPos.TopupExtention` and `GoPos.Settings` share the same SQLite database:

```
C:\ProgramData\Interlinc\GoPos\AppStorage.db
```

This path is resolved by `AppStorage.ResolveDefaultDbPath()` using `Environment.SpecialFolder.CommonApplicationData` + `"Interlinc"` + `"GoPos"`. Neither application overrides the path — both call `AppStorage.Configure()` with no `dbPath` argument and receive the default. Do not pass an explicit path at startup unless you are writing a test harness.

### AppStorage

`AppStorage` is a thread-safe singleton that owns a single `SqliteConnection` in WAL mode. Call `AppStorage.Configure(dbPath, loggerFactory)` once before accessing `AppStorage.Instance`. Schema is bootstrapped in the constructor by calling `Init()` on each ORM class.

All ORM classes inherit from `IAppStorageORM` and implement `TableName()`, `Fields()`, `SaveSettings()`, and `LoadSettings()`.

### Tables

| Table[config.dat](../../../../../../ProgramData/GoPos.TopupExtention/GoPos.TopupExtention/config.dat) | Purpose |
|---|---|
| `MerchantSettings` | Terminal identity: MerchantID, TerminalID, TerminalName, TerminalPassword (DPAPI) |
| `StoreConfig` | Branch, lane, PIN pad timeout, confirm prompt flag, ApiKey (DPAPI) |
| `Carriers` | CarrierID (UNIQUE), CarrierName — populated from API on setup |
| `PluConfig` | PLU barcode → CarrierID, CarrierName, MerchantID, Amount, ProductType (IGL PID) |
| `Denoms` | Denomination values referencing Carriers via FK on CarrierID (UNIQUE index required) |
| `AppConfig` | Generic key-value store (`Key`, `Value`, `LastModifiedUtc`) |
| `MerchantPrinterSettings` | Receipt printer configuration |
| `PrinterConfig` | Printer driver details |
| `UserSession` | Active user session tracking |

### DPAPI encryption

`GoPos.Data.DataSecurity` wraps `System.Security.Cryptography.ProtectedData` with `LocalMachine` scope and a fixed entropy byte array. Any field stored encrypted in the database is hex-encoded ciphertext. `DataSecurity.ProtectData()` / `UnprotectData()` are called in `SaveSettings()` / `LoadSettings()` of the relevant ORM classes.

Fields encrypted at rest: `StoreConfig.ApiKey`, `MerchantSettings.TerminalPassword`.

### Error logs

`GoPos.Data.ErrorLog` is a static utility class (not a DB table). Each log entry is serialised to JSON, DPAPI-encrypted, then appended as a hex line to a daily file:

```
C:\ProgramData\GoPos\TopupAddon\ErrorLogs\errors-yyyy-MM-dd.log
```

`ErrorLog.Write(errorType, message)` is called from:
- `GoPos.Settings.App` — via `DispatcherUnhandledException` for all unhandled exceptions.
- `NetworkingView` — on API failures during setup.

`ErrorLog.GetAll(days)` decrypts and sorts entries for display in the Developer view.

---

## GoPos.Networking

### GoNetworkingOptions

Runtime configuration object:

| Property | Default | Source |
|---|---|---|
| `BaseUrl` | `https://goapi.interlincgroup.com/` (prod) / staging in DEBUG | `AppConfig["ApiBaseUrl"]` in Settings |
| `Country` | `"Trinidad"` | Static |
| `HttpTimeout` | 2 minutes | `AppConfig["HttpTimeoutSeconds"]` in Settings |
| `DeviceToken` | empty | Set by callers if needed |

### IGoApiService / GoApiService (Networking version)

Used by `GoPos.Settings` only. Registered manually (not via DI) in `NetworkingView.CreateApiService()`.

| Method | Endpoint | Purpose |
|---|---|---|
| `RetrieveSetup(token)` | POST `/api/v2/DesktopTerminal/Setup` | Initial device setup, returns merchant/carrier/product data and JWT |
| `SendTopUp(request)` | POST `/api/v2/PinVoucherSale/SMS/TopUp` | Send a top-up transaction |
| `AuthorizeDevice()` | POST `/api/v2/DesktopTerminal/RegisterDevice` | Re-register device and get new JWT |
| `SendLog(model)` | POST `/api/v2/DesktopTerminal/Log` | Send a log entry to the server |
| `CheckForUpdate(name)` | GET `/api/v2/DesktopTerminal/CheckForUpdate` | Check for application updates |

### Authentication headers

Every call to `SendTopUp` includes:

```
X-Authorization: Bearer <jwt>
X-Device-Token: <device_token>
```

The JWT is loaded from Windows Credential Manager (`GoPos_JWT`). If it is null, `AuthorizeDevice()` is called automatically before retrying. The device token is loaded from Credential Manager (`GoPos_DeviceToken`), where it was stored during `RetrieveSetup`.

### Windows Credential Manager storage

| Target name | Content |
|---|---|
| `GoPos_JWT` | JSON Web Token — never shown in UI |
| `GoPos_DeviceToken` | Device token entered by administrator during setup |

Both are stored with `PersistanceType.LocalComputer` so they survive reboots but are scoped to the machine.

### IGoHttpClient / GoHttpClient

Thin RestSharp wrapper. `PostAsync<T>` serialises the body to JSON, applies the supplied headers, and deserialises the response. Timeout is applied via `GoNetworkingOptions.HttpTimeout`.

### ApiResult<T>

All service method return types. Either `ApiResult<T>.Ok(data)` or `ApiResult<T>.Fail(errorMessage)`. Callers check `.Success` before reading `.Data`.

---

## GoPos.Logger

### GoLogger (static)

Shared by both executable apps. Controls a Serilog `LoggingLevelSwitch` so the level can change at runtime without rebuilding the pipeline.

**Log files**: `%COMMONAPPDATA%\GoPos\TopupAddon\Logs\<AppName>-.log` (daily rolling, 7-day retention).

**Config file**: `%COMMONAPPDATA%\GoPos\TopupAddon\log-config.json`
```json
{ "enabled": true, "level": "Debug" }
```

### Cross-process level sync

`GoPos.Settings` calls `GoLogger.Enable(level)` or `GoLogger.Disable()`. Both methods:
1. Update the in-process `LevelSwitch.MinimumLevel` immediately.
2. Write the new state to `log-config.json`.

`GoPos.TopupExtention` calls `GoLogger.WatchForChanges()` at startup. This sets up a `FileSystemWatcher` on `log-config.json`. When Settings writes the file, the watcher fires, reads the new config, and updates TopupExtention's own `LevelSwitch` — no restart required.

### Default state

Logging is OFF by default (`LevelSwitch.MinimumLevel = Fatal`). Nothing is written to disk during normal operation. Developer Mode in `GoPos.Settings` enables it.

---

## Authentication and security model

```
First run (GoPos.Settings):
  Administrator enters device token
      → POST /Setup with token
          ← JWT + merchant data + products
      JWT saved to Windows Credential Manager (GoPos_JWT)
      Device token saved to Credential Manager (GoPos_DeviceToken)
      Merchant/carrier/product data written to SQLite

Every subsequent run (GoPos.TopupExtention):
  Load JWT from Credential Manager
  If expired → POST /RegisterDevice → new JWT stored
  Transaction → POST /SMS/TopUp with Bearer JWT + X-Device-Token
```

Key security rules:
- The JWT is **never** displayed in any UI. It is written to Credential Manager inside `GoApiService.RetrieveSetup()` before control returns to the caller.
- The device token is stored in Credential Manager, not in a config file.
- Sensitive database fields (ApiKey, TerminalPassword) are DPAPI-encrypted with `LocalMachine` scope so they cannot be decrypted on a different machine.
- `config.json` in GoPos.TopupExtention is read-only at runtime and contains no secrets.

---

## Key configuration stores and where each app reads them

| Data | Stored in | Written by | Read by |
|---|---|---|---|
| JWT | Windows Credential Manager `GoPos_JWT` | GoPos.Settings (via API response) | GoPos.TopupExtention |
| Device token | Windows Credential Manager `GoPos_DeviceToken` | GoPos.Settings (via API response) | GoPos.TopupExtention |
| Merchant ID / Terminal ID / Terminal password | SQLite `MerchantSettings` | GoPos.Settings | GoPos.TopupExtention (legacy via AppRoutines) |
| Branch / lane / PIN pad timeout | SQLite `StoreConfig` | GoPos.Settings | GoPos.TopupExtention (legacy via AppRoutines) |
| Carriers and products | SQLite `Carriers` + `PluConfig` | GoPos.Settings (via Retrieve Details) | GoPos.TopupExtention (SKU lookup), GoPos.Settings (Products view) |
| Available lanes | `AppConfig["AvailableLanes"]` | GoPos.Settings | GoPos.Settings (lane dropdown) |
| Min/max transaction amounts | `AppConfig["MinAmount"]` / `["MaxAmount"]` | GoPos.Settings | Available for enforcement in TopupExtention |
| PIN pad device list | `AppConfig["PinPadDevices"]` (JSON) | GoPos.Settings Developer Mode | GoPos.Settings Device Config |
| Selected PIN pad | `AppConfig["SelectedPinPad"]` | GoPos.Settings Device Config | GoPos.TopupExtention (via PinPadStore) |
| Product map | SQLite `PluConfig` (`PluCode`, `ProductType`) | GoPos.Settings (Retrieve Details) | GoPos.TopupExtention `MainWindow` |
| Log level | `%COMMONAPPDATA%\...\log-config.json` | GoPos.Settings Developer Mode | Both apps at startup; TopupExtention via FileSystemWatcher |
| PIN pad serial config | `%COMMONAPPDATA%\...\config.dat` | GoPos.TopupExtention (auto-detect) | GoPos.TopupExtention `AppRoutines` |

---

## Adding a new setting

1. Decide if it is ephemeral (use `AppConfig` key-value) or structured (add a column to the appropriate ORM class and update `Fields()` in `GoPos.Data`).
2. If adding a DB column: add a `CREATE TABLE IF NOT EXISTS` idempotent migration in `AppStorage` so existing installations are not broken.
3. Expose in `GoPos.Settings` UI — bind to the ORM load/save methods.
4. Read in `GoPos.TopupExtention` from the same ORM class (note: TopupExtention does not reference GoPos.Data — if a new dependency is needed, add a project reference).

## Adding a new API endpoint

1. Add a method to `IGoApiService` in `GoPos.Networking`.
2. Implement in `GoPos.Networking.GoApi.GoApiService` using the existing `_http.PostAsync<T>` pattern with the standard header dictionary.
3. Return `ApiResult<T>`; call sites in both `GoPos.Settings` and `GoPos.TopupExtention` unwrap `.Success` and `.Data` before use.
4. No changes needed in `ConnectedService` — it is not used.

---

## Building a distributable package

Two files at the solution root handle build and installation:

| File | Purpose |
|---|---|
| `Build-Package.ps1` | Publishes both apps and assembles the `dist/package/` folder |
| `GoPos-Install.bat` | Combined installer — run as Administrator on the target machine |

### Running the build

```powershell
# From the solution root (default: Release config, dist\ output)
.\Build-Package.ps1

# Custom config or output directory
.\Build-Package.ps1 -Configuration Debug -OutputDir my-dist
```

**Requirements:** .NET 8 SDK must be installed on the build machine.

### Package structure produced

```
dist\package\
  GoPos.TopupExtention\    ← single-file exe + config.json + assets\
  GoPos.Settings\          ← single-file exe
  storeman\                ← SQL files + GoPosAddon-Desktop.bat
  GoPos-Install.bat        ← combined installer
```

Both apps are published as **framework-dependent single-file** (`win-x64`). The target machine must have the **.NET 8 Desktop Runtime** installed; the apps will not run without it.

### Installation on a target machine

1. Copy the entire `dist\package\` folder to the target machine.
2. Right-click `GoPos-Install.bat` → **Run as administrator**.
3. Follow the prompts. Installed locations:
   - `GoPos.TopupExtention` → `C:\Interlinc\GoPos.Topup\`
   - `GoPos.Settings`       → `C:\Interlinc\GoPos.Settings\`
   - SQL files + launcher   → `C:\storeman\Office\`
4. After installation, run `GoPos.Settings.exe` as Administrator to configure the device before first use.

### Publish flags

Both projects are published with these flags (passed on the `dotnet publish` command line, not embedded in the csproj):

```
-r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=none -p:DebugSymbols=false
```

`GoPos.TopupExtention.csproj` also declares `<RuntimeIdentifier>win-x64</RuntimeIdentifier>` and `<PublishSingleFile>true</PublishSingleFile>` at the project level; the script flags are redundant for that project but harmless.

---

## CI/CD pipeline (`azure-pipelines.yml`)

The pipeline file lives at the solution root. It produces GitHub Releases and notifies the GoAPI's `PublishUpdate` endpoint so connected clients detect the new version.

### Triggers and stages

| Event | Stage | What it does |
|---|---|---|
| Push to `Development` branch | `BuildDev` | Builds both apps, creates a GitHub **pre-release**, calls dev `PublishUpdate` |
| Push tag `topup/v*` | `ReleaseTopup` | Builds TopupExtention only, creates a GitHub **release**, calls prod `PublishUpdate` |
| Push tag `settings/v*` | `ReleaseSettings` | Builds GoPos.Settings only, creates a GitHub **release**, calls prod `PublishUpdate` |

### Creating a release

**GoPos.TopupExtention**
```powershell
# Optionally bump <Version> in GoPos.TopupExtention\GoPos.TopupExtention.csproj first
git tag topup/v1.2.3
git push origin topup/v1.2.3
```

**GoPos.Settings**
```powershell
# Optionally bump <Version> in GoPos.Settings\GoPos.Settings.csproj first
git tag settings/v1.0.5
git push origin settings/v1.0.5
```

The tag name becomes the release version. The pipeline strips the prefix (`topup/v` or `settings/v`) and passes the number to both the GitHub Release title and the `PublishUpdate` API call.

### Azure DevOps prerequisites (one-time)

| Item | Name |
|---|---|
| Service connection | `GitHub-Connection` (GitHub OAuth/PAT with repo + release write) |
| Variable group | `GoPos-Dev` |
| Variable group | `GoPos-Prod` |
| Environment | `GoPos-Development` (no approval) |
| Environment | `GoPos-Production` (add Approvals check with required reviewers) |

Both variable groups use the same keys:

| Key | Secret? | Description |
|---|---|---|
| `API_BASE_URL` | No | e.g. `https://api-dev.example.com` |
| `OAUTH_TOKEN_URL` | No | OAuth token endpoint |
| `OAUTH_CLIENT_ID` | No | Client ID of the CI/CD app registration |
| `OAUTH_CLIENT_SECRET` | **Yes** | Client secret |
| `OAUTH_SCOPE` | No | e.g. `api://<api-app-id>/.default` |

### What the pipeline sends to `PublishUpdate`

```
POST {API_BASE_URL}/api/updates/PublishUpdate
Authorization: Bearer <oauth token>
Content-Type: application/json

{ "version": "1.2.3", "downloadUrl": "https://github.com/.../GoPos.TopupExtention-1.2.3.zip" }
```

> **Dependency:** `PublishUpdate` currently has a TODO to persist the version record. Until the server-side implementation is complete, `CheckForUpdate` always returns no update and the auto-update flow is silently skipped.

---

## Auto-update system

### Files involved

| File | Status | Role |
|---|---|---|
| `GoPos.TopupExtention/Services/UpdateService.cs` | **New** | Orchestrates check, download, and apply |
| `GoPos.TopupExtention/App.xaml.cs` | Modified | Registers `UpdateService` in DI; fires background check after auth |
| `GoPos.TopupExtention/MainWindow.xaml.cs` | Modified | Prompts user to apply update after a successful transaction |
| `GoPos.Settings/GoPos.Settings.csproj` | Modified | Added `<Version>1.0.0</Version>` (was missing) |

### End-to-end flow

```
App startup
  └─ AuthenticateDevice() succeeds
      └─ Task.Run(UpdateService.CheckAndDownloadAsync)    ← background, never blocks startup
          ├─ GET /api/v2/DesktopTerminal/CheckForUpdate?application=TopupExtention
          ├─ Compare server version with Assembly.GetName().Version (set by <Version> in csproj)
          ├─ If server is newer:
          │   ├─ Download ZIP to %TEMP%\GoPos.TopupExtention-update.zip
          │   ├─ Extract to %TEMP%\GoPos.TopupExtention-update\
          │   └─ Set IsUpdateReady = true, PendingVersion = "x.y.z"
          └─ If already current or error: log and return silently

User completes transaction → clicks Close (success result)
  └─ MainWindow.CloseResultModal_Click
      ├─ IsUpdateReady == false  →  Application.Shutdown()
      └─ IsUpdateReady == true
          ├─ MessageBox: "GoPos vX.Y.Z is ready to install. Apply update and close?"
          ├─ Yes → UpdateService.ApplyAndExit()
          │         ├─ Write %TEMP%\gopos-apply-update.ps1:
          │         │     Start-Sleep 2
          │         │     Copy-Item staging\* → install dir (overwrites exe)
          │         │     Remove-Item staging
          │         ├─ Start powershell.exe -Verb runas  (one UAC prompt)
          │         └─ Application.Shutdown()
          └─ No  →  Application.Shutdown()   (update retried on next launch)
```

### Version comparison

`UpdateService` normalises both the installed version and the server version to three parts (`Major.Minor.Patch`) using `System.Version` before comparing. A server version `"1.2.3"` is considered newer than an installed `"1.2.3.0"` only if the numeric value is strictly greater.

The installed version is read from `Assembly.GetExecutingAssembly().GetName().Version`, which is populated from `<AssemblyVersion>` in the csproj. The pipeline patches this field from the git tag (e.g. `topup/v1.2.3` → `<Version>1.2.3</Version>`) before publishing, so the binary always reports the correct release number.

### Key temp paths

| Path | Purpose |
|---|---|
| `%TEMP%\GoPos.TopupExtention-update.zip` | Downloaded archive (deleted after extraction) |
| `%TEMP%\GoPos.TopupExtention-update\` | Staged (extracted) release files |
| `%TEMP%\gopos-apply-update.ps1` | Generated copy script — runs elevated |
| `<directory of running exe>` | Destination overwritten by the script |
