namespace MRS;
// 0.60.0 (owner, Dec 16): HackRF tunes below its rated 1 MHz (AM 530-990 kHz) with a reduced-sensitivity warning.
internal static class HackRfLowRangeTests
{
    internal static void Run(Action<bool, string> check)
    {
        var hackRf = ReceiverCapabilities.HackRf;
        check(hackRf.CanTune(530000) && hackRf.CanTune(1000000) && !hackRf.CanTune(99999) && hackRf.CanTune(6000000000) && !hackRf.CanTune(6000000001),
            "HackRF tunes 0.1-6000 MHz (AM 530 kHz allowed)");
        check(ReceiverCapabilities.RangeNote(530000, true)?.Contains("rated range") == true && ReceiverCapabilities.RangeNote(1000000, true) == null && ReceiverCapabilities.RangeNote(530000, false) == null,
            "Below 1 MHz on HackRF carries the outside-rated-range warning; other receivers and 1 MHz+ do not");
        check(!ReceiverCapabilities.Rtl.CanTune(530000) && ReceiverCapabilities.Rtl.MinimumHz == 25000000, "RTL-SDR quadrature limits are unchanged");
        var station = new ChannelSettings(530000, "AM", 10000);
        check(new CaptureOffset(true, 2500).Center(station, 9600000) == 3030000, "AM 530 kHz with a +2500 kHz HackRF offset captures at 3.03 MHz");
        check(BroadcastChannels.Am[0].Label.Contains("below 1 MHz") && BroadcastChannels.Am.First(c => c.Hz == 1000000).Label == "1000 kHz", "Broadcast AM list marks channels below 1 MHz");
    }
}
