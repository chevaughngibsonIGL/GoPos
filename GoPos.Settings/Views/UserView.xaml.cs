namespace GoPos.Settings.Views;

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using GoPos.Data;

public partial class UserView : UserControl
{
    public UserView() => InitializeComponent();

    // Called by MainWindow whenever this view becomes visible
    public async void Refresh() => await LoadAsync();

    private async Task LoadAsync()
    {
        var (loggedInUser, sessions) = await Task.Run(() =>
        {
            var session    = new UserSession();
            var user       = session.GetLoggedInUser();
            var rawSessions = LoadSessionRows(session);
            return (user, rawSessions);
        });

        UpdateSessionStatus(loggedInUser);
        SessionGrid.ItemsSource = sessions;
    }

    private static List<SessionRow> LoadSessionRows(UserSession session)
    {
        // We use a raw query to read all rows from the UserSession table
        var rows = new List<SessionRow>();
        try
        {
            using var reader = AppStorage.Instance.RawQuery(
                "SELECT Username, IsLoggedIn, DateCreated, DateModified FROM UserSession ORDER BY ID DESC;")!;
            while (reader.Read())
            {
                rows.Add(new SessionRow
                {
                    Username     = reader["Username"].ToString()     ?? string.Empty,
                    IsLoggedIn   = reader["IsLoggedIn"].ToString()   == "1" ? "Yes" : "No",
                    DateCreated  = reader["DateCreated"].ToString()  ?? string.Empty,
                    DateModified = reader["DateModified"].ToString() ?? string.Empty,
                });
            }
        }
        catch { /* suppress — grid simply stays empty */ }
        return rows;
    }

    private void UpdateSessionStatus(string? loggedInUser)
    {
        if (string.IsNullOrWhiteSpace(loggedInUser))
        {
            SessionUserLabel.Text     = "No active session";
            SessionStatusLabel.Text   = "No cashier is currently logged in.";
            SessionStatusBox.Background  = new SolidColorBrush(Color.FromRgb(248, 250, 252));
            SessionStatusBox.BorderBrush = (Brush)FindResource("BorderBrush");
            SessionDot.Fill           = (Brush)FindResource("TextMuted");
            ForceLogoutBtn.Visibility = Visibility.Collapsed;
        }
        else
        {
            SessionUserLabel.Text   = loggedInUser;
            SessionStatusLabel.Text = "Session active — expires 30 minutes after last activity.";
            SessionStatusBox.Background  = new SolidColorBrush(Color.FromRgb(240, 253, 244));
            SessionStatusBox.BorderBrush = new SolidColorBrush(Color.FromRgb(187, 247, 208));
            SessionDot.Fill         = (Brush)FindResource("SuccessBrush");
            ForceLogoutBtn.Visibility = Visibility.Visible;
        }
    }

    // ── Login ────────────────────────────────────────────────────────────────

    /*private async void Login_Click(object sender, RoutedEventArgs e)
    {
        var username = LoginUsername.Text.Trim();
        if (string.IsNullOrWhiteSpace(username))
        {
            ShowStatus("Username is required.", isError: true);
            return;
        }

        await Task.Run(() =>
        {
            var session = new UserSession();
            session.UpdateSession(username, isLoggedIn: true);
        });

        LoginUsername.Clear();
        await LoadAsync();
        ShowStatus($"'{username}' logged in.");
    }*/

    // ── Force logout ─────────────────────────────────────────────────────────

    private async void ForceLogout_Click(object sender, RoutedEventArgs e)
    {
        var user = SessionUserLabel.Text;
        if (string.IsNullOrWhiteSpace(user) || user == "No active session") return;

        var confirm = MessageBox.Show(
            $"Force logout '{user}'?",
            "Confirm",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (confirm != MessageBoxResult.Yes) return;

        await Task.Run(() =>
        {
            var session = new UserSession();
            session.UpdateSession(user, isLoggedIn: false);
        });

        await LoadAsync();
        ShowStatus($"'{user}' has been logged out.");
    }

    // ── Refresh ──────────────────────────────────────────────────────────────

    private async void RefreshSession_Click(object sender, RoutedEventArgs e)
        => await LoadAsync();

    // ── Status ───────────────────────────────────────────────────────────────

    private async void ShowStatus(string message, bool isError = false)
    {
        StatusText.Text = message;
        StatusBanner.Background = isError
            ? (Brush)FindResource("ErrorBrush")
            : (Brush)FindResource("SuccessBrush");
        StatusBanner.Visibility = Visibility.Visible;
        await Task.Delay(3000);
        StatusBanner.Visibility = Visibility.Collapsed;
    }

    // ── Grid row model ───────────────────────────────────────────────────────

    private sealed class SessionRow
    {
        public string Username     { get; init; } = string.Empty;
        public string IsLoggedIn   { get; init; } = string.Empty;
        public string DateCreated  { get; init; } = string.Empty;
        public string DateModified { get; init; } = string.Empty;
    }
}
