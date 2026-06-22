$outputPath = "C:\Users\Chevaughn.Gibson\RiderProjects\GoTopPOS\GoPOS\GoPos.TopupExtention\Security_Assessment_GoPos.xlsx"

$excel = New-Object -ComObject Excel.Application
$excel.Visible = $false
$excel.DisplayAlerts = $false
$wb = $excel.Workbooks.Add()

$colWhite  = 0xFFFFFF
$colBlack  = 0x000000
$colHeader = 0x1F2D3D
$colLtRed  = 0xCCCCFF
$colLtOrg  = 0xCCEEFF
$colLtYlw  = 0xDDFFFF
$colLtGrn  = 0xCCFFCC

$sevBg = @{ CRITICAL=$colLtRed; HIGH=$colLtOrg; MEDIUM=$colLtYlw; LOW=$colLtGrn }
$sevFg = @{ CRITICAL=0x0000AA;  HIGH=0x003399;  MEDIUM=0x006600;  LOW=0x005500 }

# ── Sheet 1: Executive Summary ────────────────────────────────────────────────
$ws1 = $wb.Worksheets.Item(1)
$ws1.Name = "Executive Summary"

$ws1.Cells.Item(1,1).Value2 = "SECURITY ASSESSMENT REPORT — GoPos.TopupExtention"
$ws1.Cells.Item(1,1).Font.Bold = $true
$ws1.Cells.Item(1,1).Font.Size = 16
$ws1.Cells.Item(1,1).Font.Color = $colWhite
$ws1.Range("A1:H1").Merge()
$ws1.Range("A1:H1").Interior.Color = $colHeader
$ws1.Range("A1:H1").HorizontalAlignment = 3

$ws1.Cells.Item(2,1).Value2 = "Application: GoPos.TopupExtention  |  Date: 2026-06-18  |  Threat Model: Persistent Insider + Network Attacker"
$ws1.Cells.Item(2,1).Font.Size = 10
$ws1.Cells.Item(2,1).Font.Italic = $true
$ws1.Range("A2:H2").Merge()
$ws1.Range("A2:H2").Interior.Color = 0x2E4053
$ws1.Range("A2:H2").HorizontalAlignment = 3
$ws1.Cells.Item(2,1).Font.Color = $colWhite
$ws1.Rows.Item(3).RowHeight = 8

# Risk count boxes
$boxes = @(
    [pscustomobject]@{row=4;col=1;label="CRITICAL";count=3;bg=0x0000C0;fg=$colWhite},
    [pscustomobject]@{row=4;col=3;label="HIGH";count=8;bg=0x0045FF;fg=$colWhite},
    [pscustomobject]@{row=4;col=5;label="MEDIUM";count=11;bg=0x00CCFF;fg=$colBlack},
    [pscustomobject]@{row=4;col=7;label="LOW";count=9;bg=0x009000;fg=$colWhite}
)
foreach ($b in $boxes) {
    $r = $b.row; $c = $b.col
    $ws1.Cells.Item($r,$c).Value2 = $b.label
    $ws1.Cells.Item($r,$c).Font.Bold = $true; $ws1.Cells.Item($r,$c).Font.Size = 12
    $ws1.Cells.Item($r,$c).Font.Color = $b.fg; $ws1.Cells.Item($r,$c).Interior.Color = $b.bg
    $ws1.Cells.Item($r,$c).HorizontalAlignment = 3
    $ws1.Range($ws1.Cells.Item($r,$c),$ws1.Cells.Item($r,$c+1)).Merge()
    $ws1.Cells.Item($r+1,$c).Value2 = $b.count
    $ws1.Cells.Item($r+1,$c).Font.Bold = $true; $ws1.Cells.Item($r+1,$c).Font.Size = 28
    $ws1.Cells.Item($r+1,$c).Font.Color = $b.bg; $ws1.Cells.Item($r+1,$c).HorizontalAlignment = 3
    $ws1.Range($ws1.Cells.Item($r+1,$c),$ws1.Cells.Item($r+1,$c+1)).Merge()
    $ws1.Rows.Item($r+1).RowHeight = 42
}
$ws1.Rows.Item(6).RowHeight = 10

$ws1.Cells.Item(7,1).Value2 = "KEY RISK STATEMENT"
$ws1.Cells.Item(7,1).Font.Bold = $true; $ws1.Cells.Item(7,1).Font.Size = 11; $ws1.Cells.Item(7,1).Font.Color = $colWhite
$ws1.Range("A7:H7").Merge(); $ws1.Range("A7:H7").Interior.Color = 0x2C3E50; $ws1.Range("A7:H7").HorizontalAlignment = 3

$stmt = "This application is NOT production-ready. A persistent attacker with 30 seconds of physical access can redirect all payment API traffic to an attacker-controlled server using the hardcoded developer PIN (5678). Three hardcoded cryptographic secrets (TOTP key, 3DES master key, developer PIN) are embedded in the binary — a reverse engineer with the EXE has the equivalent of full administrative access to the payment integration."
$ws1.Cells.Item(8,1).Value2 = $stmt
$ws1.Cells.Item(8,1).WrapText = $true; $ws1.Cells.Item(8,1).VerticalAlignment = 2
$ws1.Range("A8:H8").Merge(); $ws1.Rows.Item(8).RowHeight = 60
$ws1.Rows.Item(9).RowHeight = 10

# Priority table header
$hdr1 = @("Priority","ID","Severity","Finding","Effort","Impact","File / Location","Status")
for ($c=1; $c -le 8; $c++) {
    $ws1.Cells.Item(10,$c).Value2 = $hdr1[$c-1]
    $ws1.Cells.Item(10,$c).Font.Bold = $true
    $ws1.Cells.Item(10,$c).Font.Color = $colWhite
    $ws1.Cells.Item(10,$c).Interior.Color = $colHeader
    $ws1.Cells.Item(10,$c).HorizontalAlignment = 3
}

$priorities = @(
    @(1,"C-3","CRITICAL","Hardcoded developer PIN '5678'","1 line","Blocks insider API redirection","GoPos.Settings/MainWindow.xaml.cs:11","Open"),
    @(2,"M-15","MEDIUM","DEV_MODE = true in production","1 line","Activates production code paths","GoPos.TopupExtention/POS/TSL/AppRoutines.cs:62","Open"),
    @(3,"H-9","HIGH","PDB debug symbols embedded in all builds","5 lines","Prevents full source reconstruction","GoPos.TopupExtention.csproj:22","Open"),
    @(4,"M-20","MEDIUM","GoPos.Settings ships with debug symbols","3 lines","Stops Settings binary decompilation","GoPos.Settings.csproj","Open"),
    @(5,"M-12","MEDIUM","test run.bat ships to production","3 lines in .csproj","Removes developer info from installer","GoPos.TopupExtention.csproj Content tag","Open"),
    @(6,"H-8","HIGH","Phone numbers logged in plaintext","Mask log calls","Removes PII from log files","MainWindow.xaml.cs:202-205","Open"),
    @(7,"M-19","MEDIUM","Raw exception messages shown to users","Friendly message wrapper","Stops implementation disclosure","App.xaml.cs:119,240,360","Open"),
    @(8,"H-11","HIGH","Device token sent in header AND body","1 line removal","Halves token exposure surface","GoApiService.cs:200-205","Open"),
    @(9,"L-24","LOW","Batch args unquoted (%APP_ARGS%)","Add quotes","Prevents arg parsing / injection","GoPosAddon-Desktop.bat:125","Open"),
    @(10,"L-28","LOW","No max length on PIN pad phone input","1 line","Defensive input handling","MainWindow.xaml.cs:233-238","Open"),
    @(11,"H-4","HIGH","JWT token not signature-validated","Needs server public key","Eliminates token forgery","CredentialManager.cs:96,73","Open"),
    @(12,"H-6","HIGH","No TLS certificate pinning","Pin server cert","Blocks network MITM attacks","GoHttpClient.cs","Open"),
    @(13,"H-7","HIGH","API base URL overridable by dev panel","Restrict to admin-only config","Blocks silent traffic redirection","DeveloperView.xaml.cs:138-155","Open"),
    @(14,"H-10","HIGH","DPAPI LocalMachine scope + hardcoded entropy","Change to CurrentUser scope","Restricts credential decryption","DataSecurity.cs:19-66","Open"),
    @(15,"C-1","CRITICAL","Hardcoded TOTP secret key","Provisioning redesign","Makes TOTP genuinely secure","ToptService.cs:10","Open"),
    @(16,"C-2","CRITICAL","Hardcoded 3DES master key (PIN pad)","Payment processor coordination","Protects PIN pad protocol integrity","PP1000.cs:21, VerifoneDriver.cs:30","Open")
)

$row = 11
foreach ($p in $priorities) {
    $sev = $p[2]
    $bgc = $sevBg[$sev]
    for ($c=1; $c -le 8; $c++) {
        $cell = $ws1.Cells.Item($row,$c)
        $cell.Value2 = $p[$c-1]; $cell.Interior.Color = $bgc
        $cell.WrapText = $true; $cell.Font.Color = $colBlack
        if ($c -eq 1 -or $c -eq 8) { $cell.HorizontalAlignment = 3 }
    }
    $ws1.Cells.Item($row,3).Font.Bold = $true
    $ws1.Cells.Item($row,3).Font.Color = $sevFg[$sev]
    $row++
}

$ws1.Columns.Item(1).ColumnWidth = 8; $ws1.Columns.Item(2).ColumnWidth = 7
$ws1.Columns.Item(3).ColumnWidth = 11; $ws1.Columns.Item(4).ColumnWidth = 44
$ws1.Columns.Item(5).ColumnWidth = 22; $ws1.Columns.Item(6).ColumnWidth = 30
$ws1.Columns.Item(7).ColumnWidth = 40; $ws1.Columns.Item(8).ColumnWidth = 8

# ── Sheet 2: Full Findings ────────────────────────────────────────────────────
$ws2 = $wb.Worksheets.Add()
$ws2.Name = "Full Findings"
$ws2.Move($wb.Worksheets.Item(1))

$ws2.Cells.Item(1,1).Value2 = "FULL SECURITY FINDINGS — GoPos.TopupExtention"
$ws2.Cells.Item(1,1).Font.Bold = $true; $ws2.Cells.Item(1,1).Font.Size = 14
$ws2.Cells.Item(1,1).Font.Color = $colWhite
$ws2.Range("A1:I1").Merge(); $ws2.Range("A1:I1").Interior.Color = $colHeader
$ws2.Range("A1:I1").HorizontalAlignment = 3

$cols2 = @("ID","Severity","Category","Finding Title","File / Location","What It Is","Risk of Leaving It","Pro of Fixing","Con of Fixing")
for ($c=1; $c -le 9; $c++) {
    $ws2.Cells.Item(2,$c).Value2 = $cols2[$c-1]
    $ws2.Cells.Item(2,$c).Font.Bold = $true; $ws2.Cells.Item(2,$c).Font.Color = $colWhite
    $ws2.Cells.Item(2,$c).Interior.Color = $colHeader; $ws2.Cells.Item(2,$c).HorizontalAlignment = 3
    $ws2.Cells.Item(2,$c).WrapText = $true
}

$findings = @(
    @("C-1","CRITICAL","Cryptography","Hardcoded TOTP Secret Key","ToptService.cs:10",
      "The TOTP shared secret is hardcoded as a plain string literal in source code and compiled into the binary.",
      "Anyone who decompiles the EXE or reads source/git history can compute any past or future TOTP code, completely defeating TOTP authentication.",
      "TOTP becomes a real second factor; no attacker can generate valid codes without device-level access.",
      "Requires a secure provisioning mechanism per deployment — cannot be a one-line fix."),

    @("C-2","CRITICAL","Cryptography","Hardcoded 3DES Master Key (PIN Pad)","PP1000.cs:21, VerifoneDriver.cs:30",
      "A Triple-DES key used to compute MACs authenticating commands to the physical PIN pad is hardcoded in source. 3DES is also NIST-deprecated.",
      "Attacker who reverse-engineers binary can forge MAC-authenticated commands to the PIN pad, hijacking payment flows or replaying captured serial communication.",
      "PIN pad communication has genuine cryptographic integrity; key can be rotated if compromised.",
      "PIN pad keys are provisioned via a key injection ceremony — cannot be changed without payment processor coordination."),

    @("C-3","CRITICAL","Access Control","Hardcoded Developer PIN '5678'","GoPos.Settings/MainWindow.xaml.cs:11",
      "The PIN unlocking the Developer panel (API URL override, raw config, log level) is hardcoded as '5678'. Accessible by clicking the version label 5 times.",
      "Any employee or visitor with 30 seconds of physical access can enter '5678', redirect API traffic to an attacker-controlled server, and enable PII logging — all with no audit trail.",
      "Developer access requires genuine authorization; eliminates insider threat from cashiers.",
      "Minimal — one-line change or reading from a protected config source."),

    @("H-4","HIGH","Authentication","JWT Token Not Cryptographically Validated","CredentialManager.cs:96 (Networking), :73 (ConnectedService)",
      "ReadJwtToken() only base64-decodes the JWT payload. It does NOT verify signature, expiry, issuer, or audience. Merchant ID and terminal ID are read from this token.",
      "A local attacker who writes a crafted JWT to Windows Credential Manager can inject arbitrary merchant/terminal/clerk IDs. App accepts it and sends forged transaction data to the payment API.",
      "JWT cannot be forged without server private key; merchant/terminal identity is cryptographically guaranteed.",
      "Requires the server's public key or JWKS endpoint — needs backend coordination."),

    @("H-5","HIGH","Injection","Raw SQL Injection Surface","AppStorage.cs:291 (RawQuery), :327 (TableExistsQuery)",
      "RawQuery() executes any SQL string without parameterization. TableExistsQuery() directly interpolates tableName. Current callers use constants so not currently exploitable.",
      "Any future code path passing user-controlled data into these methods results in SQL injection — arbitrary reads, writes, or deletion of all stored configuration and session data.",
      "Eliminates injection surface permanently; prevents accidental introduction by future developers.",
      "Requires refactoring callers to parameterized queries — low effort but not a zero-line change."),

    @("H-6","HIGH","Network Security","No TLS Certificate Pinning","GoPos.Networking/Http/GoHttpClient.cs",
      "The app connects to the payment API over HTTPS but accepts any certificate chaining to any of the ~150 CAs in the Windows trust store. No pinning to the server's specific certificate.",
      "A network attacker (ARP poisoning, rogue AP, compromised router) can present a certificate from any trusted CA and intercept all tokens, transactions, and credentials in cleartext.",
      "API communication is secure even if the network is compromised or a rogue CA is installed.",
      "Certificate pins must update every time the server certificate renews — operationally burdensome without a rotation strategy."),

    @("H-7","HIGH","Configuration Security","API Base URL Overridable via Developer Panel","GoPos.Settings/Views/DeveloperView.xaml.cs:138-155",
      "The API base URL is stored in the unencrypted SQLite database and editable from the Developer panel. Combined with hardcoded PIN (C-3), any cashier can change it.",
      "With zero network position, an attacker with 10 seconds at the keyboard can silently redirect all payment API traffic to an attacker-controlled server, capturing all transaction data and credentials.",
      "API URL cannot be changed without privileged access; critical configuration is tamper-evident.",
      "Legitimate URL changes (server migration, staging) require a privileged mechanism or code change."),

    @("H-8","HIGH","Data Protection","Customer Phone Numbers Logged in Plaintext","MainWindow.xaml.cs:202-205, App.xaml.cs:70,282,291",
      "Full customer phone numbers and UIDs are written to log files at Verbose level. Startup arguments (UID, amount) logged at Information level — always active by default.",
      "Log files in C:\ProgramData\GoPos\TopupAddon\Logs\ are readable by all authenticated Windows users. Any employee with a USB drive can copy 7 days of transaction logs with all customer phone numbers. GDPR/PCI-DSS liability.",
      "Customer PII is not persisted to disk; audit logs remain useful without storing sensitive data.",
      "Debugging becomes harder — requires masked output (e.g., last 4 digits only) instead of removing logs entirely."),

    @("H-9","HIGH","Build Security","PDB Debug Symbols Embedded in All Builds","GoPos.TopupExtention.csproj:22 (<DebugType>embedded)</DebugType>)",
      "DebugType=embedded with no Configuration condition embeds full PDB symbols into the production EXE: method names, variable names, source file paths, and developer machine path (C:\Users\Chevaughn.Gibson\...).",
      "A decompiler (dnSpy, ILSpy) reconstructs near-perfect source code. Attacker gains full implementation logic, developer file paths, and variable names revealing intent (masterKey, terminalPwd).",
      "Binary reveals nothing about internal implementation; reverse engineering requires months instead of hours.",
      "Production crash reports have no line numbers — requires keeping private PDB files separately for post-crash analysis."),

    @("H-10","HIGH","Cryptography","DPAPI LocalMachine Scope + Hardcoded Entropy","GoPos.Data/DataSecurity.cs:19-66",
      "A 1024-byte DPAPI entropy array is hardcoded in source. Decryption scope is LocalMachine — any process on the machine (any user) can decrypt stored terminal password and API key using entropy extracted from the binary.",
      "Any local process, running as any Windows user, can call ProtectedData.Unprotect() with the hardcoded entropy to recover terminal password and API key in plaintext. Zero privilege escalation required.",
      "CurrentUser scope restricts decryption to the service account running the app; entropy from a protected location removes the last recovery avenue.",
      "Moving to CurrentUser scope requires the app to run as a dedicated service account — deployment and installation changes required."),

    @("H-11","HIGH","Data Exposure","Device Token Sent in Both HTTP Header and Body","GoPos.Networking/GoApi/GoApiService.cs:200-205",
      "The device authentication token is transmitted twice on every API setup call: once as X-Device-Token header and again inside the JSON request body.",
      "Doubles the surface where the token can be captured. Proxy logs, API gateway access logs, and debugging tools all record request bodies — the token appears in all of them.",
      "Token appears in one place only; reduces exposure in logs and debugging tools.",
      "Minimal — one-line removal of the redundant body field, provided the server accepts the header alone."),

    @("M-12","MEDIUM","Information Disclosure","test run.bat Ships to Production with Developer Path","GoPos.TopupExtention.csproj Content tag, test run.bat:5",
      "A developer test script hardcoded with the developer's Windows username and full local file path is configured to always copy to build output, shipping in every production installation.",
      "Exposes developer's Windows username, full filesystem path, and development folder structure. Assists attacker reconnaissance against the developer machine and other projects.",
      "Production installs contain only runtime-necessary files; no developer information leaked.",
      "None — this file has no runtime purpose in production."),

    @("M-13","MEDIUM","Access Control","GoPos.Settings Has No Login Screen","GoPos.Settings application",
      "The Settings application has no login gate. Any Windows user who can launch the binary can access Device Configuration, Networking, User Sessions, and Products — all without authentication.",
      "A malicious insider with physical access can launch Settings and silently change terminal configuration, delete user sessions, or modify product codes without any credential or audit trail.",
      "Configuration changes require credentials; creates an audit trail of who changed what.",
      "Requires adding an authentication layer and credential store — moderate development effort."),

    @("M-14","MEDIUM","Injection","POS Trigger SQL Scripts Build Shell Commands from DB Values","bmotsldtu.sql, digictsldtu.sql",
      "The POS macro language substitutes live database field values (e.g., clerk code) directly into a shell command string executed when a top-up is triggered.",
      "A malicious database entry with shell metacharacters (&, |, >, ``) could cause arbitrary command execution at the POS terminal when a top-up is triggered.",
      "Top-up trigger cannot be hijacked via database manipulation.",
      "Dependent on the POS macro language — may require quoting arguments or a different invocation method the POS vendor supports."),

    @("M-15","MEDIUM","Configuration","DEV_MODE = true Hardcoded as Default","GoPos.TopupExtention/POS/TSL/AppRoutines.cs:62",
      "A public static flag defaults to true and is never set to false anywhere in the codebase. It is public static — writable by any class in the process. May suppress production safety checks.",
      "If any code path checks DEV_MODE before enforcing a production constraint, that constraint is permanently bypassed. Public static allows accidental overwrite by any class.",
      "Production code paths are active; no developer shortcuts active in live terminals.",
      "None significant — a single character change from true to false."),

    @("M-16","MEDIUM","Data Exposure","PIN Pad Serial Packet Data Written to Console.WriteLine","V3P3.cs (10 locations), PP1000.cs (5 locations)",
      "Raw serial packets to/from the PIN pad (hex-encoded payment data) are written to Console.WriteLine. Any process redirecting stdout before launch can capture this data.",
      "Payment protocol packets captured from console can be replayed or analysed. In test scenarios using test run.bat, this data is fully visible in the terminal window.",
      "Payment protocol data not exposed via console; eliminates unintended data exfiltration channel.",
      "Loses a useful debugging channel — needs replacing with Log.Debug() calls."),

    @("M-17","MEDIUM","Data Protection","SQLite Database Stored Without Encryption","GoPos.Data/AppStorage.cs, DbConnectionFactory.cs",
      "The application database at C:\ProgramData\Interlinc\GoPos\AppStorage.db is opened without encryption. Only terminal password and API key are individually DPAPI-protected.",
      "Any user or process with read access to C:\ProgramData (default: all authenticated Windows users) can open the database with any SQLite browser and read all merchant, session, and product data.",
      "Database contents unreadable without decryption key; merchant data protected at rest.",
      "SQLite encryption requires SQLCipher or similar — a dependency change, currently restricted by project rules."),

    @("M-18","MEDIUM","Data Protection","No Filesystem ACLs on Sensitive Directories","AppStorage.cs:74, GoLogger.cs:49-51, ErrorLog.cs:37",
      "Sensitive directories (database, logs, error logs) are created with Directory.CreateDirectory() with no DirectorySecurity ACLs. Default Windows grants read to all authenticated users.",
      "Any standard Windows user on the machine can read the database, log files containing PII, and error logs. Any administrator can modify the database or log config.",
      "Sensitive files readable only by the service account running the app; reduces insider threat surface.",
      "Requires running the app as a dedicated service account with ACLs pre-set at install time."),

    @("M-19","MEDIUM","Information Disclosure","Raw Exception Messages Shown to Users in MessageBox","App.xaml.cs:119, 240, 360",
      ".NET exception messages shown directly in MessageBox dialogs. These routinely contain internal details: database paths, connection string fragments, file paths, class names, and network addresses.",
      "A user who triggers an error condition receives internal application details assisting reverse engineering. A database error reveals the full SQLite file path; a network error reveals the API endpoint URL.",
      "Users see friendly error messages; internal details logged but not displayed.",
      "Support calls become harder without the raw error — requires a log reference number or log-viewer for diagnostics."),

    @("M-20","MEDIUM","Build Security","GoPos.Settings Ships with Debug Symbols","GoPos.Settings/GoPos.Settings.csproj",
      "No <DebugType> specified so the SDK default (portable) applies — a separate .pdb file is emitted. With no install script exclusion, PDB files are typically included in the installer.",
      "Settings binary PDB exposes class/method/variable information, developer file paths, and implementation structure to anyone who decompiles the binary.",
      "Settings binary reveals no internal implementation to a reverse engineer.",
      "No line numbers in Settings crash reports — same trade-off as H-9."),

    @("M-21","MEDIUM","Dependencies","CredentialManagement NuGet Package Unmaintained Since 2014","Both .csproj files (CredentialManagement v1.0.2)",
      "CredentialManagement v1.0.2 was published in 2014 with no updates. Uses .NET 2.0 era P/Invoke patterns for Windows Credential Manager API access.",
      "If a vulnerability is discovered in this package there is no patch path. Old P/Invoke patterns may not follow current handle management security practices.",
      "Dependency is maintained and patchable; modern .NET APIs used instead.",
      "Dependency changes currently restricted by project rules — would require replacing with direct API calls or a maintained alternative."),

    @("M-22","MEDIUM","Configuration Security","Log Config File World-Writable — Enables Verbose PII Logging","GoPos.Logger/GoLogger.cs:135-141",
      "The log config file (C:\ProgramData\GoPos\TopupAddon\log-config.json) is written with no ACL restrictions. The main app watches this file with a FileSystemWatcher and applies changes within 80ms.",
      "An attacker with local access writes {enabled:true, level:Verbose} to the file. Within seconds the running app starts logging all customer phone numbers. No UI interaction needed, no trace left.",
      "Log level can only be changed by privileged users; verbose PII logging cannot be silently enabled.",
      "Legitimate log-level changes for support/debugging require elevated access."),

    @("L-23","LOW","Code Quality","Public Static Writable Service URL Fields (Dead Code)","GoPos.TopupExtention/POS/TSL/AppRoutines.cs:24,39",
      "ServiceUrl and EndpointName are public static fields — remnants of a previous WCF architecture. They are writable by any class in the process but appear unused.",
      "If accidentally referenced by future code, they could silently redirect service calls. Dead code also increases attack surface for confused deputy scenarios.",
      "Removes an unexpected mutation surface; clarifies the codebase.",
      "None — these appear to be dead fields; marking private is a safe change."),

    @("L-24","LOW","Injection","Batch File Launches App with Unquoted %APP_ARGS%","GoPosAddon-Desktop.bat:125",
      "The start command uses unquoted %APP_ARGS%. Individual UID, AMT, SKU variables are also unquoted when appended.",
      "Arguments containing spaces or shell characters may be parsed incorrectly, causing failed transactions or argument injection if any argument value is attacker-influenced.",
      "Argument handling is robust against unexpected values.",
      "None — a two-minute change to add double-quote wrapping."),

    @("L-25","LOW","Concurrency","Static serialPort and PORT_DATA Shared Across All SerialDevice Instances","GoPos.TopupExtention/POS/TSL/SerialDevice.cs:16-17",
      "serialPort and PORT_DATA are private static fields shared across all SerialDevice subclass instances. Currently safe via singleton, but fragile.",
      "If two SerialDevice objects exist simultaneously (hot-swap or error recovery), they share the same port and data buffer — causing transaction data mixing: wrong amount or phone number sent.",
      "Thread-safe serial communication; each device instance has isolated state.",
      "Minor refactoring to move state to instance fields."),

    @("L-26","LOW","Concurrency","Static TIME_OUT and CURRENT_TIME Race Condition in PP1000","GoPos.TopupExtention/POS/TSL/PP1000.cs:17-18",
      "TIME_OUT and CURRENT_TIME are static but used in instance methods. Parallel.Invoke on lines 524-544 creates a real risk of concurrent access corrupting these values.",
      "Concurrent PIN pad operations corrupt timeout state — causing transactions to fail or hang indefinitely.",
      "Timeout handling is thread-safe; concurrent operations work correctly.",
      "Minor refactoring to instance fields or use of volatile/Interlocked."),

    @("L-27","LOW","Information Disclosure","USB VID/PID Identifiers Exposed in config.json","GoPos.TopupExtention/config.json",
      "The config.json shipped with the app reveals exact USB vendor/product ID strings used to identify PIN pad hardware (VID_0CA6&PID_A050, VID_193A&PID_1000).",
      "An attacker can clone these USB identifiers on a rogue device to be recognized as a legitimate PIN pad by the application.",
      "Removes reconnaissance data from the installer.",
      "VID/PID is semi-public information; this is minor hardening, not a strong control."),

    @("L-28","LOW","Input Validation","No Maximum Length Check on PIN Pad Phone Number Input","GoPos.TopupExtention/MainWindow.xaml.cs:233-238",
      "The only validation on the phone number from the PIN pad is a minimum length check (< 7 chars). No maximum length or digit-only format validation.",
      "A malfunctioning or spoofed PIN pad can send an arbitrarily long or malformed string to the API, causing API errors, log pollution, or buffer-related issues.",
      "Defensive input handling; protects against malfunctioning or rogue hardware.",
      "None — add a simple length and format check (one line)."),

    @("L-29","LOW","Input Validation","CSV Import Accepts UNC File Paths — NTLM Hash Capture Risk","GoPos.Data/PluConfig.cs:130",
      "The ImportFromCsv() method accepts a caller-supplied file path with no path traversal checks. A UNC path like \\attacker\share\file.csv would be accepted.",
      "An attacker tricks the user into selecting a UNC path — the app sends Windows NTLM credentials to the attacker's SMB server (hash capture for offline cracking).",
      "Eliminates credential capture via malicious file paths.",
      "None — validate the path is local (not UNC) before opening."),

    @("L-30","LOW","Information Disclosure","Error Log CSV Export Contains Raw Internal Error Messages","GoPos.Settings/Views/DeveloperView.xaml.cs:183-204",
      "The exported CSV contains raw error messages from all internal exceptions and API failures — API endpoint URLs, database error details, and .NET exception internals.",
      "Exported CSV provides attacker reconnaissance: API endpoints, internal error patterns, and implementation details useful for crafting targeted attacks.",
      "Error exports are sanitized; sensitive details removed before export.",
      "Support becomes harder if error context is stripped — may need log reference numbers instead."),

    @("L-31","LOW","Code Quality","Duplicate CredentialManager Implementations (Fragmented Trust Boundary)","GoPos.TopupExtention/ConnectedService/CredentialManager.cs, GoPos.Networking/CredentialManager.cs",
      "Two separate CredentialManager implementations both read from the same GoPos_JWT Credential Manager target. They differ in error handling and exception types.",
      "Future divergence in behavior between the two creates subtle trust boundary gaps. Silent error swallowing in one implementation may mask credential failures.",
      "Single source of truth for credential management; consistent error handling.",
      "Requires consolidating to one class — low-medium effort.")
)

$row = 3
foreach ($f in $findings) {
    $sev = $f[1]; $bgc = $sevBg[$sev]
    for ($c=1; $c -le 9; $c++) {
        $cell = $ws2.Cells.Item($row,$c)
        $cell.Value2 = $f[$c-1]; $cell.Interior.Color = $bgc
        $cell.WrapText = $true; $cell.VerticalAlignment = 2; $cell.Font.Size = 9
    }
    $ws2.Cells.Item($row,1).Font.Bold = $true; $ws2.Cells.Item($row,1).HorizontalAlignment = 3
    $ws2.Cells.Item($row,2).Font.Bold = $true; $ws2.Cells.Item($row,2).HorizontalAlignment = 3
    $ws2.Cells.Item($row,2).Font.Color = $sevFg[$sev]
    $ws2.Rows.Item($row).RowHeight = 90
    $row++
}

$ws2.Columns.Item(1).ColumnWidth = 7; $ws2.Columns.Item(2).ColumnWidth = 10
$ws2.Columns.Item(3).ColumnWidth = 18; $ws2.Columns.Item(4).ColumnWidth = 35
$ws2.Columns.Item(5).ColumnWidth = 38; $ws2.Columns.Item(6).ColumnWidth = 45
$ws2.Columns.Item(7).ColumnWidth = 50; $ws2.Columns.Item(8).ColumnWidth = 42
$ws2.Columns.Item(9).ColumnWidth = 42
$ws2.Rows.Item(3).Select() | Out-Null; $excel.ActiveWindow.FreezePanes = $true

# ── Sheet 3: Risk Matrix ──────────────────────────────────────────────────────
$ws3 = $wb.Worksheets.Add()
$ws3.Name = "Risk Matrix"
$ws3.Move($wb.Worksheets.Item(3))

$ws3.Cells.Item(1,1).Value2 = "RISK MATRIX — Likelihood vs Impact"
$ws3.Cells.Item(1,1).Font.Bold = $true; $ws3.Cells.Item(1,1).Font.Size = 14
$ws3.Cells.Item(1,1).Font.Color = $colWhite
$ws3.Range("A1:G1").Merge(); $ws3.Range("A1:G1").Interior.Color = $colHeader; $ws3.Range("A1:G1").HorizontalAlignment = 3

$matHdr = @("ID","Title","Likelihood","Impact","Risk Score","Fix Priority","Effort to Fix")
for ($c=1; $c -le 7; $c++) {
    $ws3.Cells.Item(2,$c).Value2 = $matHdr[$c-1]
    $ws3.Cells.Item(2,$c).Font.Bold = $true; $ws3.Cells.Item(2,$c).Font.Color = $colWhite
    $ws3.Cells.Item(2,$c).Interior.Color = $colHeader; $ws3.Cells.Item(2,$c).HorizontalAlignment = 3
    $ws3.Cells.Item(2,$c).WrapText = $true
}

$matrixData = @(
    @("C-1","Hardcoded TOTP Secret","Medium","Critical","CRITICAL","2 — Urgent","High — Provisioning redesign"),
    @("C-2","Hardcoded 3DES Master Key","Low","Critical","HIGH","3 — High","Very High — Payment processor coordination"),
    @("C-3","Hardcoded Developer PIN","Very High","Critical","CRITICAL","1 — Immediate","Trivial — 1 line change"),
    @("H-4","JWT Not Signature-Validated","Low","High","MEDIUM","4","High — Needs server public key"),
    @("H-5","Raw SQL Injection Surface","Low","High","LOW","5","Medium — Parameterize callers"),
    @("H-6","No TLS Certificate Pinning","Medium","High","HIGH","3","Medium — Pin server cert"),
    @("H-7","API Base URL Overridable","Very High","High","CRITICAL","1 — Immediate","Low — Restrict write access"),
    @("H-8","PII Logged in Plaintext","High","High","HIGH","2 — Urgent","Low — Mask log output"),
    @("H-9","PDB Symbols in Release Build","High","High","HIGH","1 — Immediate","Trivial — csproj 5 lines"),
    @("H-10","DPAPI LocalMachine + Hardcoded Entropy","Low","High","MEDIUM","3","Medium — Scope change + deployment"),
    @("H-11","Device Token Sent Twice","Medium","Medium","MEDIUM","4","Trivial — 1 line removal"),
    @("M-12","test run.bat Ships to Production","High","Low","MEDIUM","1 — Immediate","Trivial — Remove Content tag"),
    @("M-13","Settings App Has No Login","High","Medium","HIGH","4","High — Auth layer needed"),
    @("M-14","POS Script Shell Injection","Low","High","MEDIUM","5","Medium — Quoting / escaping"),
    @("M-15","DEV_MODE = true in Production","Very High","Medium","HIGH","1 — Immediate","Trivial — 1 character"),
    @("M-16","Console.WriteLine PIN Pad Data","Low","Medium","LOW","4","Low — Replace with Log.Debug"),
    @("M-17","SQLite Unencrypted","High","Medium","HIGH","4","High — Dependency change needed"),
    @("M-18","No ACLs on ProgramData Dirs","High","Medium","HIGH","4","Medium — Install script change"),
    @("M-19","Raw Exceptions Shown to Users","High","Low","MEDIUM","3","Low — Friendly message wrapper"),
    @("M-20","Settings.csproj Missing DebugType","High","Medium","HIGH","1 — Immediate","Trivial — csproj change"),
    @("M-21","Unmaintained NuGet Package (2014)","Low","Medium","LOW","5","High — Dependency change"),
    @("M-22","Log Config World-Writable","Medium","High","HIGH","3","Low — Set ACL on create"),
    @("L-23","Dead Public Static Service URL","Low","Low","LOW","5","Trivial — Mark private"),
    @("L-24","Unquoted Batch Args","Low","Low","LOW","4","Trivial — Add quotes"),
    @("L-25","Static serialPort Race Condition","Very Low","Medium","LOW","4","Low — Instance fields"),
    @("L-26","Static Timeout Race Condition","Very Low","Medium","LOW","4","Low — Volatile/Interlocked"),
    @("L-27","USB VID/PID Exposed in Config","High","Low","LOW","5","Low — Informational only"),
    @("L-28","No Max Length on Phone Input","Low","Low","LOW","4","Trivial — 1 line"),
    @("L-29","UNC Path NTLM Capture Risk","Low","Medium","LOW","4","Trivial — Path validation"),
    @("L-30","Error Log Exposes Internals","Low","Low","LOW","5","Low — Sanitize export"),
    @("L-31","Duplicate CredentialManager","Low","Low","LOW","5","Low — Consolidate classes")
)

$riskBg = @{ CRITICAL=$colLtRed; HIGH=$colLtOrg; MEDIUM=$colLtYlw; LOW=$colLtGrn }
$riskFg = @{ CRITICAL=0x0000AA; HIGH=0x003399; MEDIUM=0x006600; LOW=0x005500 }

$r = 3
foreach ($m in $matrixData) {
    $id = $m[0]; $risk = $m[4]
    $bgc = $riskBg[$risk]
    for ($c=1; $c -le 7; $c++) {
        $cell = $ws3.Cells.Item($r,$c)
        $cell.Value2 = $m[$c-1]; $cell.Interior.Color = $bgc
        $cell.WrapText = $true; $cell.Font.Size = 9
    }
    $ws3.Cells.Item($r,1).Font.Bold = $true; $ws3.Cells.Item($r,1).HorizontalAlignment = 3
    $ws3.Cells.Item($r,4).Font.Bold = $true; $ws3.Cells.Item($r,4).HorizontalAlignment = 3
    $ws3.Cells.Item($r,5).Font.Bold = $true; $ws3.Cells.Item($r,5).HorizontalAlignment = 3
    $ws3.Cells.Item($r,5).Font.Color = $riskFg[$risk]
    $r++
}

$ws3.Columns.Item(1).ColumnWidth = 7; $ws3.Columns.Item(2).ColumnWidth = 38
$ws3.Columns.Item(3).ColumnWidth = 14; $ws3.Columns.Item(4).ColumnWidth = 12
$ws3.Columns.Item(5).ColumnWidth = 12; $ws3.Columns.Item(6).ColumnWidth = 18
$ws3.Columns.Item(7).ColumnWidth = 35
$ws3.Rows.Item(3).Select() | Out-Null; $excel.ActiveWindow.FreezePanes = $true

# ── Save ──────────────────────────────────────────────────────────────────────
$wb.SaveAs($outputPath, 51)
$wb.Close($false)
$excel.Quit()
[System.Runtime.Interopservices.Marshal]::ReleaseComObject($excel) | Out-Null

Write-Host "SUCCESS: $outputPath"