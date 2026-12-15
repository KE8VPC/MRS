namespace MRS;

internal sealed record RailFrame(ulong Data, uint Check, int Corrected = 0)
{
    // 0.56.0 Round 1.5 (Claude): BCH(63,45) correction by syndrome table. Every error pattern of weight 1-3 over
    // the 63 codeword bits has a distinct syndrome (verified when the table is built), i.e. the code corrects
    // three bits. Fixtures are real failed frames from the Dec 14 captures.
    private static readonly Lazy<Dictionary<uint, ulong>> Syndromes = new(() =>
    {
        var table = new Dictionary<uint, ulong>(41727);
        for (int a = 0; a < 63; a++)
        {
            Add(1UL << a);
            for (int b = a + 1; b < 63; b++)
            {
                Add(1UL << a | 1UL << b);
                for (int c = b + 1; c < 63; c++) Add(1UL << a | 1UL << b | 1UL << c);
            }
        }
        return table;
        void Add(ulong error)
        {
            uint syndrome = Remainder(error);
            if (syndrome == 0 || !table.TryAdd(syndrome, error)) throw new InvalidOperationException("EOT BCH syndrome table is ambiguous");
        }
    });
    internal static int SyndromeCount => Syndromes.Value.Count;
    // Returns the nearest codeword within three bit errors, or null when the frame cannot be corrected.
    internal static RailFrame? TryCorrect(ulong data, uint check)
    {
        uint syndrome = Remainder((data << 18) | (check ^ 0b101011011101110000));
        if (syndrome == 0) return new(data, check);
        if (!Syndromes.Value.TryGetValue(syndrome, out ulong error)) return null;
        ulong codeword = ((data << 18) | check) ^ error;
        return new(codeword >> 18, (uint)(codeword & 0x3ffff), System.Numerics.BitOperations.PopCount(error));
    }
    internal int Field(int offset, int width) => (int)(Data >> offset & ((1UL << width) - 1));
    internal static uint Remainder(ulong codeword)
    {
        const ulong polynomial = 0b1111001101000001111;
        for (int bit = 62; bit >= 18; bit--)
            if ((codeword & (1UL << bit)) != 0)
                codeword ^= polynomial << (bit - 18);
        return (uint)codeword;
    }
    internal bool Valid => Remainder((Data << 18) | (Check ^ 0b101011011101110000)) == 0;
    internal string Raw => FormattableString.Invariant($"{Data:X12}/{Check:X5}");
    internal int Unit => Field(7, 17);
    internal int Pressure => Field(24, 7);
    internal int Motion => Field(42, 1);
    // Unit, pressure, motion and marker light are confirmed against live trains. The other names follow public
    // EOT format descriptions and are shown raw. Battery charge (bits 31-37) read 0 on every unit heard so far
    // (64197, 3205, 4642, 54564) while the main-battery condition bits (2-3) read 3, so the charge field is
    // shown as a raw value, not a percentage.
    internal string Summary() =>
        $"Unit {Unit} · {Pressure} psig · motion {Motion} · marker light {Field(44, 1)}" +
        $" · marker batt {Field(43, 1)} · valve {Field(39, 1)} · conf {Field(40, 1)} · turbine {Field(41, 1)}" +
        $" · main batt cond {Field(2, 2)} · batt charge raw {Field(31, 7)} · msg type {Field(4, 3)} · chain {Field(0, 2)} · discr {Field(38, 7):X2}" +
        (Corrected > 0 ? $" · corrected ({Corrected} bit{(Corrected == 1 ? "" : "s")})" : "");
}

// 0.56.0 Round 1.4 (Claude): HOT (head of train, 452.9375 MHz) framing from the owner's Dec 13-14 captures
// (RESEARCH-HOT-2026-12-13.md). 24-bit sync, then one 64-bit message sent three times. Bits are kept in
// received order (bit 0 = first received). Bits 5-21 are the addressed EOT unit ID, LSB first (confirmed on
// three trains). Bits 0-4 (header) and 22-30 (command) are shown raw; bits 31-63 are an unsolved check, so a
// frame is accepted only when two of the three copies agree on at least 60 of 64 bits.
internal sealed record HotFrame(ulong Message, int Agreement)
{
    internal const int MinimumAgreement = 60;
    internal int Field(int offset, int width) => (int)(Message >> offset & ((1UL << width) - 1));
    internal int Unit => Field(5, 17);
    internal static string Bits(ulong value, int offset, int width) =>
        new(Enumerable.Range(offset, width).Select(i => (value >> i & 1) == 1 ? '1' : '0').ToArray());
    internal string Header => Bits(Message, 0, 5);
    internal string Command => Bits(Message, 22, 9);
    internal string Raw => Bits(Message, 0, 64);
    internal string Summary =>
        $"HOT -> EOT {Unit} · copies agree {Agreement}/64 · check unverified" + (Header == "11000" && Command == "101010101" ? "" : $" · header {Header} · command {Command}");
    // Majority of three copies; agreement is the best pairwise match.
    internal static HotFrame Vote(ulong a, ulong b, ulong c)
    {
        ulong majority = (a & b) | (a & c) | (b & c);
        int agree = new[] { a ^ b, a ^ c, b ^ c }.Max(x => 64 - System.Numerics.BitOperations.PopCount(x));
        return new(majority, agree);
    }
}

internal sealed class RailDecoder
{
    private const int Symbol = 10; // 12 kHz discriminator / 1200 baud.
    private const uint Sync = 0b10101011100010010;
    private readonly double[] window = new double[Symbol];
    private static readonly (double[] Cos, double[] Sin, double Cc, double Ss, double Cs)[] Tones =
        new[] { 1200,1800 }.Select(Tone).ToArray();
    private readonly ulong[] payload = new ulong[Symbol];
    private readonly uint[] history = new uint[Symbol], checks = new uint[Symbol];
    private readonly int[] count = new int[Symbol];
    private int decimate, position, filled, phase;
    private double sum;
    private long samples, lastFrame = -1000;
    internal event Action<RailFrame>? Frame;
    // Optional: units heard recently (EOT or HOT) on any receiver. A 2-3 bit correction seen on only one clock
    // phase is accepted only for a known unit; on noise such corrections would otherwise appear a few times an hour.
    internal Func<int, bool>? KnownUnit { get; set; }
    internal long ValidFrames { get; private set; }
    internal long CorrectedFrames { get; private set; }
    internal long FailedChecks { get; private set; }
    internal long HotFrames { get; private set; }
    private readonly Dictionary<(ulong, uint), (RailFrame Frame, int Phases)> eotCandidates = [];
    private long eotPendingAt;
    internal static bool Accept(int corrected, int phases, bool known) => corrected <= 1 || phases >= 2 || known;
    internal event Action<HotFrame>? Hot;
    private const uint HotSync = 0b100011110001000100101001;
    private readonly uint[] hotHistory = new uint[Symbol];
    private readonly int[] hotCount = new int[Symbol];
    private readonly ulong[,] hotCopies = new ulong[Symbol, 3];
    private HotFrame? hotPending;
    private long hotPendingAt, lastHot = -1000;

    private static (double[],double[],double,double,double) Tone(int hz)
    {
        var c=Enumerable.Range(0,Symbol).Select(n=>Math.Cos(n*2*Math.PI*hz/12000)).ToArray();
        var s=Enumerable.Range(0,Symbol).Select(n=>Math.Sin(n*2*Math.PI*hz/12000)).ToArray();
        double cm=c.Average(), sm=s.Average();
        for(int i=0;i<Symbol;i++){c[i]-=cm;s[i]-=sm;}
        return (c,s,c.Sum(v=>v*v),s.Sum(v=>v*v),c.Zip(s).Sum(v=>v.First*v.Second));
    }
    internal void Feed(ReadOnlySpan<double> pcm)
    {
        foreach (double sample in pcm)
        {
            sum += sample;
            if (++decimate != 4) continue;
            window[position] = sum / 4;
            position = (position + 1) % Symbol;
            decimate = 0;
            sum = 0;
            if (filled < Symbol && ++filled < Symbol) continue;
            samples++;
            phase = (phase+1)%Symbol;
            if (eotCandidates.Count > 0 && samples - eotPendingAt >= Symbol) FlushEot();
            int bit = Power(0) > Power(1) ? 1 : 0;
            history[phase] = ((history[phase] << 1) | (uint)bit) & 0x1ffff;
            if (count[phase] > 0)
            {
                int offset = count[phase]++ - 1;
                if (offset < 45) payload[phase] |= (ulong)bit << offset;
                else checks[phase] = (checks[phase]<<1) | (uint)bit;
                if (offset == 62)
                {
                    count[phase] = 0;
                    // Every clock phase on a burst finishes within one symbol: gather them, then report the best once.
                    if (samples - lastFrame >= 3 * Symbol)
                    {
                        if (RailFrame.TryCorrect(payload[phase], checks[phase]) is { } frame)
                        {
                            if (eotCandidates.Count == 0) eotPendingAt = samples;
                            var key = (frame.Data, frame.Check);
                            eotCandidates[key] = eotCandidates.TryGetValue(key, out var seen)
                                ? (seen.Frame.Corrected <= frame.Corrected ? seen.Frame : frame, seen.Phases + 1)
                                : (frame, 1);
                        }
                        else FailedChecks++;
                    }
                }
            }
            FeedHot(bit);
            if (history[phase] == Sync)
            {
                count[phase]=1;
                payload[phase]=0;
                checks[phase]=0;
            }
        }
    }
    private void FlushEot()
    {
        var best = eotCandidates.Values.OrderBy(c => c.Frame.Corrected).ThenByDescending(c => c.Phases).First();
        eotCandidates.Clear();
        if (!Accept(best.Frame.Corrected, best.Phases, KnownUnit?.Invoke(best.Frame.Unit) == true)) { FailedChecks++; return; }
        lastFrame = samples;
        if (best.Frame.Corrected > 0) CorrectedFrames++; else ValidFrames++;
        Frame?.Invoke(best.Frame);
    }
    // Every clock phase that locks onto a burst completes within one symbol; keep the best-agreeing copy
    // from that window and report it once.
    private void FeedHot(int bit)
    {
        if (hotPending is { } ready && samples - hotPendingAt >= Symbol)
        {
            hotPending = null; lastHot = samples; HotFrames++;
            Hot?.Invoke(ready);
        }
        hotHistory[phase] = ((hotHistory[phase] << 1) | (uint)bit) & 0xffffff;
        if (hotCount[phase] > 0)
        {
            int offset = hotCount[phase]++ - 1;
            hotCopies[phase, offset / 64] |= (ulong)bit << (offset % 64);
            if (offset == 191)
            {
                hotCount[phase] = 0;
                var frame = HotFrame.Vote(hotCopies[phase, 0], hotCopies[phase, 1], hotCopies[phase, 2]);
                if (frame.Agreement >= HotFrame.MinimumAgreement && samples - lastHot >= 3 * Symbol)
                {
                    if (hotPending == null) { hotPending = frame; hotPendingAt = samples; }
                    else if (frame.Agreement > hotPending.Agreement) hotPending = frame;
                }
            }
            return;
        }
        if (hotHistory[phase] == HotSync)
        {
            hotCount[phase] = 1;
            hotCopies[phase, 0] = hotCopies[phase, 1] = hotCopies[phase, 2] = 0;
        }
    }
    private double Power(int index)
    {
        var tone = Tones[index];
        double c=0,s=0;
        for (int n=0;n<Symbol;n++)
        {
            double x=window[(position+n)%Symbol];
            c+=x*tone.Cos[n]; s+=x*tone.Sin[n];
        }
        return (tone.Ss*c*c-2*tone.Cs*c*s+tone.Cc*s*s)/(tone.Cc*tone.Ss-tone.Cs*tone.Cs);
    }
}
