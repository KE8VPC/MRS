namespace MRS;
// 0.60.0 (owner, Dec 16): one Squelch slider = dB above the measured noise floor; Hold level keeps a fixed threshold.
internal static class SquelchModelTests
{
    internal static void Run(Action<bool, string> check)
    {
        check(SquelchText.Label(0, false).Contains("open") && SquelchText.Label(5, false).Contains("weak") && SquelchText.Label(9, false).Contains("normal")
              && SquelchText.Label(15, false).Contains("strong") && SquelchText.Label(9, true).Contains("Hold"), "Squelch slider labels: open, weak signals, normal, strong only, hold level");
        check(SquelchText.Migrate(-35, -41.7) == 6.5 && SquelchText.Migrate(-60, -41.7) == 3 && SquelchText.Migrate(0, -90) == 30,
            "Old manual RF threshold converts to a 3-30 dB gap above the measured floor");
        var options = new ActivityOptions(MarginDb: 11).Normalize();
        check(options.SquelchModel == 0 && options.MarginDb == 11 && (options with { SquelchModel = 1 }).SquelchModel == 1, "Squelch model version is stored with the activity options");
    }
}
