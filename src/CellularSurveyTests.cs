namespace MRS;
// 0.60.0 (owner, Dec 16): wideband carriers must be found as one range with their width; narrow spurs must not be reported as carriers.
internal static class CellularSurveyTests
{
    internal const long Center = 881500000; internal const int Rate = 20000000, Bins = 8192;
    /// <summary>Synthetic 850 downlink capture like the owner's Dec 16 live view: a 10 MHz carrier 880-890 MHz plus HackRF-style spurs.</summary>
    internal static float[] Synthetic(bool carrier)
    {
        double step = (double)Rate / Bins, origin = Center - Rate / 2.0;
        var s = new float[Bins];
        for (int n = 0; n < Bins; n++)
        {
            double hz = origin + n * step;
            s[n] = -70f + (float)(3 * Math.Sin(n * 1.7) * Math.Cos(n * .31)); // deterministic "noise"
            if (carrier && hz >= 880000000 && hz < 890000000) s[n] += 15;
        }
        s[(int)Math.Round((887500000 - origin) / step)] = -30; // spur inside the carrier
        s[(int)Math.Round((878000000 - origin) / step)] = -30; // spur outside it
        s[(int)Math.Round((873600000 - origin) / step)] = -36;
        return s;
    }
    internal static void Run(Action<bool, string> check)
    {
        var band = CellularActivity.Bands.First(b => b.Name == "Cellular 850 downlink");
        var now = DateTimeOffset.UtcNow;
        var map = new CellularBandMap(band) { MarginDb = 8 };
        check(map.Update(Synthetic(true), Center, Rate, Rate, now) && map.Carriers.Count == 1, "Cellular survey reports one 10 MHz downlink carrier, not a list of spurs");
        var c = map.Carriers[0];
        check(Math.Abs(c.LowHz - 880000000) <= 100000 && Math.Abs(c.HighHz - 890000000) <= 100000 && Math.Abs(c.WidthHz - 10000000) <= 200000 && c.OverFloorDb is > 10 and < 20,
            $"Carrier edges and width at 100 kHz resolution ({c.Range}, {c.Width}, {c.OverFloor})");
        check(map.SpurCount == 2, $"Narrow spikes outside carriers are counted separately as likely spurs ({map.SpurCount})");
        check(map.Coverage is > .75 and < .85 && Math.Abs(map.Floor - -70) < 3, $"Coverage and floor reflect the captured part of the band ({map.Coverage:P0}, {map.Floor:0.0} dB)");
        var quiet = new CellularBandMap(band) { MarginDb = 8 };
        check(quiet.Update(Synthetic(false), Center, Rate, Rate, now) && quiet.Carriers.Count == 0 && quiet.SpurCount == 3, $"Spurs alone never become carriers ({quiet.Carriers.Count} carriers, {quiet.SpurCount} spikes)");
        check(!new CellularBandMap(band).Update(Synthetic(true), 145000000, Rate, Rate, now), "Survey ignores captures outside the band");
        var sweep = CellularBandMap.SweepCenters(band, 15000000);
        check(sweep.Length == 2 && sweep[0] - 13500000 / 2 <= 869000000 && sweep[^1] + 13500000 / 2 >= 894000000 && CellularBandMap.SweepCenters(band, 30000000).Length == 1,
            "Band sweep steps a 25 MHz band in two overlapping captures, one when it fits");
        check(map.Csv().Split('\n')[1].StartsWith("\"Cellular 850 downlink\",880.0") && map.History.Count == 1, "Carrier table exports to CSV and history records each update");
    }
}
