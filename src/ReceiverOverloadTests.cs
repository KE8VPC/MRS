namespace MRS;
// 0.61.0 (owner, Dec 17): Receiver panel overload warning with gain advice.
internal static class ReceiverOverloadTests
{
    internal static void Run(Action<bool, string> check)
    {
        var ok = new ReceiverInputLevel(-30, -14, 0, 0, 1000, 0);
        var high = new ReceiverInputLevel(-12, -2, 0, 0, 1000, 0);
        var clip = new ReceiverInputLevel(-10, 0, .5, 0, 1000, 5);
        check(!ReceiverOverload.Evaluate(ok, false, true, false, 40, 40).High && ReceiverOverload.Evaluate(ok, false, true, false, 40, 40).Text.StartsWith("ADC input OK"), "Input OK below -3 dBFS without clipping");
        var amp = ReceiverOverload.Evaluate(clip, false, true, true, 40, 40);
        check(amp.High && amp.Text.Contains("CLIPPING") && amp.Text.Contains("RF amp off"), "Clipping with the RF amp on advises turning the amp off first");
        var lna = ReceiverOverload.Evaluate(high, false, true, false, 40, 40);
        check(lna.High && lna.Text.Contains("HIGH") && lna.Text.Contains("Lower LNA (now 40 dB)"), "High input with the amp off advises lowering LNA");
        check(ReceiverOverload.Evaluate(high, false, false, false, 0, 0).Text.Contains("RF gain"), "RTL-SDR advice is to lower RF gain");
        check(ReceiverOverload.Evaluate(new(-15, -5, 0, 0, 1000, 0), true, true, false, 40, 40).High && !ReceiverOverload.Evaluate(new(-15, -7, 0, 0, 1000, 0), true, true, false, 40, 40).High,
            "Warning holds until the peak falls below -6 dBFS (no flicker)");
    }
}
