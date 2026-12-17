namespace MRS;

internal sealed record ReceiverCapabilities(string Model, long MinimumHz, long MaximumHz, IReadOnlyList<int> SampleRates, IqSampleFormat Format)
{
    internal bool CanTune(long hz) => hz >= MinimumHz && hz <= MaximumHz;
    // 0.60.0 (owner, Dec 16): HackRF may tune below its rated 1 MHz (AM 530-990 kHz) with a reduced-sensitivity warning.
    internal const long HackRfRatedMinimumHz = 1000000;
    internal static string? RangeNote(long hz, bool hackRf) => hackRf && hz > 0 && hz < HackRfRatedMinimumHz ? "outside HackRF rated range (1 MHz) - reduced sensitivity" : null;
    internal string RangeText => $"{MinimumHz / 1e6:0.###}-{MaximumHz / 1e6:0.###} MHz";
    internal static ReceiverCapabilities HackRf { get; } = new("HackRF", 100000, 6000000000,
        Array.AsReadOnly(new[] { 2400000, 9600000, 19200000, 20000000 }), IqSampleFormat.Unsigned8);
    internal static bool SupportsDspRate(int rate) => Rtl.SampleRates.Contains(rate) || HackRf.SampleRates.Contains(rate);
    // Validated choices for the current adapter, not application-wide limits.
    internal static ReceiverCapabilities Rtl { get; } = new("RTL-SDR", 25000000, 1750000000,
        Array.AsReadOnly(new[] { 240000, 960000, 1920000, 2400000, 3200000 }), IqSampleFormat.Unsigned8);
}

