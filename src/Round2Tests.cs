namespace MRS;
// 0.57.0 Round 2 (2.3-2.6) model tests.
internal static class Round2Tests
{
    internal static void Run(Action<bool, string> check)
    {
        var t = new DateTimeOffset(2026, 12, 14, 12, 0, 0, TimeSpan.Zero);
        var rows = new List<TalkgroupRecord>
        {
            new() { Key = "DMR (type unknown):provisional:dmr:6:464212500:3", System = "DMR (type unknown):provisional:dmr:6:464212500", Talkgroup = 3, Count = 4, Seen = t, FirstSeen = t.AddHours(-2), Label = "Ops" },
            new() { Key = "Capacity Plus:provisional:dmr:6:464212500:3", System = "Capacity Plus:provisional:dmr:6:464212500", Talkgroup = 3, Count = 10, Seen = t.AddMinutes(-5), FirstSeen = t.AddHours(-1) },
            new() { Key = "DMR (type unknown):provisional:dmr:6:464212500:91", System = "DMR (type unknown):provisional:dmr:6:464212500", Talkgroup = 91, Count = 2, Seen = t },
            new() { Key = "DMR (type unknown):provisional:dmr:3:461250000:1", System = "DMR (type unknown):provisional:dmr:3:461250000", Talkgroup = 1, Count = 1, Seen = t },
        };
        int merged = P25TalkgroupHistory.MergeDmrTypes(rows);
        var tg3 = rows.Single(r => r.Talkgroup == 3);
        check(merged == 2 && rows.Count == 3 && tg3.System.StartsWith("Capacity Plus") && tg3.Count == 14 && tg3.Seen == t && tg3.FirstSeen == t.AddHours(-2) && tg3.Label == "Ops"
            && rows.Single(r => r.Talkgroup == 91).Key == "Capacity Plus:provisional:dmr:6:464212500:91" && rows.Single(r => r.Talkgroup == 1).System.StartsWith("DMR (type unknown)"),
            "DMR talkgroups seen before the system type was decoded merge into the decoded site; other sites stay separate (#33)");
        check(P25TalkgroupHistory.ResolveDmrScope(rows, "DMR (type unknown):provisional:dmr:6:464212500") == "Capacity Plus:provisional:dmr:6:464212500" && P25TalkgroupHistory.ResolveDmrScope(rows, "Connect Plus:x") == "Connect Plus:x",
            "New type-unknown talkgroup observations go straight to the decoded site");
        check(MainWindow.TryFaxMinutes("20", out int faxMinutes) && faxMinutes == 20 && !MainWindow.TryFaxMinutes("0", out _) && !MainWindow.TryFaxMinutes("61", out _) && !MainWindow.TryFaxMinutes("-5", out _) && !MainWindow.TryFaxMinutes("2.5", out _),
            "WEFAX chart recordings run 1-60 whole minutes");
        check(MainWindow.FaxRecordingName("NMG", new DateTimeOffset(2026, 12, 14, 17, 50, 30, TimeSpan.Zero), 8501900) == "WEFAX-NMG-20261214-1750Z-8501.9kHz",
            "WEFAX recordings are named with station, UTC start and dial frequency");

        // 2.5 burst inspector: per-burst carrier offset and FSK-like detection on synthetic cu8 I/Q.
        static byte[] Iq(int rate, Func<int, (double Amp, double Hz)> at, int count)
        {
            var bytes = new byte[count * 2]; double phase = 0; var noise = new Random(7);
            for (int n = 0; n < count; n++) { var (amp, hz) = at(n); phase += 2 * Math.PI * hz / rate; double i = amp * Math.Cos(phase) + (noise.NextDouble() - .5) * .004, q = amp * Math.Sin(phase) + (noise.NextDouble() - .5) * .004; bytes[2 * n] = (byte)Math.Clamp(Math.Round(127.5 + 127 * i), 0, 255); bytes[2 * n + 1] = (byte)Math.Clamp(Math.Round(127.5 + 127 * q), 0, 255); }
            return bytes;
        }
        const int rate = 250000;
        BurstResult? Inspect(Func<int, (double, double)> burst)
        {
            var inspector = new BurstInspector(rate); BurstResult? found = null; inspector.Burst += b => found = b;
            int quiet = rate * 150 / 1000, length = rate * 30 / 1000;
            inspector.Process(Iq(rate, n => n >= quiet && n < quiet + length ? burst(n - quiet) : (0, 0), quiet + length + rate / 10));
            inspector.Finish(); return found;
        }
        var fsk = Inspect(n => (.8, (n / (rate / 1000)) % 2 == 0 ? 20000 : -20000));
        var steady = Inspect(_ => (.8, 50000));
        check(fsk is { Kind: BurstResult.FskKind } && fsk.SpreadHz > 10000 && Math.Abs(fsk.OffsetHz ?? 99999) < 4000, "A steady-envelope burst whose carrier hops ±20 kHz is described as FSK-like, not as 'too few transitions'");
        check(steady is { Kind: not BurstResult.FskKind } && Math.Abs((steady.OffsetHz ?? 0) - 50000) < 1500, "The burst inspector measures each burst's own carrier offset (+50 kHz here)");
        // 2.6 RTL capture offset.
        var rtlChannel = new ChannelSettings(462562500, "NFM", 12500, true);
        check(new CaptureOffset(true, 60).RtlCenter(rtlChannel, 240000) == 462622500 && new CaptureOffset(true, -500).RtlCenter(rtlChannel, 2400000) == 462062500 && new CaptureOffset(false, 500).RtlCenter(rtlChannel, 240000) == 462562500,
            "RTL capture offset moves the capture center; disabled offset tunes directly");
        bool rtlRejected = false; try { new CaptureOffset(true, 100).RtlCenter(rtlChannel, 240000); } catch (System.IO.IOException) { rtlRejected = true; }
        check(rtlRejected && CaptureOffsetRtl.RtlLimitHz(240000) == 96000, "RTL capture offset is limited to 40% of the sample rate (+/-96 kHz at 0.24 MS/s)");
        check(SensorPipeline.MeterHint(1, 0, SensorPipeline.MeterHintBursts).Contains("no supported meter protocol") && SensorPipeline.MeterHint(1, 1, 500) == "" && SensorPipeline.MeterHint(0, 0, 500) == "", "Utility meters explains many bursts with no decodes; sensors profile and decoding runs stay quiet");
    }
}
