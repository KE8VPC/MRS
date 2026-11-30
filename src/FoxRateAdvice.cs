namespace MRS;

// Advisory only: Fox Hunt never blocks or changes the rate. A narrowband target does not need a wide
// capture; a wide one costs CPU on the shared receive path (note 17) and makes the ADC INPUT evidence
// describe many MHz, so a strong signal elsewhere can flag overload and exclude points (note 19).
internal static class FoxRateAdvice
{
    internal const int SuggestedRate = 2400000;
    internal const double NarrowbandFilterHz = 200000;
    internal static string? For(FoxScope scope)
    {
        if (scope.Rate <= SuggestedRate || scope.FilterHz > NarrowbandFilterHz) return null;
        return $"Tip: this hunt captures {scope.Rate / 1e6:0.###} MS/s for a {scope.FilterHz / 1000:0.#} kHz signal. 2.4 MS/s is enough, uses less CPU, and keeps the ADC INPUT check on a narrower slice, so strong signals elsewhere are less likely to flag overload and drop points. Set the rate before starting; a rate change needs a new log.";
    }
}

internal static class FoxRateAdviceTests
{
    internal static void Run(Action<bool,string> check)
    {
        FoxScope Scope(int rate, double filter) => new("test", "HackRF", 774306250, "NFM", filter, 0, rate, 774556250, rate * .9, 0, 0);
        string? wide = FoxRateAdvice.For(Scope(9600000, 12500));
        check(wide != null && wide.Contains("9.6 MS/s") && wide.Contains("2.4 MS/s"), "Fox Hunt advises 2.4 MS/s for a narrowband target captured at 9.6 MS/s");
        check(FoxRateAdvice.For(Scope(2400000, 12500)) == null, "Fox Hunt gives no rate advice at 2.4 MS/s");
        check(FoxRateAdvice.For(Scope(9600000, 6000000)) == null, "Fox Hunt gives no rate advice for a wideband target that needs the capture");
    }
}
