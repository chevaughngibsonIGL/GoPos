# GoPos.TopupExtention — Project Overview

## Purpose

WPF desktop application that acts as a **POS add-on** for processing mobile airtime top-ups. The host POS system launches this app with transaction parameters; the app guides the cashier through collecting the customer's phone number via a hardware PIN pad and submits the top-up to the GoAPI backend.

## Framework & Build

- Target: `net8.0-windows`, WPF
- Runtime: `win-x64`, single-file publish, **not** self-contained (requires .NET 8 runtime)
- Version: `1.0.1`

## Startup & Lifecycle (App.xaml.cs)

1. `ConfigureLogger()` — Serilog to console + rolling daily file in `./Logs/`
2. `ConfigureHost()` — builds `Microsoft.Extensions.Hosting.IHost` with DI registrations
3. `SetupGlobalExceptionCatchers()` — `DispatcherUnhandledException` handler shuts down cleanly
4. `EnsureConfigExists()` — writes default `config.json` if missing
5. `PopulateArgs()` — parses CLI args (JSON or positional): `uid`, `amt`, `sku`
6. `AuthenticateDevice()` — validates JWT expiry; calls `RegisterDevice` if missing/expired
7. Shows `MainWindow` if authorized, otherwise shuts down

**CLI argument formats accepted:**
```
GoPos.TopupExtention.exe --sale {"uid":"U1","amt":"10","sku":"0000000009200"}
GoPos.TopupExtention.exe --sale U1 10 0000000009200
```

## DI Registrations

| Service | Implementation | Lifetime |
|---|---|---|
| `MainWindow` | `MainWindow` | Singleton |
| `SerialDevice` | From `PinPad.GetInstance()` | Singleton |
| `ICredentialManager` | `CredentialManager` | Singleton |
| `IRestClient` | `RestClient` (RestSharp) | Singleton |
| `IRestRequestClient` | `RestRequestClient` | Singleton |
| `IGoApiService` | `GoApiService` | Singleton |
| `TopUpArgs` | `TopUpArgs` | Singleton |

## Transaction UI (MainWindow.xaml.cs)

### UI State Machine

```
Launch → PopulateFieldsFromCliInput → show Carrier + Amount
         ↓
[Enter Phone] button → PinPadWorker (BackgroundWorker)
         ↓  PIN pad collects + confirms phone number
[Top Up] button → TopUpWorker (BackgroundWorker)
         ↓  GoApiService.SendTopUp()
Result Modal (success/failure) → shutdown on success dismiss
```

### PIN Pad Interaction (BackgroundWorker threads)

- `PinPadWorker_DoWork`: calls `AppRoutines.GetUsersPhoneNumber()` then `AppRoutines.GetUserPhoneConfirmation(30, phone, amount)` — both block on the serial port
- `TopUpWorker_DoWork`: calls `GoApiService.SendTopUp()` synchronously via `.GetAwaiter().GetResult()`

### USB Hot-Plug Detection

`USBClass` monitors Windows device change messages via `WndProc` hook. When PIN pad is removed/re-attached, the app updates the COM port reference and notifies the user via `MessageBox`.

## Connected Services

### GoApiService (ConnectedService/GoApi/)

| Method | Endpoint | Purpose |
|---|---|---|
| `AuthorizeDevice` | `POST /api/v2/DesktopTerminal/RegisterDevice` | Device registration + JWT retrieval |
| `SendTopUp` | `POST /api/v2/PinVoucherSale/SMS/TopUp` | Submit airtime top-up |
| `SendLog` | — | Not implemented |
| `CheckForUpdate` | — | Not implemented |

**Auth flow**: JWT is parsed from Windows Credential Manager (`GoPos_JWT`). If missing or expired, `AuthorizeDevice` is called and the returned JWT is saved. All top-up requests carry the JWT as `X-Authorization: Bearer <token>`.

**JWT claims used**:
- `terminal` → `TerminalId`
- `clerkId` → `ClerkId`
- `goMerchantId` → `MerchantCode`
- `exp` → expiry check

### CredentialManager (ConnectedService/CredentialManager/)

Wraps Windows Credential Manager (`CredentialManagement` NuGet) under the target name `GoPos_JWT`. Stores JWT as `LocalComputer` persistence. Parses the JWT using `System.IdentityModel.Tokens.Jwt` to extract claims and expiry without signature validation.

### RestRequestClient (ConnectedService/RestRequestClient/)

Thin wrapper around RestSharp. 2-minute timeout. Deserializes responses with `System.Text.Json` (case-insensitive). Translates RestSharp errors to typed exceptions (`TimeoutException`, `HttpRequestException`, `InvalidOperationException`) for `GoApiService` to handle.

## PIN Pad Drivers (POS/TSL/)

### PinPad.cs — Device Manager (Singleton)
Iterates `_devices` list (V3P3 → PP1000) at startup to find which USB device is present. Exposes `SerialDevice` (the active driver) and `ComPort`.

### V3P3.cs — Castle Vega3000
- VID: `0CA6`, PID: `A050`
- Protocol: custom framed binary over serial (STX/ETX delimited, CRC checksum, hex-encoded)
- Baud: 9600, 7-bit, Even parity, 1 stop bit
- Message types: `PROMPT` (get phone input), `CONFIRM` (ask yes/no), `DISPLAY` (show text), `RESPONSE`
- Packet parsing: `TopUpMsgSpec`

### PP1000.cs — PP1000 Device
- VID: `193A`, PID: `1000`
- Similar framing protocol to V3P3

## Configuration (config.json)

Auto-created if missing. Contains:
```json
{
  "CastleNo": "USB\\VID_0CA6&PID_A050",
  "VerifoneNo": "USB\\VID_193A&PID_1000",
  "Country": "Trinidad",
  "ProductMap": {
    "0000000009200": { "CarrierName": "BMobile", "IglPid": "1225" },
    "0000000009232": { "CarrierName": "Digicel", "IglPid": "1223" }
  }
}
```

`ProductMap` entries are resolved using the `sku` CLI argument to determine carrier name and IGL product ID.

## Logging

Serilog writes to:
- Console: `{Timestamp:HH:mm:ss} [{Level}] {Message}`
- File: `./Logs/{yyyy-MM-dd}.txt` (Debug+, 30-day retention, daily rolling)

## Known Issues & Bugs

| Severity | File | Issue |
|---|---|---|
| **Critical** | `GoApiService.cs:27-31` | `#if DEBUG` → production URL; `#else` → staging URL. **This is backwards.** |
| **High** | `GoApiService.cs:113` | `if (token != null \|\| token.Length >= 1)` — `\|\|` should be `&&`. When `token == null` this evaluates to `true` and then `token.Length` throws `NullReferenceException`. |
| **Medium** | `GoApiService.cs:106` | After failed re-auth in `SendTopUp`, execution continues instead of returning early — top-up proceeds with a null or stale token |
| **Medium** | `ToptService.cs:10` | TOTP secret is hardcoded in source code; TOTP is not currently wired into any visible request flow |
| **Medium** | `RestRequestClient.cs` | Ignores the DI-injected `IRestClient`; creates its own `RestClient` in the constructor. The injected singleton is never used. |
| **Low** | `GoApiService.cs` | `SendLog()` and `CheckForUpdate()` throw `NotImplementedException` |
| **Low** | `MainWindow.xaml.cs:282,287` | `ConfirmButton_OnClick` and `PhoneTextBox_TextChanged` are empty — dead event handlers |
| **Low** | `App.xaml.cs:216` | `PopulateArgsOld` is marked `[Obsolete]` — should be removed |
| **Low** | `MainWindow.xaml.cs:247` | `if (ResultTitleTb.Text.Contains("Successful"))` — fragile string match to decide shutdown |

## Bundled Output Files

| File | Purpose |
|---|---|
| `GoPosAddon-Desktop.bat` | Launch script for POS integration |
| `Installation.bat` | Installation helper |
| `digictsldtu.sql` | Digicel carrier SQL seed |
| `exittsldtu.sql` | Exit/cleanup SQL |
| `bmotsldtu.sql` | BMobile carrier SQL seed |
| `test run.bat` | Dev test runner |
| `config.json` | Runtime config (auto-generated) |
| `Assets/go.ico` | Application icon |