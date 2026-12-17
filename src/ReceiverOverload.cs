using System.Windows;
using System.Windows.Media;
namespace MRS;

// 0.61.0 (owner, Dec 17): "RF amp makes signals weaker" was front-end overload. The Receiver panel now shows the same ADC
// input evidence Fox Hunt uses (peak dBFS, I/Q components at the rails) and says which gain to lower first.
internal static class ReceiverOverload
{
    internal sealed record Advice(bool High, string Text);

    /// <summary>Thresholds as Fox Hunt (FoxOverload): high at peak >= -3 dBFS or any clipping; clears below -6 dBFS.</summary>
    internal static Advice Evaluate(ReceiverInputLevel level, bool previous, bool hackRf, bool amp, int lna, int vga)
    {
        bool high = FoxOverload.State(level, previous);
        string peak = $"peak {level.PeakDb:0.0} dBFS";
        if (!high) return new(false, $"ADC input OK · {peak}" + (amp && level.PeakDb > -10 ? " · RF amp on: watch the noise floor; turn it off if signals get weaker." : ""));
        string what = level.RailComponents > 0 ? "CLIPPING" : "HIGH";
        string fix = !hackRf ? "Lower the RF gain until this clears." :
            amp ? "Turn the RF amp off first (it amplifies the whole band ahead of everything else), then lower LNA if needed." :
            lna > 16 ? $"Lower LNA (now {lna} dB) in 8 dB steps until this clears; raise VGA instead if signals get too quiet." :
            vga > 20 ? $"Lower VGA (now {vga} dB) until this clears." :
            "Very strong nearby signal: use a filter, a smaller antenna or move the antenna.";
        return new(true, $"ADC input {what} · {peak}: strong signals are overloading the receiver, so weak signals get weaker and the noise floor rises. {fix}");
    }
}

public partial class MainWindow
{
    private bool receiverInputHigh;
    private void RefreshInputWarning()
    {
        var level = System.Threading.Volatile.Read(ref receiver.InputLevel);
        if (!rfMode || receiver.IsReplay || level == null || Environment.TickCount64 - level.Tick > 1500 || Environment.TickCount64 < level.Tick)
        { receiverInputHigh = false; ReceiverInputStatus.Visibility = Visibility.Collapsed; return; }
        var gain = receiver.IsHackRf ? HackRfGain.Decode(receiver.AppliedGain) : null;
        var advice = ReceiverOverload.Evaluate(level, receiverInputHigh, receiver.IsHackRf, gain?.Amplifier == true, gain?.Lna ?? 0, gain?.Vga ?? 0);
        receiverInputHigh = advice.High;
        ReceiverInputStatus.Text = advice.Text;
        ReceiverInputStatus.Foreground = advice.High ? Brushes.Gold : ClaudeTheme.Hex("#9EB1C9");
        ReceiverInputStatus.Visibility = Visibility.Visible;
    }
}
