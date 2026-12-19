using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MRS;

// 0.59.0 (owner, Dec 16): alert sounds for watched talkgroups, radio IDs and railroad units.
// Tick "Alert" on a row in IDs or Railroad > Units heard. One alert per call line / per train pass; also logged.
// 0.62.0 (owner, Dec 19): MRS plays its own tones through the MRS audio output (no Windows system sounds) and shows an
// in-app alert banner; optional taskbar flash when MRS is not in front.
internal sealed record AlertSettings(string Sound = "Chime", bool RailNewPass = false, double Volume = .6, bool Flash = true);

public partial class MainWindow
{
    internal static readonly string[] AlertSoundNames = ["Chime", "Two-tone", "Beep", "Urgent", "Off (banner only)"];
    /// <summary>Maps 0.59-0.61 Windows sound names to the internal tones.</summary>
    internal static string MigrateSound(string? name) => name switch { "Exclamation" => "Two-tone", "Critical stop" => "Urgent", "Off (log only)" => "Off (banner only)", { } n when AlertSoundNames.Contains(n) => n, _ => "Chime" };
    private readonly ListBox alertHistory = new() { Height = 90, Background = ClaudeTheme.Hex("#101722"), Foreground = ClaudeTheme.Hex("#E4EDF8"), BorderBrush = ClaudeTheme.Hex("#35445B"), Margin = new(4, 2, 4, 4), ToolTip = "Recent alerts (newest first)." };
    private AlertSettings alertSettings = new();
    private readonly Dictionary<string, long> alertLast = [];
    private readonly TextBlock alertStatus = new() { Foreground = Brushes.Gold, TextWrapping = TextWrapping.Wrap, Margin = new(0, 2, 0, 2) };
    private string lastAlertText = ""; private long lastAlertAt;
    private string AlertFile => Path.Combine(dataFolder, "alerts.json");

    private void LoadAlertSettings()
    {
        try { if (File.Exists(AlertFile)) alertSettings = JsonSerializer.Deserialize<AlertSettings>(File.ReadAllText(AlertFile)) ?? new(); }
        catch (Exception ex) { Log("Alert settings: " + ex.Message); }
        alertSettings = alertSettings with { Sound = MigrateSound(alertSettings.Sound), Volume = double.IsFinite(alertSettings.Volume) ? Math.Clamp(alertSettings.Volume, 0, 1) : .6 };
    }
    private void SaveAlertSettings() { try { AtomicFile.WriteAllText(AlertFile, JsonSerializer.Serialize(alertSettings)); } catch (Exception ex) { Log("Alert settings: " + ex.Message); } }

    private UIElement AlertSoundPicker()
    {
        var row = new WrapPanel();
        row.Children.Add(new TextBlock { Text = "Alert sound", Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center, Margin = new(4) });
        var pick = new ComboBox { ItemsSource = AlertSoundNames, SelectedItem = alertSettings.Sound, Width = 130, ToolTip = "Played when a talkgroup, radio ID or railroad unit with Alert ticked is heard" };
        pick.SelectionChanged += (_, _) => { if (pick.SelectedItem is string s) { alertSettings = alertSettings with { Sound = s }; SaveAlertSettings(); } };
        var volume = new Slider { Minimum = 0, Maximum = 1, Value = alertSettings.Volume, Width = 110, VerticalAlignment = VerticalAlignment.Center, Margin = new(6, 4, 0, 4), ToolTip = "Alert volume (MRS audio output; independent of Windows system sounds)" };
        volume.ValueChanged += (_, _) => { alertSettings = alertSettings with { Volume = volume.Value }; SaveAlertSettings(); };
        var flash = new CheckBox { Content = "Flash taskbar", IsChecked = alertSettings.Flash, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center, Margin = new(8, 4, 4, 4), ToolTip = "Flash the MRS taskbar button when an alert arrives and MRS is not in front." };
        flash.Checked += (_, _) => { alertSettings = alertSettings with { Flash = true }; SaveAlertSettings(); }; flash.Unchecked += (_, _) => { alertSettings = alertSettings with { Flash = false }; SaveAlertSettings(); };
        var test = new Button { Content = "Test", Foreground = Brushes.Black, Padding = new(8, 2, 8, 2), Margin = new(6, 4, 6, 4) };
        test.Click += (_, _) => { PlayAlertSound(); ShowAlertBanner("Test alert"); };
        row.Children.Add(pick); row.Children.Add(new TextBlock { Text = "Volume", Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center, Margin = new(8, 4, 0, 4) }); row.Children.Add(volume); row.Children.Add(flash); row.Children.Add(test); row.Children.Add(alertStatus);
        var box = new StackPanel(); box.Children.Add(row); box.Children.Add(alertHistory);
        return box;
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
        alertHistory.Items.Insert(0, $"{DateTime.Now:HH:mm:ss}  {text}"); while (alertHistory.Items.Count > 50) alertHistory.Items.RemoveAt(alertHistory.Items.Count - 1);
        PlayAlertSound(); ShowAlertBanner(text);
    }

    private void PlayAlertSound()
    {
        if (alertSettings.Sound.StartsWith("Off", StringComparison.Ordinal) || alertSettings.Volume <= 0) return;
        AlertPlayer.Play(AlertTone.Pcm16(alertSettings.Sound, alertSettings.Volume), (OutputDevices.SelectedItem as OutputEndpoint)?.Id, msg => Dispatcher.BeginInvoke(() => Log("Alert sound: " + msg)));
    }

    private System.Windows.Controls.Primitives.Popup? alertPopup;
    private System.Windows.Threading.DispatcherTimer? alertPopupTimer;
    private void ShowAlertBanner(string text)
    {
        var label = new TextBlock { Text = $"ALERT {DateTime.Now:HH:mm:ss}\n{text}", Foreground = ClaudeTheme.Hex("#1B1400"), FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, MaxWidth = 380 };
        var border = new Border { Background = Brushes.Gold, BorderBrush = ClaudeTheme.Hex("#8A6D00"), BorderThickness = new(1), CornerRadius = new(6), Padding = new(12, 8, 12, 8), Child = label, Cursor = System.Windows.Input.Cursors.Hand, ToolTip = "Click to close" };
        alertPopup ??= new System.Windows.Controls.Primitives.Popup { PlacementTarget = this, Placement = System.Windows.Controls.Primitives.PlacementMode.Relative, StaysOpen = true, AllowsTransparency = true };
        alertPopup.Child = border; alertPopup.HorizontalOffset = Math.Max(0, ActualWidth - 420); alertPopup.VerticalOffset = 70;
        border.MouseLeftButtonUp += (_, _) => alertPopup.IsOpen = false;
        alertPopup.IsOpen = IsVisible && WindowState != WindowState.Minimized;
        alertPopupTimer ??= new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
        alertPopupTimer.Stop(); alertPopupTimer.Tick -= CloseAlertBanner; alertPopupTimer.Tick += CloseAlertBanner; alertPopupTimer.Start();
        if (alertSettings.Flash && !IsActive) TaskbarFlash.Flash(this);
    }
    private void CloseAlertBanner(object? sender, EventArgs e) { alertPopupTimer?.Stop(); if (alertPopup != null) alertPopup.IsOpen = false; }

    // Recent alert text for a status line (shown for 60 s).
    private string RecentAlert(string prefix) => lastAlertText.StartsWith(prefix, StringComparison.Ordinal) && Environment.TickCount64 - lastAlertAt < 60_000 ? " · Alert: " + lastAlertText : "";
}

/// <summary>Alert tones generated in code (48 kHz mono, 16-bit), so no Windows sound scheme is needed.</summary>
internal static class AlertTone
{
    internal const int Rate = 48000;
    private static IEnumerable<(double Hz, double Seconds)> Notes(string name) => name switch
    {
        "Two-tone" => [(660, .15), (880, .15), (660, .15), (880, .15)],
        "Beep" => [(1000, .25)],
        "Urgent" => [(1400, .12), (0, .06), (1400, .12), (0, .06), (1400, .12)],
        _ => [(880, .18), (1320, .35)]
    };
    internal static short[] Pcm16(string name, double volume)
    {
        var samples = new List<short>(Rate);
        double amp = Math.Clamp(volume, 0, 1) * .5 * short.MaxValue;
        foreach (var (hz, seconds) in Notes(name))
        {
            int n = (int)(seconds * Rate), fade = Rate / 200;
            for (int i = 0; i < n; i++)
            {
                double env = Math.Min(1, Math.Min(i, n - 1 - i) / (double)fade) * (name == "Chime" ? Math.Exp(-3.0 * i / n) : 1);
                samples.Add(hz <= 0 ? (short)0 : (short)Math.Round(amp * env * Math.Sin(2 * Math.PI * hz * i / Rate)));
            }
        }
        return samples.ToArray();
    }
}

/// <summary>Plays alert PCM on the MRS output endpoint (or the default playback device) with NAudio WASAPI, then disposes.</summary>
internal static class AlertPlayer
{
    internal static void Play(short[] pcm, string? endpointId, Action<string> error)
    {
        if (pcm.Length == 0) return;
        Task.Run(() =>
        {
            NAudio.CoreAudioApi.MMDeviceEnumerator? devices = null; NAudio.CoreAudioApi.MMDevice? device = null; NAudio.Wave.WasapiOut? output = null;
            try
            {
                devices = new NAudio.CoreAudioApi.MMDeviceEnumerator();
                try { device = endpointId != null ? devices.GetDevice(endpointId) : null; } catch (Exception) { device = null; }
                device ??= devices.GetDefaultAudioEndpoint(NAudio.CoreAudioApi.DataFlow.Render, NAudio.CoreAudioApi.Role.Multimedia);
                var bytes = new byte[pcm.Length * 2]; Buffer.BlockCopy(pcm, 0, bytes, 0, bytes.Length);
                var stream = new NAudio.Wave.RawSourceWaveStream(new MemoryStream(bytes), new NAudio.Wave.WaveFormat(AlertTone.Rate, 16, 1));
                output = new NAudio.Wave.WasapiOut(device, NAudio.CoreAudioApi.AudioClientShareMode.Shared, false, 80);
                output.Init(stream); output.Play();
                var until = Environment.TickCount64 + pcm.Length * 1000L / AlertTone.Rate + 1500;
                while (output.PlaybackState == NAudio.Wave.PlaybackState.Playing && Environment.TickCount64 < until) Thread.Sleep(30);
            }
            catch (Exception ex) { error(ex.Message); }
            finally { output?.Dispose(); device?.Dispose(); devices?.Dispose(); }
        });
    }
}

internal static class TaskbarFlash
{
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct FlashInfo { public uint Size; public IntPtr Hwnd; public uint Flags; public uint Count; public uint Timeout; }
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool FlashWindowEx(ref FlashInfo info);
    internal static void Flash(Window window)
    {
        try
        {
            var hwnd = new System.Windows.Interop.WindowInteropHelper(window).Handle; if (hwnd == IntPtr.Zero) return;
            var info = new FlashInfo { Size = (uint)System.Runtime.InteropServices.Marshal.SizeOf<FlashInfo>(), Hwnd = hwnd, Flags = 3 | 12, Count = 5, Timeout = 0 }; // all + until foreground
            FlashWindowEx(ref info);
        }
        catch (Exception) { }
    }
}

internal static class AlertTests
{
    internal static void Run(Action<bool, string> check)
    {
        check(MainWindow.MigrateSound("Exclamation") == "Two-tone" && MainWindow.MigrateSound("Critical stop") == "Urgent" && MainWindow.MigrateSound("Off (log only)") == "Off (banner only)" && MainWindow.MigrateSound("Beep") == "Beep" && MainWindow.MigrateSound(null) == "Chime",
            "Old Windows alert sound names map to the internal MRS tones");
        var chime = AlertTone.Pcm16("Chime", 1); var quiet = AlertTone.Pcm16("Chime", .25); var urgent = AlertTone.Pcm16("Urgent", 1);
        check(chime.Length == (int)(.18 * AlertTone.Rate) + (int)(.35 * AlertTone.Rate) && chime.Max(s => Math.Abs((int)s)) > 10000 && quiet.Max(s => Math.Abs((int)s)) < chime.Max(s => Math.Abs((int)s)) / 3
              && urgent.Count(s => s == 0) > AlertTone.Rate / 10 && AlertTone.Pcm16("Beep", 0).All(s => s == 0),
            "Internal alert tones are generated in code, scale with the alert volume, and Urgent has silent gaps");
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
