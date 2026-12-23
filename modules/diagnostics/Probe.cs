using System.Diagnostics;

namespace Modules.Diagnostics;

// A BCL delegate crosses mod assembly boundaries without a runtime dependency.
internal readonly struct Probe(Action<string, string, double>? sink, string source)
{
    public const string Key = "seraphdiagnostics:sample:v1";
#if SERAPH_INSTRUMENTATION
    public static Probe For(Vintagestory.API.Client.ICoreClientAPI api, string source)
    {
        api.ObjectCache.TryGetValue(Key, out var value);
        return new(value as Action<string, string, double>, source);
    }
#endif
    public void Count(string name, double value) => sink?.Invoke(source, name, value);
    public Span Time(string name) => new(sink, source, name, sink == null ? 0 : Stopwatch.GetTimestamp());
    internal readonly struct Span(Action<string, string, double>? output, string source, string name, long start) : IDisposable
    {
        public void Dispose() => output?.Invoke(source, name, Stopwatch.GetElapsedTime(start).TotalMilliseconds);
    }
}
