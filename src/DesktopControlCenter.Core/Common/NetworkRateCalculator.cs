namespace DesktopControlCenter.Core.Common;

/// <summary>
/// Turns cumulative byte counters into transfer rates. Kept separate from the
/// Windows provider so the arithmetic is unit-testable without hardware.
/// </summary>
public sealed class NetworkRateCalculator
{
    private long _lastReceived = -1;
    private long _lastSent = -1;
    private DateTimeOffset _lastSample;

    /// <summary>
    /// Feeds a new cumulative reading and returns the derived rates.
    /// </summary>
    /// <param name="receivedBytes">Total bytes received since boot.</param>
    /// <param name="sentBytes">Total bytes sent since boot.</param>
    /// <param name="capturedAt">Timestamp of the reading.</param>
    /// <returns>Rates in bytes per second, or null on the first sample.</returns>
    public (double? Download, double? Upload) Update(long receivedBytes, long sentBytes, DateTimeOffset capturedAt)
    {
        long previousReceived = _lastReceived;
        long previousSent = _lastSent;
        DateTimeOffset previousTime = _lastSample;

        _lastReceived = receivedBytes;
        _lastSent = sentBytes;
        _lastSample = capturedAt;

        if (previousReceived < 0 || previousSent < 0)
        {
            return (null, null);
        }

        double seconds = (capturedAt - previousTime).TotalSeconds;
        if (seconds <= 0.05)
        {
            // Too short an interval produces noise, not information.
            return (null, null);
        }

        // Counters can reset (adapter re-created); clamp rather than go negative.
        long receivedDelta = Math.Max(0, receivedBytes - previousReceived);
        long sentDelta = Math.Max(0, sentBytes - previousSent);

        return (receivedDelta / seconds, sentDelta / seconds);
    }

    /// <summary>Clears the baseline so the next reading starts a new measurement.</summary>
    public void Reset()
    {
        _lastReceived = -1;
        _lastSent = -1;
        _lastSample = default;
    }
}
