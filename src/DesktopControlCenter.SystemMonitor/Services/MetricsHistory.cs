namespace DesktopControlCenter.SystemMonitor.Services;

/// <summary>
/// Fixed-capacity ring buffer of CPU samples backing the usage graph.
/// </summary>
/// <remarks>
/// <see cref="Add"/> is O(1) and never allocates after construction, so the graph
/// cannot cause garbage-collection pressure during long sessions.
/// </remarks>
public sealed class MetricsHistory
{
    private readonly double[] _samples;
    private int _nextIndex;
    private int _count;

    /// <summary>Creates a history buffer.</summary>
    /// <param name="capacity">Number of samples to retain; clamped to 2..1000.</param>
    public MetricsHistory(int capacity) =>
        _samples = new double[Math.Clamp(capacity, 2, 1_000)];

    /// <summary>Number of recorded samples.</summary>
    public int Count => _count;

    /// <summary>Capacity of the buffer.</summary>
    public int Capacity => _samples.Length;

    /// <summary>Records a sample; null or NaN is ignored so gaps do not look like zero usage.</summary>
    /// <param name="value">CPU percentage.</param>
    public void Add(double? value)
    {
        if (value is null || double.IsNaN(value.Value))
        {
            return;
        }

        _samples[_nextIndex] = Math.Clamp(value.Value, 0, 100);
        _nextIndex = (_nextIndex + 1) % _samples.Length;
        _count = Math.Min(_count + 1, _samples.Length);
    }

    /// <summary>Returns the samples oldest first.</summary>
    public IReadOnlyList<double> ToArray()
    {
        double[] result = new double[_count];
        int start = _count == _samples.Length ? _nextIndex : 0;
        for (int i = 0; i < _count; i++)
        {
            result[i] = _samples[(start + i) % _samples.Length];
        }

        return result;
    }

    /// <summary>Copies the samples into a caller-supplied buffer to avoid allocation.</summary>
    /// <param name="destination">Buffer to fill, oldest first.</param>
    /// <returns>Number of samples written.</returns>
    public int CopyTo(Span<double> destination)
    {
        int start = _count == _samples.Length ? _nextIndex : 0;
        int written = Math.Min(destination.Length, _count);
        for (int i = 0; i < written; i++)
        {
            destination[i] = _samples[(start + i) % _samples.Length];
        }

        return written;
    }

    /// <summary>Average of the recorded samples, or null when empty.</summary>
    public double? Average()
    {
        if (_count == 0)
        {
            return null;
        }

        double sum = 0;
        foreach (double sample in ToArray())
        {
            sum += sample;
        }

        return sum / _count;
    }

    /// <summary>Clears all samples.</summary>
    public void Clear()
    {
        _nextIndex = 0;
        _count = 0;
        Array.Clear(_samples);
    }
}
