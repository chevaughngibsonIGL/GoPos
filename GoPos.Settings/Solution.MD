# GoPos.Settings — Project Overview

## Purpose

WPF desktop application intended to provide a **configuration and settings UI** for the GoPos ecosystem. Operators would use this to configure merchant credentials, printer settings, carrier/denomination data, and other parameters stored in the shared SQLite database.

## Current State: Early Stub

This project is in early scaffolding. The only implemented code is WPF boilerplate:

- `App.xaml.cs` — empty `App : Application` class
- `MainWindow.xaml.cs` — `MainWindow : Window` with just `InitializeComponent()`

No business logic, no data bindings, no navigation, and no reference to `GoPos.Data` has been added yet.

## Framework & Build

- Target: `net8.0-windows`, WPF
- Output: `WinExe`
- No NuGet packages listed in `.csproj` — will need packages added when implementation begins
- No project reference to `GoPos.Data` yet (required before any data work)

## Intended Role (based on GoPos.Data architecture)

The `GoPos.Data` project's `DbConnectionFactory` was designed with this app in mind — it enables WAL (Write-Ahead Logging) mode and a 5-second busy timeout specifically so the settings app and the transaction app (`GoPos.TopupExtention`) can access the same SQLite database concurrently without blocking each other.

Expected functionality when built out:

| Section | Data Source | Description |
|---|---|---|
| Merchant Settings | `MerchantSettings` table | Configure MerchantID, TerminalID, TerminalName, TerminalPassword |
| Printer Settings | `PrinterConfig` / `MerchantPrinterSettings` | Printer connection and format settings |
| PLU Config | `PluConfig` table | Map PLU codes to carriers and amounts; supports CSV import/export |
| Carriers | `Carriers` table | Manage supported carrier list |
| Denominations | `Denoms` table | Manage denomination products per carrier |
| Store Config | `StoreConfig` table | Store-level settings |
| App Config | `AppConfig` table (via `IConfigRepository`) | General key-value configuration |

## What Needs To Be Done

1. Add project reference to `GoPos.Data`
2. Add NuGet packages (at minimum: `Microsoft.Data.Sqlite`, `Microsoft.Extensions.DependencyInjection`)
3. Design and implement the settings UI in `MainWindow.xaml`
4. Wire up `DbConnectionFactory` and `IConfigRepository` via DI or direct instantiation
5. Implement forms for each settings category listed above
6. Handle the `MerchantSettings` password encryption (uses `DataSecurity`/DPAPI from `GoPos.Data`)

## Notes

- The `GoPos.Data` ORM classes (`MerchantSettings`, `PluConfig`, etc.) currently reference `System.Data.SQLite` and `log4net`, which are not in the `GoPos.Data.csproj`. These dependency issues must be resolved before this settings app can consume them reliably. See `GoPos.Data/Solution.MD` for the full list.
- The `IConfigRepository` / `ConfigRepository` / `AppConfig` pattern in `GoPos.Data` is the cleanest starting point for new settings work — it is fully functional and uses modern `Microsoft.Data.Sqlite`.