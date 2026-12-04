using System.Diagnostics;

namespace Nova.DI.Comparison;

public sealed record Measurement(double MedianNs, double MinNs, double MeanNs, double StdDevNs, double AllocatedBytes, long Operations);

public static class MicroHarness
{
    private static object? _sink;

    public static object? LastResult => Volatile.Read(ref _sink);

    public static Measurement Measure(Func<object?> operation, int samples = 21, double batchMilliseconds = 2, double warmupMilliseconds = 120)
        => MeasureInterleaved([operation], samples, batchMilliseconds, warmupMilliseconds)[0];

    public static Measurement[] MeasureInterleaved(IReadOnlyList<Func<object?>> operations, int samples = 21, double batchMilliseconds = 2, double warmupMilliseconds = 120)
    {
        ArgumentNullException.ThrowIfNull(operations);
        var count = operations.Count;
        var batches = new int[count];
        for (var i = 0; i < count; i++)
        {
            Warmup(operations[i], warmupMilliseconds / 2);
        }

        Thread.Sleep(50);
        for (var i = 0; i < count; i++)
        {
            var nanoseconds = Warmup(operations[i], warmupMilliseconds / 2);
            batches[i] = (int)Math.Clamp(batchMilliseconds * 1_000_000 / Math.Max(nanoseconds, 0.5), 1, 5_000_000);
        }

        var timings = new double[count][];
        var allocations = new double[count][];
        for (var i = 0; i < count; i++)
        {
            timings[i] = new double[samples];
            allocations[i] = new double[samples];
        }

        var order = Enumerable.Range(0, count).ToArray();
        var random = new Random(42);
        for (var sample = 0; sample < samples; sample++)
        {
            random.Shuffle(order);
            foreach (var index in order)
            {
                var (time, bytes) = RunBatch(operations[index], batches[index]);
                timings[index][sample] = time;
                allocations[index][sample] = bytes;
            }
        }

        var results = new Measurement[count];
        for (var i = 0; i < count; i++)
        {
            var sorted = timings[i].Order().ToArray();
            var mean = sorted.Average();
            var deviation = Math.Sqrt(sorted.Sum(t => (t - mean) * (t - mean)) / sorted.Length);
            var bytes = allocations[i].Order().ElementAt(samples / 2);
            results[i] = new Measurement(
                Math.Round(sorted[samples / 2], 2),
                Math.Round(sorted[0], 2),
                Math.Round(mean, 2),
                Math.Round(deviation, 2),
                Math.Round(bytes, 1),
                (long)batches[i] * samples);
        }

        return results;
    }

    public static (double MedianMs, double MinMs) MeasureCold(Action action, int runs)
    {
        ArgumentNullException.ThrowIfNull(action);
        action();
        var timings = new double[runs];
        for (var i = 0; i < runs; i++)
        {
            var started = Stopwatch.GetTimestamp();
            action();
            timings[i] = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        }

        Array.Sort(timings);
        return (timings[runs / 2], timings[0]);
    }

    private static double Warmup(Func<object?> operation, double milliseconds)
    {
        var watch = Stopwatch.StartNew();
        long operations = 0;
        while (watch.Elapsed.TotalMilliseconds < milliseconds)
        {
            for (var i = 0; i < 16; i++)
            {
                Volatile.Write(ref _sink, operation());
            }

            operations += 16;
        }

        return watch.Elapsed.TotalMilliseconds * 1_000_000 / operations;
    }

    private static (double Nanoseconds, double Bytes) RunBatch(Func<object?> operation, int batch)
    {
        var allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
        var started = Stopwatch.GetTimestamp();
        for (var i = 0; i < batch; i++)
        {
            Volatile.Write(ref _sink, operation());
        }

        var elapsed = Stopwatch.GetElapsedTime(started);
        var allocatedAfter = GC.GetAllocatedBytesForCurrentThread();
        return (elapsed.TotalMilliseconds * 1_000_000 / batch, (allocatedAfter - allocatedBefore) / (double)batch);
    }
}
