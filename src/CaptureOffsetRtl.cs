using System.IO;

namespace MRS;

// 0.57.0 Round 2.6: capture offset for RTL-SDR tuner input. Moves the RTL DC spike away from the listening
// channel. The offset is limited to 40% of the sample rate so the channel stays inside the usable capture.
internal static class CaptureOffsetRtl
{
    internal const double MaxFraction = 0.4;
    internal const int DefaultKhz = 60;
    internal static long RtlLimitHz(int rate) => (long)(rate * MaxFraction);
    internal static long RtlCenter(this CaptureOffset offset, ChannelSettings channel, int rate)
    {
        if (!offset.Enabled || offset.Khz == 0) return channel.Frequency;
        long limit = RtlLimitHz(rate);
        if (Math.Abs(offset.Hz) > limit) throw new IOException($"RTL capture offset must be within +/-{limit / 1000} kHz at {rate / 1e6:0.###} MS/s (40% of the sample rate).");
        long center = checked(channel.Frequency + offset.Hz);
        if (!channel.Fits(center, rate)) throw new IOException("Capture offset and receive filter do not fit the RTL capture. Reduce the offset or the filter, or raise the sample rate.");
        return center;
    }
}