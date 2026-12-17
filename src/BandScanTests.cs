namespace MRS;
// 0.61.0 (owner, Dec 17): Broadcast band scan (FM / AM / TV) channel measurement and confirmation rules.
internal static class BandScanTests
{
    private static float[] Spectrum(long center, int rate, int bins, Func<double, float?> at)
    {
        double step = (double)rate / bins, origin = center - rate / 2.0;
        var s = new float[bins];
        for (int n = 0; n < bins; n++) { double hz = origin + n * step; s[n] = at(hz) ?? -80f + (float)(2 * Math.Sin(n * 1.3) * Math.Cos(n * .7)); }
        return s;
    }
    internal static void Run(Action<bool, string> check)
    {
        const int rate = 20000000, bins = 8192;
        // FM: strong 95.5, 101.7, and a weaker "station" on 101.9 right beside 101.7 (HD sideband / image), plus a single-bin spur at 90.1.
        long fmCenter = 98000000;
        var fm = new BandScanAnalyzer("FM");
        double spur = 90100000;
        fm.Add(Spectrum(fmCenter, rate, bins, hz => Math.Abs(hz - 95500000) < 90000 ? -40f : Math.Abs(hz - 101700000) < 90000 ? -50f : Math.Abs(hz - 101900000) < 70000 ? -68f : Math.Abs(hz - spur) < 1300 ? -30f : null), fmCenter, rate, rate);
        var fmFound = fm.Results(10);
        check(fmFound.Length == 3 && fmFound.Any(r => r.Channel.Tuning == 95500 && !r.BesideStronger && r.OverFloorDb > 35) && fmFound.Any(r => r.Channel.Tuning == 101700 && !r.BesideStronger)
              && fmFound.Single(r => r.Channel.Tuning == 101900).BesideStronger && !fmFound.Any(r => r.Channel.Tuning == 90100),
            $"FM scan finds stations, flags one beside a much stronger station, ignores a single-bin spur ({string.Join(", ", fmFound.Select(r => $"{r.Channel.Tuning}{(r.BesideStronger ? "*" : "")}"))})");
        check(fm.MeasuredCount == 100, $"One 20 MS/s capture measures the whole FM band ({fm.MeasuredCount} channels)");
        // AM: one capture placed above the band.
        var am = new BandScanAnalyzer("AM");
        am.Add(Spectrum(3000000, rate, bins, hz => Math.Abs(hz - 1150000) < 2600 ? -45f : null), 3000000, rate, rate);
        var amFound = am.Results(10);
        check(am.MeasuredCount == 118 && amFound.Length == 1 && amFound[0].Channel.Tuning == 1150 && !amFound[0].BesideStronger, "AM scan measures 530-1700 kHz in one capture and finds 1150 kHz");
        // TV: ATSC 1.0 with pilot on RF 16, full-channel energy without pilot on RF 15 (likely ATSC 3.0), RF 17 empty.
        long tvCenter = 485000000;
        var c15 = TvBandPlan.Channels.Single(c => c.Number == 15); var c16 = TvBandPlan.Channels.Single(c => c.Number == 16);
        var tv = new BandScanAnalyzer("TV");
        tv.Add(Spectrum(tvCenter, rate, bins, hz => Math.Abs(hz - c16.Pilot) < 1300 ? -38f : hz > c16.Low + 300000 && hz < c16.High - 300000 ? -60f : hz > c15.Low + 300000 && hz < c15.High - 300000 ? -60f : null), tvCenter, rate, rate);
        var tvFound = tv.Results(6);
        check(tvFound.Length == 2 && tvFound.Single(r => r.Channel.Tuning == 16).Pilot && !tvFound.Single(r => r.Channel.Tuning == 15).Pilot,
            "TV scan confirms ATSC 1.0 by its pilot and reports full-channel energy without a pilot separately (likely ATSC 3.0)");
        check(BandScanAnalyzer.CaptureCenters("FM", 15000000).Length == 2 && BandScanAnalyzer.CaptureCenters("AM", 15000000).SequenceEqual(new long[] { 3000000 })
              && BandScanAnalyzer.CaptureCenters("TV", 15000000).Length == 18 && BandScanAnalyzer.CaptureCenters("FM", 1750000).Length == 13,
            "Capture steps: FM 2, AM 1, TV 18 at 20 MS/s; FM 13 on a 2.4 MS/s RTL-SDR");
    }
}
