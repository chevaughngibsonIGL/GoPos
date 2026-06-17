# GoPos.Data — Project Overview

## Purpose

Shared class library providing **SQLite-based local data persistence**, an ORM abstraction, and Windows DPAPI data-security utilities. Used by both `GoPos.TopupExtention` (transaction app) and `GoPos.Settings` (settings UI) so they share a single database file with safe concurrent access.

## Framework & Dependencies

| Package | Purpose |
|---|---|
| `Microsoft.Data.Sqlite` | SQLite driver (sole driver — System.Data.SQLite removed) |
| `Microsoft.Extensions.Logging.Abstractions` | `ILogger<T>` abstractions; consuming app wires up the implementation |
| `System.Security.Cryptography.ProtectedData` | Windows DPAPI for field-level encryption |
| `CsvHelper` | CSV import/export for `PluConfig` |

Target: `net8.0`. DPAPI is Windows-only; `CA1416` warnings suppressed project-wide because all consuming apps target Windows exclusively.

## Database Location

```
%ProgramData%\{AssemblyCompany}\{AssemblyProduct}\AppStorage.db
```

Determined at first access from the entry assembly's `AssemblyCompanyAttribute` / `AssemblyProductAttribute`. Override with `AppStorage.Configure(dbPath: "...")` before the first access to `AppStorage.Instance`.

## Database Initialisation Protocol

`AppStorage.InitializeDatabase()` runs once in the singleton constructor and:

1. Opens the connection with `SqliteOpenMode.ReadWriteCreate` (creates the file if absent)
2. Applies pragmas: `journal_mode=WAL`, `busy_timeout=5000`, `foreign_keys=ON`
3. Calls `CREATE TABLE IF NOT EXISTS` for every ORM-managed table
4. Creates the `AppConfig` key-value table for `ConfigRepository`

This means the database and all tables are guaranteed to exist before any consuming code runs.

## Architecture

```
GoPos.Data namespace
│
├── AppStorage                  ← Thread-safe singleton; owns connection + schema bootstrap
│     Configure(dbPath, loggerFactory)   static — call once at app startup
│     Connection()              ← long-lived shared SqliteConnection (WAL mode)
│     CreateTable / InsertQuery / EmptyTable / RawQuery
│
├── DbConnectionFactory         ← Creates short-lived connections for the ConfigRepository pattern
│
├── DataSecurity                ← Static DPAPI encrypt/decrypt (LocalMachine scope)
│
├── IAppStorageORM (abstract)  ← Base class for all table classes
│     TableName(), Fields(), Init(), SaveSettings(), LoadSettings()
│
├── Table classes (each maps to one SQLite table)
│   ├── MerchantSettings        → MerchantSettings table
│   ├── MerchantPrinterSettings → MerchantPrinterSettings table
│   ├── PrinterConfig           → PrinterSettings table
│   ├── StoreConfig             → StoreConfig table
│   ├── UserSession             → UserSession table  (+ IsSessionValid, UpdateSession, GetLoggedInUser)
│   ├── Carriers                → Carriers table     (+ GetAll)
│   ├── Denoms                  → Denoms table       (+ FindByCarrierAndProduct, GetDenomsByCarrierAndProduct, SyncDenoms)
│   └── PluConfig               → PluConfig table    (+ FindByCarrierAmount, ExportToCsv, ImportFromCsv)
│
├── Models/
│   ├── AppConfig               ← POCO for AppConfig key-value rows
│   └── PluConfigProperties     ← POCO for PluConfig rows / CSV records
│
└── Services/
    ├── IConfigRepository       ← GetValue / SetValue / GetAll
    └── ConfigRepository        ← Implementation using DbConnectionFactory
```

## Tables

| Table | Description | Encrypted fields |
|---|---|---|
| `MerchantSettings` | MerchantID, TerminalID, TerminalName, TerminalPassword | TerminalPassword |
| `MerchantPrinterSettings` | CompanyName, City, Address, PaperCutPct | — |
| `PrinterSettings` | ServiceObjectName | — |
| `StoreConfig` | BranchID, BranchName, LaneNo, PinPadTimeOut, PinPadConfirmPrompt, ApiKey | ApiKey |
| `UserSession` | Username, IsLoggedIn, DateCreated, DateModified | — |
| `Carriers` | CarrierID, CarrierName | — |
| `Denoms` | DenomID, CarrierID, Amount, ProductID, TaxIncluded, Status, Description, ActivationPeriod | — |
| `PluConfig` | CarrierID, CarrierName, MerchantID, PluCode, Amount, ProductType | — |
| `AppConfig` | Key, Value, LastModifiedUtc | — |

## Two Access Patterns

### 1. ORM Classes (AppStorage singleton connection)
Used by the legacy table classes. All share the same open `SqliteConnection`. Suitable for the single-threaded WPF interaction model.

```csharp
// Consuming app startup:
AppStorage.Configure(loggerFactory: host.Services.GetRequiredService<ILoggerFactory>());

// Usage:
var ms = new MerchantSettings();
ms.LoadSettings();
Console.WriteLine(ms.TerminalID);

ms.TerminalPassword = "secret";
ms.SaveSettings();
```

### 2. ConfigRepository (DbConnectionFactory — short-lived connections)
Used for the `AppConfig` key-value store. Each call opens and closes its own connection. WAL mode means this is safe to call from the settings app while the transaction app is running.

```csharp
// Register in DI:
services.AddSingleton(new DbConnectionFactory(AppStorage.Instance.DbPath));
services.AddSingleton<IConfigRepository, ConfigRepository>();

// Usage:
var repo = serviceProvider.GetRequiredService<IConfigRepository>();
repo.SetValue("Country", "Trinidad");
string? country = repo.GetValue("Country");
```

## Logging

All ORM classes obtain their logger via `AppStorage.LoggerFactory.CreateLogger<T>()`. By default this is `NullLoggerFactory` (silent). To enable logging, call `AppStorage.Configure(loggerFactory: ...)` before the first access to `AppStorage.Instance`.

## Security

`DataSecurity` uses `ProtectedData.Protect` / `Unprotect` with `DataProtectionScope.LocalMachine`. The 1 024-byte entropy array is fixed and must never change once data is in production — changing it will make all previously encrypted values unreadable.

`DataSecurity.ProtectData` returns `null` on failure. `SaveSettings` implementations in `MerchantSettings` and `StoreConfig` abort the save (and log an error) if encryption fails rather than writing an empty string.

## What Changed From the Legacy EzStorageORM Version

| Area | Before | After |
|---|---|---|
| Namespace | `EzStorageORM` | `GoPos.Data` |
| SQLite driver | `System.Data.SQLite` (`SQLiteCommand`, `SQLiteConnection`) | `Microsoft.Data.Sqlite` (`SqliteCommand`, `SqliteConnection`) |
| Logging | `log4net` (`ILog`, `LogManager`) | `Microsoft.Extensions.Logging.Abstractions` (`ILogger<T>`) |
| DB pragmas | None | WAL mode, 5 s busy timeout, foreign keys ON |
| DB creation | Manual file create + per-class `Init()` | `AppStorage` constructor bootstraps everything |
| `ConfigurationManager.AppSettings` in Denoms | Carrier/product IDs from app.config | Removed; pass IDs as parameters to query methods |
| WCF `SyncWithServer` in Denoms | `Services.EzTopupWcfService` (broken) | Replaced with `SyncDenoms(IEnumerable<DenomSyncItem>)` |
| `System.Data.SQLite.SQLiteTransaction` | In PluConfig CSV import | `Microsoft.Data.Sqlite.SqliteTransaction` |
| Null safety | Unguarded `.ToString()` calls on nullable | Nullable annotations + null-coalescing throughout |
| `AppStorage.RawQuery` command leak | `SqliteCommand` never disposed | Documented; callers must dispose the returned reader |
