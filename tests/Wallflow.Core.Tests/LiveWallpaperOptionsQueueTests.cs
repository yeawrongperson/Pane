using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Wallflow.Core.Tests;

[TestClass]
public sealed class LiveWallpaperOptionsQueueTests
{
    private static Dictionary<string, JsonElement> Values(int amount, bool audio = true) => new()
        { ["amount"] = JsonSerializer.SerializeToElement(amount), ["audioReact"] = JsonSerializer.SerializeToElement(audio) };

    [TestMethod]
    public async Task Rapid_changes_coalesce_and_send_only_changed_controls()
    {
        var sent = new List<IReadOnlyDictionary<string, JsonElement>>();
        var queue = new LiveWallpaperOptionsQueue(Values(1), (changes, _) => { sent.Add(changes); return Task.CompletedTask; });
        var first = queue.UpdateAsync(Values(2));
        var last = queue.UpdateAsync(Values(99));
        await Task.WhenAll(first, last);
        Assert.IsTrue(sent.Count is >= 1 and <= 2);
        Assert.AreEqual(99, sent[^1]["amount"].GetInt32());
        Assert.IsTrue(sent.All(changes => !changes.ContainsKey("audioReact")));
    }

    [TestMethod]
    public async Task Cancel_after_an_in_flight_preview_restores_original_values_last()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var sent = new List<int>();
        var active = 0;
        var queue = new LiveWallpaperOptionsQueue(Values(1), async (changes, _) =>
        {
            Assert.AreEqual(1, ++active);
            sent.Add(changes["amount"].GetInt32());
            if (sent.Count == 1) { started.SetResult(); await release.Task; }
            active--;
        });
        var first = queue.UpdateAsync(Values(5));
        await started.Task;
        var intermediate = queue.UpdateAsync(Values(20));
        var cancel = queue.UpdateAsync(Values(1));
        release.SetResult();
        await Task.WhenAll(first, intermediate, cancel);
        CollectionAssert.AreEqual(new[] { 5, 1 }, sent);
    }

    [TestMethod]
    public async Task Effective_values_include_unchanged_audio_state_and_snapshot_input()
    {
        IReadOnlyDictionary<string, JsonElement>? received = null;
        var queue = new LiveWallpaperOptionsQueue(Values(1), (_, effective) => { received = effective; return Task.CompletedTask; });
        var input = Values(4, false);
        var update = queue.UpdateAsync(input);
        input["amount"] = JsonSerializer.SerializeToElement(80);
        await update;
        Assert.AreEqual(4, received!["amount"].GetInt32());
        Assert.IsFalse(received["audioReact"].GetBoolean());
        await queue.FlushAsync();
    }

    [TestMethod]
    public async Task Reset_previews_defaults_and_later_changes_still_work()
    {
        var sent = new List<int>();
        var queue = new LiveWallpaperOptionsQueue(Values(80), (changes, _) =>
            { sent.Add(changes["amount"].GetInt32()); return Task.CompletedTask; });
        await queue.UpdateAsync(Values(10));
        await queue.UpdateAsync(Values(45));
        await queue.UpdateAsync(Values(45));
        CollectionAssert.AreEqual(new[] { 10, 45 }, sent);
    }

    [TestMethod]
    public async Task A_failed_preview_can_be_retried_without_losing_the_value()
    {
        var attempts = 0;
        var queue = new LiveWallpaperOptionsQueue(Values(1), (_, _) =>
            ++attempts == 1 ? Task.FromException(new IOException("Renderer failed")) : Task.CompletedTask);
        await Assert.ThrowsExceptionAsync<IOException>(() => queue.UpdateAsync(Values(5)));
        await queue.UpdateAsync(Values(5));
        Assert.AreEqual(2, attempts);
    }
}
