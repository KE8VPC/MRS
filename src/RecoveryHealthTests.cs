namespace MRS;
internal static class RecoveryHealthTests
{
    internal static void Run(Action<bool,string> check)
    {
        var health = new ReceiverRecovery.Health();
        check(!health.Sustained, "Reconnect budget requires received I/Q, not an opened handle");
        for (long t = 0; t < 30000; t += 1000) health.Observe(t);
        check(!health.Sustained, "Short repeated reconnect runs cannot reset retry budget");
        health.Observe(30000);
        check(health.Sustained, "Thirty seconds of continuous I/Q earns a fresh reconnect budget");
        health.Observe(33000);
        check(!health.Sustained, "I/Q gap restarts recovery health qualification");
        for (long t = 34000; t <= 63000; t += 1000) health.Observe(t);
        check(health.Sustained, "Continuous reception after a gap can qualify again");
        health.Observe(1);
        check(!health.Sustained, "Backwards monotonic test time cannot falsely qualify health");
        health.Reset();
        check(!health.Sustained, "Stop/session reset removes previous recovery evidence");
        var frame = new IqFrame(0,1090250000,2400000,new byte[32768],1750000);
        string? message = AviationPipeline.Check("adsb",1090000000,frame);
        check(message != null && message.Contains("even with the HF filter disabled"), "Reduced-rate ADS-B advice does not blame an enabled HF filter");
        check(AviationPipeline.Check("adsb",1090000000,frame with{Rate=9600000,UsableBandwidthHz=9000000})==null, "Wide HackRF ADS-B capture still passes setup");
        check(ReceiverRecovery.IsBacklogOverflow("HackRF receive backlog overflow. Reception stopped to avoid a silent I/Q gap") && !ReceiverRecovery.IsBacklogOverflow("Receiver timed out. Check USB connection/driver and restart reception.") && !ReceiverRecovery.IsBacklogOverflow(null), "Backlog overflow is recognised separately from device loss");
        var first = ReceiverRecovery.Overflow(true, false, 0, true); var second = ReceiverRecovery.Overflow(true, false, first.Streak, true);
        check(first == (1, false) && second == (2, true), "A first overflow may reopen once; a repeat at the same rate stops reconnecting");
        check(ReceiverRecovery.Overflow(true, true, 1, true) == (1, false) && ReceiverRecovery.Overflow(true, false, 1, false) == (1, false), "Healthy reception or a rate change restarts the overflow count");
        check(ReceiverRecovery.Overflow(false, false, 1, true) == (0, false), "A non-overflow ending clears the overflow count and keeps normal reconnect rules");
        string advice = ReceiverRecovery.OverflowAdvice(9600000, "HackRF");
        check(advice.Contains("9.6 MS/s") && advice.Contains("Try 2.4 MS/s") && advice.Contains("ADS-B"), "HackRF overflow advice names the next lower rate and its coverage limit");
        check(!ReceiverRecovery.OverflowAdvice(2400000, "HackRF").Contains("Try ") && ReceiverRecovery.OverflowAdvice(3200000, "RTL").Contains("Try 2.4 MS/s"), "Overflow advice suggests only rates the receiver supports");
    }
}
