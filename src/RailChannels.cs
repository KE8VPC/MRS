namespace MRS;
// 0.63.0 (owner, Dec 20): AAR railroad channel list for the Railroad tab.
// AAR 07 = 160.215 MHz ... AAR 97 = 161.565 MHz in 15 kHz steps (AREMA MP 22.01.01 / AAR S-9556 channel plan,
// RadioReference "Railroads / Railroad Operations"; reviewed 2026-12-20). Railroads now use narrowband FM (12.5 kHz).
internal sealed record RailChannel(string Label, long Hz) { public override string ToString() => Label; }
internal static class RailChannels
{
    internal static long AarHz(int channel) => channel is >= 7 and <= 97 ? 160215000L + (channel - 7) * 15000L : throw new ArgumentOutOfRangeException(nameof(channel));
    internal static RailChannel[] Standard() =>
        Enumerable.Range(7, 91).Select(n => new RailChannel($"AAR {n:00} · {AarHz(n) / 1e6:0.000} MHz", AarHz(n)))
            .Concat([new("DPU · 452.9250 MHz", 452925000), new("DPU · 457.9250 MHz", 457925000)]).ToArray();
}
internal static class RailChannelTests
{
    internal static void Run(Action<bool, string> check)
    {
        var all = RailChannels.Standard();
        check(RailChannels.AarHz(7) == 160215000 && RailChannels.AarHz(8) == 160230000 && RailChannels.AarHz(97) == 161565000 && all.Length == 93 && all.Count(c => c.Label.StartsWith("AAR")) == 91,
            "AAR channels 07-97 run 160.215-161.565 MHz in 15 kHz steps (AAR 08 = 160.230, the CSX detector channel) plus two DPU channels");
        var cycle = new RailAutoCycle { EotMs = 300_000, HotDwellMs = 5000 }; cycle.Start(1000);
        bool dwell = cycle.Step(2000, 1500, 0) == null && cycle.Step(6000, 1500, 0) == null && cycle.Step(7001, 1500, 0) == RailAutoCycle.Stage.Eot;
        bool back = cycle.Step(200_000, 1500, 100_000) == null && cycle.Step(400_001, 1500, 100_000) == RailAutoCycle.Stage.Hot;
        check(dwell && back, "Auto-tracking stays on HOT 5 s after the first HOT, then EOT; returns to HOT after 5 min without EOT");
    }
}
