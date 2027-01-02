using System.Diagnostics;

namespace SimpleClickIt;

/// <summary>The time in milliseconds. Environment.TickCount64 only moves every 16 ms or so, which is too coarse for waits of 10 or 20.</summary>
internal static class Clock
{
    public static double Exact => Stopwatch.GetTimestamp() * 1000.0 / Stopwatch.Frequency;

    public static long Now => (long)Exact;
}
