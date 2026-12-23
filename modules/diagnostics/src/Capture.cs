using System.Threading.Channels;

namespace Modules.Diagnostics;

internal enum Level { Off, Basic, Detailed, Trace }
internal readonly record struct Sample(long Milliseconds, string Source, string Name, double Value);

internal sealed class Capture : IDisposable
{
    private readonly Channel<Sample> queue;
    private readonly Func<long> clock;
    private readonly Task writer;
    private long dropped, traceUntil;
    private volatile Level level = Level.Basic;
    private volatile bool cancelled;
    private int closed;
    public long Dropped => Interlocked.Read(ref dropped);
    public Exception? Error { get; private set; }
    public bool Drained => writer.IsCompletedSuccessfully;
    internal Task Completion => writer;
    public bool Complete => Drained && !cancelled && Error == null && Dropped == 0;

    public Level Level
    {
        get => level == Level.Trace && clock() >= traceUntil ? Level.Detailed : level;
        set
        {
            if (value == Level.Trace) traceUntil = clock() + 60000;
            level = value;
        }
    }

    public Capture(Action<Sample> consume, Func<long> clock, int capacity = 4096)
    {
        this.clock = clock;
        queue = Channel.CreateBounded<Sample>(new BoundedChannelOptions(capacity) { SingleReader = true });
        writer = Task.Run(async () =>
        {
            try
            {
                while (await queue.Reader.WaitToReadAsync())
                    while (queue.Reader.TryRead(out var sample)) consume(sample);
            }
            catch (Exception e)
            {
                Error = e;
                queue.Writer.TryComplete();
            }
        });
    }

    public void Record(string source, string name, double value)
    {
        if (Level == Level.Off || Volatile.Read(ref closed) != 0) return;
        if (!queue.Writer.TryWrite(new(clock(), source, name, value))) Interlocked.Increment(ref dropped);
    }

    public Interval Time(string source, string name) => new(this, source, name, clock());
    internal readonly struct Interval(Capture owner, string source, string name, long start) : IDisposable
    {
        public void Dispose() => owner.Record(source, name, owner.clock() - start);
    }

    public void Cancel()
    {
        cancelled = true;
        Dispose();
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref closed, 1) == 0) queue.Writer.TryComplete();
        if (!writer.Wait(3000)) cancelled = true;
    }
}
