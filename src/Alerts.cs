using System.IO;
using System.Media;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MRS;

// 0.59.0 (owner, Dec 16): alert sounds for watched talkgroups, radio IDs and railroad units.
// Tick "Alert" on a row in IDs or Railroad > Units heard. One alert per call line / per train pass; also logged.
internal sealed record AlertSettings(string Sound = "Chime", bool RailNewPass = false);

public partial class MainWindow
{
    internal static readonly string[] AlertSoundNames = ["Chime", "Exclamation", "Beep", "Critical stop", "Off (log only)"];
    private AlertSettings alertSettings = new();
    private readonly Dictionary<string, long> alertLast = [];
    private readonly TextBlock alertStatus = new() { Foreground = Brushes.Gold, TextWrapping = TextWrapping.Wrap, Margin = new(0, 2, 0, 2) };
    private string lastAlertText = ""; private long lastAlertAt;
    private string AlertFile => Path.Combine(dataFolder, "alerts.json");

    private void LoadAlertSettings()
    {
        try { if (File.Exists(AlertFile)) alertSettings = JsonSerializer.Deserialize<AlertSettings>(File.ReadAllText(AlertFile)) ?? new(); }
        catch (Exception ex) { Log("Alert settings: " + ex.Message); }
        if (!AlertSoundNames.Contains(alertSettings.Sound)) alertSettings = alertSettings with { Sound = "Chime" };
    }
    private void SaveAlertSettings() { try { AtomicFile.WriteAllText(AlertFile, JsonSerializer.Serialize(alertSettings)); } catch (Exception ex) { Log("Alert settings: " + ex.Message); } }

    private UIElement AlertSoundPicker()
    {
        var row = new WrapPanel();
        row.Children.Add(new TextBlock { Text = "Alert sound", Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center, Margin = new(4) });
        var pick = new ComboBox { ItemsSource = AlertSoundNames, SelectedItem = alertSettings.Sound, Width = 130, ToolTip = "Played when a talkgroup, radio ID or railroad unit with Alert ticked is heard" };
        pick.SelectionChanged += (_, _) => { if (pick.SelectedItem is string s) { alertSettings = alertSettings with { Sound = s }; SaveAlertSettings(); } };
        var test = new Button { Content = "Test", Foreground = Brushes.Black, Padding = new(8, 2, 8, 2), Margin = new(6, 4, 6, 4) };
        test.Click += (_, _) => PlayAlertSound();
        row.Children.Add(pick); row.Children.Add(test); row.Children.Add(alertStatus);
        return row;
    }

    internal static bool AlertDue(Dictionary<string, long> last, string key, long now, long minMs)
    {
        if (last.TryGetValue(key, out long t) && now - t < minMs) return false;
        last[key] = now; return true;
    }

    // key: one alert per key within minSeconds (a call line or a train pass uses its own key).
    private void RaiseAlert(string key, string text, int minSeconds = 60)
    {
        long now = Environment.TickCount64;
        if (!AlertDue(alertLast, key, now, minSeconds * 1000L)) return;
        if (alertLast.Count > 2000) alertLast.Clear();
        lastAlertText = text; lastAlertAt = now;
        alertStatus.Text = $"Last alert {DateTime.Now:HH:mm:ss}: {text}";
        Log("Alert: " + text);
        PlayAlertSound();
    }

    private void PlayAlertSound()
    {
        try
        {
            switch (alertSettings.Sound)
            {
                case "Chime": SystemSounds.Asterisk.Play(); break;
                case "Exclamation": SystemSounds.Exclamation.Play(); break;
                case "Beep": SystemSounds.Beep.Play(); break;
                case "Critical stop": SystemSounds.Hand.Play(); break;
            }
        }
        catch (Exception ex) { Log("Alert sound: " + ex.Message); }
    }

    // Recent alert text for a status line (shown for 60 s).
    private string RecentAlert(string prefix) => lastAlertText.StartsWith(prefix, StringComparison.Ordinal) && Environment.TickCount64 - lastAlertAt < 60_000 ? " · Alert: " + lastAlertText : "";
}

internal static class AlertTests
{
    internal static void Run(Action<bool, string> check)
    {
        var last = new Dictionary<string, long>();
        check(MainWindow.AlertDue(last, "tg|5505", 1000, 60_000) && !MainWindow.AlertDue(last, "tg|5505", 30_000, 60_000) && MainWindow.AlertDue(last, "tg|5521", 30_000, 60_000) && MainWindow.AlertDue(last, "tg|5505", 61_001, 60_000),
            "Alerts repeat at most once a minute per key; different keys alert independently");
        var u = new RailUnitEntry { Unit = 4920, Psig = 86, PassMaxPsig = 88, PassMinPsig = 71, Motion = 1, PassStopped = true };
        check(u.PsigText == "86 (low 71)" && u.PsigLevel == "amber" && u.MovingLevel == "amber" && u.Moving.StartsWith("yes"), "Rail units: a 5+ psi drop is amber with the low shown; a stop during the pass marks Moving amber");
        var red = new RailUnitEntry { Unit = 1, Psig = 0, PassMaxPsig = 86, PassMinPsig = 0, Motion = 0 };
        var calm = new RailUnitEntry { Unit = 2, Psig = 87, PassMaxPsig = 89, PassMinPsig = 86, Motion = 1 };
        check(red.PsigLevel == "red" && calm.PsigLevel == "" && calm.PsigText == "87" && calm.MovingLevel == "" && calm.Moving == "yes", "Rail units: below 50 psi is red; steady pressure and no stop stay plain");
    }
}
