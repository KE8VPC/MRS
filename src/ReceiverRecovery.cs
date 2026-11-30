namespace MRS;
internal static class ReceiverRecovery
{
    // Monotonic I/Q arrival evidence, not merely an opened device or a wall-clock wait.
    internal sealed class Health
    {
        private readonly object gate = new();
        private long first = -1, last = -1;
        internal void Observe(long now)
        {
            lock (gate)
            {
                if (first < 0 || now < last || now - last > 1500) first = now;
                last = now;
            }
        }
        internal bool Sustained { get { lock (gate) return first >= 0 && last - first >= 30000; } }
        internal void Reset() { lock (gate) first = last = -1; }
    }
    internal sealed record Result(RtlNative.Device? Device, int Attempts);
    // A backlog overflow means this PC could not keep up with the I/Q stream; the device itself is fine.
    // Reopening at the same rate usually overflows again, so after a repeat (without 30 s of healthy
    // reception or a rate change in between) reconnecting stops and a lower rate is recommended.
    internal static bool IsBacklogOverflow(string? message) => message?.Contains("backlog overflow", StringComparison.OrdinalIgnoreCase) == true;
    internal static (int Streak, bool StopRetrying) Overflow(bool overflow, bool sustained, int streak, bool sameRate)
    {
        if (!overflow) return (0, false);
        int next = sustained || !sameRate ? 1 : streak + 1;
        return (next, next >= 2);
    }
    internal static string OverflowAdvice(int rate, string backend)
    {
        var rates = (backend == "HackRF" ? ReceiverCapabilities.HackRf : ReceiverCapabilities.Rtl).SampleRates;
        int lower = rates.Where(r => r < rate).DefaultIfEmpty(0).Max();
        string text = $"The receiver overflowed again at {rate / 1e6:0.###} MS/s: this PC could not keep up with the I/Q stream. Automatic reconnect stopped, because reopening at the same rate overflows again.";
        if (lower > 0)
            return text + $" Try {lower / 1e6:0.###} MS/s" + (backend == "HackRF" && lower == 2400000 ? " (1.75 MHz usable: enough for narrowband voice, data and Fox Hunt; too narrow for ADS-B or HDTV)" : "") + ", or close other heavy programs, then press Start.";
        return text + " Close other heavy programs or stop optional decoders and recordings, then press Start.";
    }
    internal static async Task<Result> Find(string identity, int usedAttempts, Func<Task<List<RtlNative.Device>>> enumerate,
        Func<int, CancellationToken, Task> delay, Action<string> status, CancellationToken token)
    {
        int attempts = usedAttempts;
        while (attempts < 3)
        {
            int wait = new[] { 2000, 5000, 10000 }[attempts]; attempts++;
            status($"Reconnect attempt {attempts}/3 in {wait / 1000} seconds. Stop cancels.");
            await delay(wait, token); token.ThrowIfCancellationRequested();
            try
            {
                var devices = await enumerate(); token.ThrowIfCancellationRequested();
                var match = ReceiverIdentity.Match(devices, identity);
                if (match != null) return new Result(match, attempts);
                status("Saved receiver is absent or its identity is ambiguous; no substitute selected.");
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) { status("Reconnect discovery failed: " + ex.Message); }
        }
        return new Result(null, attempts);
    }
}
