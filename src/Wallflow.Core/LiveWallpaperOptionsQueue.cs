using System.Text.Json;

namespace Wallflow.Core;

/// <summary>Serializes previews on the UI thread, keeping only the newest pending slider values.</summary>
public sealed class LiveWallpaperOptionsQueue(
    IReadOnlyDictionary<string, JsonElement> initialValues,
    Func<IReadOnlyDictionary<string, JsonElement>, IReadOnlyDictionary<string, JsonElement>, Task> apply)
{
    private readonly object _gate = new();
    private Dictionary<string, JsonElement> _applied = new(initialValues);
    private Dictionary<string, JsonElement>? _pending;
    private Task? _drain;

    public Task UpdateAsync(IReadOnlyDictionary<string, JsonElement> values)
    {
        lock (_gate)
        {
            _pending = new(values);
            return _drain ??= DrainAsync();
        }
    }

    public Task FlushAsync() { lock (_gate) return _drain ?? Task.CompletedTask; }

    private async Task DrainAsync()
    {
        // Assign _drain before invoking callbacks, even when they complete synchronously.
        await Task.Yield();
        try
        {
            while (true)
            {
                Dictionary<string, JsonElement> values;
                lock (_gate)
                {
                    if (_pending is null) { _drain = null; return; }
                    values = _pending;
                    _pending = null;
                }
                var changes = values.Where(pair => !_applied.TryGetValue(pair.Key, out var previous) ||
                    previous.GetRawText() != pair.Value.GetRawText()).ToDictionary();
                if (changes.Count > 0) await apply(changes, values);
                _applied = values;
            }
        }
        catch
        {
            lock (_gate) { _drain = null; _pending = null; }
            throw;
        }
    }
}
