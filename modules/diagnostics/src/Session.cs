namespace Modules.Diagnostics;

internal sealed class Session : IDisposable
{
    private static Session? active;
    private Report report = null!;
    private int finished;
    public Capture Capture { get; private set; } = null!;

    private Session() { }

    public static Session? TryStart(string directory, object run, Func<long> clock)
    {
        var session = new Session();
        if (Interlocked.CompareExchange(ref active, session, null) != null) return null;
        try
        {
            session.report = new Report(directory, run);
            session.Capture = new Capture(session.report.Accept, clock);
            return session;
        }
        catch
        {
            Interlocked.CompareExchange(ref active, null, session);
            session.report?.Dispose();
            throw;
        }
    }

    public void Finish(bool valid)
    {
        if (Interlocked.Exchange(ref finished, 1) != 0) return;
        Capture.Dispose();
        if (!Capture.Drained)
        {
            // A stalled disk must not block shutdown or leak the open streams.
            _ = CloseWhenDrained();
            return;
        }
        try { report.Finish(valid && Capture.Complete, Capture.Dropped); }
        finally { Interlocked.CompareExchange(ref active, null, this); }
    }

    private async Task CloseWhenDrained()
    {
        try
        {
            await Capture.Completion.ConfigureAwait(false);
            report.Dispose();
        }
        catch (IOException) { /* Initial metadata already marks the run incomplete. */ }
        finally { Interlocked.CompareExchange(ref active, null, this); }
    }

    public void Dispose() => Finish(false);
}
