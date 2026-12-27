using System.Runtime.InteropServices;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Wallflow.Core;

namespace Wallflow.Core.Tests;

[TestClass]
public sealed class SlideshowResilienceTests
{
    private static readonly MonitorInfo Monitor = new("monitor", "DISPLAY1", "Display 1", 0, 0, 1920, 1080, true);

    [TestMethod]
    public void Zero_interval_uses_safe_default()
        => Assert.AreEqual(SlideshowPolicy.DefaultInterval, SlideshowPolicy.NormalizeInterval(TimeSpan.Zero));

    [TestMethod]
    public void Negative_interval_uses_safe_default()
        => Assert.AreEqual(SlideshowPolicy.DefaultInterval, SlideshowPolicy.NormalizeInterval(TimeSpan.FromSeconds(-1)));

    [TestMethod]
    public void Excessive_interval_is_clamped_to_maximum()
        => Assert.AreEqual(SlideshowPolicy.MaximumInterval, SlideshowPolicy.NormalizeInterval(TimeSpan.FromDays(30)));

    [TestMethod]
    public void Valid_interval_is_unchanged()
    {
        var interval = TimeSpan.FromMinutes(30);
        Assert.AreEqual(interval, SlideshowPolicy.NormalizeInterval(interval));
    }

    [TestMethod]
    public void Undefined_persisted_values_use_safe_fallbacks()
    {
        var profile = new MonitorWallpaperProfile
        {
            MonitorId = "monitor",
            Mode = (WallpaperMode)999,
            FitMode = (WallpaperFit)999,
            Transition = (TransitionKind)999,
            CurrentSlideshowIndex = -12
        };

        SlideshowPolicy.NormalizeProfile(profile);

        Assert.AreEqual(WallpaperMode.Static, profile.Mode);
        Assert.AreEqual(WallpaperFit.Fill, profile.FitMode);
        Assert.AreEqual(TransitionKind.SoftFade, profile.Transition);
        Assert.AreEqual(0, profile.CurrentSlideshowIndex);
    }

    [TestMethod]
    public async Task Recoverable_item_failure_does_not_stop_worker()
    {
        using var area = new SlideshowArea("one.jpg", "two.jpg");
        var attempts = new List<string>();
        var transition = new DelegateTransition((_, path, _, _) =>
        {
            attempts.Add(path);
            return path.EndsWith("one.jpg", StringComparison.OrdinalIgnoreCase)
                ? Task.FromException(new IOException("Unreadable test image."))
                : Task.CompletedTask;
        });
        await using var session = area.Session(transition, loop: false, (_, _) => Task.CompletedTask);

        session.Start(); await session.Completion.WaitAsync(TimeSpan.FromSeconds(2));

        Assert.AreEqual(2, attempts.Count);
        Assert.IsTrue(session.Completion.IsCompletedSuccessfully);
        Assert.IsNull(session.Failure);
        Assert.IsTrue(session.Completion.IsCompleted);
    }

    [TestMethod]
    public async Task Low_memory_waits_one_interval_before_the_next_image()
    {
        using var area = new SlideshowArea("one.jpg", "two.jpg", "three.jpg");
        var log = new List<string>();
        var transition = new DelegateTransition((_, path, _, _) =>
        {
            log.Add(Path.GetFileName(path));
            return log.Count == 1 ? Task.FromException(new WallpaperMemoryException("Low memory.", new OutOfMemoryException())) : Task.CompletedTask;
        });
        await using var session = area.Session(transition, loop: false, (_, _) => { log.Add("wait"); return Task.CompletedTask; });

        session.Start(); await session.Completion.WaitAsync(TimeSpan.FromSeconds(2));

        Assert.AreEqual("wait", log[1]);
        Assert.AreEqual(3, log.Where(item => item != "wait").Distinct().Count());
        Assert.IsNull(session.Failure);
    }

    [TestMethod]
    public async Task A_replacement_that_never_lands_does_not_move_the_saved_position()
    {
        var profile = new MonitorWallpaperProfile { MonitorId = "monitor", ShuffleEnabled = false, LoopEnabled = false, CurrentSlideshowIndex = 1 };
        var files = Enumerable.Range(0, 3).Select(index => Path.Combine(Path.GetTempPath(), $"missing-{index}.jpg")).ToArray();
        await using var session = new SlideshowSession(Monitor, profile, new DelegateTransition((_, _, _, _) => Task.CompletedTask), files);

        session.Start(); await session.Completion.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.AreEqual(1, profile.CurrentSlideshowIndex);
    }

    [TestMethod]
    public async Task File_removed_after_enumeration_is_skipped()
    {
        using var area = new SlideshowArea("one.jpg", "two.jpg");
        var calls = 0;
        var transition = new DelegateTransition((_, _, _, _) =>
        {
            calls++;
            File.Delete(area.PathOf("two.jpg"));
            return Task.CompletedTask;
        });
        await using var session = area.Session(transition, loop: false, (_, _) => Task.CompletedTask);

        session.Start(); await session.Completion.WaitAsync(TimeSpan.FromSeconds(2));

        Assert.AreEqual(1, calls);
        Assert.IsNull(session.Failure);
    }

    [TestMethod]
    public async Task Corrupt_item_failure_is_skipped_and_next_item_runs()
    {
        using var area = new SlideshowArea("one.jpg", "two.jpg");
        var successes = 0;
        var transition = new DelegateTransition((_, path, _, _) =>
        {
            if (path.EndsWith("one.jpg", StringComparison.OrdinalIgnoreCase))
                throw new WallpaperItemException("Corrupt test image.", new ArgumentException());
            successes++;
            return Task.CompletedTask;
        });
        await using var session = area.Session(transition, loop: false, (_, _) => Task.CompletedTask);

        session.Start(); await session.Completion.WaitAsync(TimeSpan.FromSeconds(2));

        Assert.IsTrue(await session.FirstApplied);
        Assert.AreEqual(1, successes);
        Assert.IsNull(session.Failure);
    }

    [TestMethod]
    public async Task Cancellation_during_delay_completes_cleanly()
    {
        using var area = new SlideshowArea("one.jpg");
        var delayEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var transition = new DelegateTransition((_, _, _, _) => Task.CompletedTask);
        var session = area.Session(transition, loop: true, async (_, token) =>
        {
            delayEntered.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
        });

        session.Start(); await delayEntered.Task.WaitAsync(TimeSpan.FromSeconds(2));
        await session.DisposeAsync();

        Assert.IsNull(session.Failure);
    }

    [TestMethod]
    public async Task Disposal_after_recoverable_failure_does_not_throw()
    {
        using var area = new SlideshowArea("one.jpg");
        var transition = new DelegateTransition((_, _, _, _) => Task.FromException(new UnauthorizedAccessException()));
        var session = area.Session(transition, loop: false, (_, _) => Task.CompletedTask);

        session.Start(); await session.Completion.WaitAsync(TimeSpan.FromSeconds(2));
        await session.DisposeAsync();

        Assert.IsNull(session.Failure);
    }

    [TestMethod]
    public async Task Repeated_failures_are_interval_gated()
    {
        using var area = new SlideshowArea("one.jpg");
        var attempts = 0;
        var delayEntered = new TaskCompletionSource<TimeSpan>(TaskCreationOptions.RunContinuationsAsynchronously);
        var transition = new DelegateTransition((_, _, _, _) =>
        {
            attempts++;
            return Task.FromException(new IOException("Expected test failure."));
        });
        var session = area.Session(transition, loop: true, async (interval, token) =>
        {
            delayEntered.TrySetResult(interval);
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
        });

        session.Start(); var interval = await delayEntered.Task.WaitAsync(TimeSpan.FromSeconds(2));

        Assert.IsFalse(await session.FirstApplied);
        Assert.AreEqual(1, attempts);
        Assert.AreEqual(SlideshowPolicy.MinimumInterval, interval);
        await session.DisposeAsync();
    }

    [TestMethod]
    public async Task Unexpected_worker_failure_is_observed_and_recorded()
    {
        using var area = new SlideshowArea("one.jpg");
        var transition = new DelegateTransition((_, _, _, _) => Task.FromException(new NotSupportedException("Unexpected test failure.")));
        await using var session = area.Session(transition, loop: false, (_, _) => Task.CompletedTask);

        session.Start(); await session.Completion.WaitAsync(TimeSpan.FromSeconds(2));

        Assert.IsInstanceOfType<NotSupportedException>(session.Failure);
        Assert.IsTrue(session.Completion.IsCompletedSuccessfully);
    }

    [TestMethod]
    public async Task Display_failure_makes_one_attempt_per_interval_and_keeps_the_same_image()
    {
        using var area = new SlideshowArea(Enumerable.Range(0, 50).Select(index => $"{index:00}.jpg").ToArray());
        var attempts = new List<string>();
        var delays = 0;
        var fail = true;
        var transition = new DelegateTransition((_, path, _, _) =>
        {
            attempts.Add(Path.GetFileName(path));
            return fail ? Task.FromException(new WallpaperDisplayException("Expected test failure.", new COMException())) : Task.CompletedTask;
        });
        var resumed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var session = area.Session(transition, loop: true, async (_, token) =>
        {
            if (++delays == 3) fail = false;
            if (delays <= 3) { await Task.Yield(); return; }
            resumed.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
        });
        var problems = new List<string?>();
        session.ProblemChanged += (_, _) => problems.Add(session.Problem);

        session.Start(); await resumed.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.IsFalse(await session.FirstApplied);
        CollectionAssert.AreEqual(new[] { "00.jpg", "00.jpg", "00.jpg", "00.jpg" }, attempts);
        Assert.AreEqual(2, problems.Count);
        StringAssert.Contains(problems[0], "display");
        Assert.IsNull(problems[1]);
    }

    [TestMethod]
    public async Task Folder_of_bad_images_is_bounded_reported_and_scanned_again()
    {
        using var area = new SlideshowArea(Enumerable.Range(0, 100).Select(index => $"{index:000}.jpg").ToArray());
        var attempts = 0;
        var beforeFirstDelay = 0;
        var transition = new DelegateTransition((_, path, _, _) =>
        {
            attempts++;
            return path.EndsWith("repaired.jpg", StringComparison.Ordinal) ? Task.CompletedTask
                : Task.FromException(new WallpaperItemException("Damaged test image.", new InvalidDataException()));
        });
        var applied = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        string? problem = null;
        SlideshowSession? session = null;
        session = area.Session(transition, loop: true, async (_, token) =>
        {
            if (beforeFirstDelay == 0)
            {
                beforeFirstDelay = attempts;
                problem = session!.Problem;
                foreach (var index in Enumerable.Range(0, 100)) File.Delete(area.PathOf($"{index:000}.jpg"));
                File.WriteAllBytes(area.PathOf("repaired.jpg"), [1]);
                return;
            }
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
        });
        session.WallpaperChanged += (_, path) => applied.TrySetResult(path);

        session.Start();
        var path = await applied.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.AreEqual(SlideshowSession.MaximumConsecutiveFailures, beforeFirstDelay);
        StringAssert.Contains(problem, "couldn't be opened");
        StringAssert.EndsWith(path, "repaired.jpg");
        Assert.IsNull(session.Problem);
        await session.DisposeAsync();
    }

    [TestMethod]
    public async Task Unavailable_folder_is_retried_until_it_returns()
    {
        using var area = new SlideshowArea("one.jpg");
        var hidden = area.Hide();
        var delays = new List<TimeSpan>();
        var transition = new DelegateTransition((_, _, _, _) => Task.CompletedTask);
        await using var session = area.Session(transition, loop: false, (interval, _) =>
        {
            delays.Add(interval);
            if (delays.Count == 3) hidden.Dispose();
            return Task.CompletedTask;
        }, TimeSpan.FromHours(6));

        session.Start(); var first = await session.FirstApplied.WaitAsync(TimeSpan.FromSeconds(5));
        await session.Completion.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.IsFalse(first);
        Assert.AreEqual(3, delays.Count);
        Assert.IsTrue(delays.All(delay => delay == TimeSpan.FromMinutes(1)), "A long interval should not delay recovery of the folder.");
        Assert.IsNull(session.Problem);
        Assert.IsNull(session.Failure);
    }

    [TestMethod]
    public async Task Waiting_for_a_folder_stops_when_cancelled()
    {
        using var area = new SlideshowArea("one.jpg");
        using var hidden = area.Hide();
        var transition = new DelegateTransition((_, _, _, _) => throw new AssertFailedException("Nothing should be applied."));
        var session = area.Session(transition, loop: true, Task.Delay);

        session.Start();
        Assert.IsFalse(await session.FirstApplied.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.IsFalse(session.Completion.IsCompleted);
        StringAssert.Contains(session.Problem, "will start when it is available");
        await session.DisposeAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5));

        Assert.IsNull(session.Failure);
    }

    [TestMethod]
    public async Task Stopped_session_can_be_started_again()
    {
        using var area = new SlideshowArea("one.jpg", "two.jpg");
        var applied = new List<string>();
        var transition = new DelegateTransition((_, path, _, _) => { applied.Add(Path.GetFileName(path)); return Task.CompletedTask; });
        var session = area.Session(transition, loop: true, Task.Delay);

        session.Start(); Assert.IsTrue(await session.FirstApplied.WaitAsync(TimeSpan.FromSeconds(5)));
        await session.DisposeAsync();
        session.Start(); Assert.IsTrue(await session.FirstApplied.WaitAsync(TimeSpan.FromSeconds(5)));
        await session.DisposeAsync();

        CollectionAssert.AreEqual(new[] { "one.jpg", "two.jpg" }, applied);
    }

    private sealed class SlideshowArea : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "WallflowTests", Guid.NewGuid().ToString("N"));

        public SlideshowArea(params string[] names)
        {
            Directory.CreateDirectory(_root);
            foreach (var name in names) File.WriteAllBytes(PathOf(name), [1]);
        }

        public string PathOf(string name) => Path.Combine(_root, name);

        /// <summary>Makes the folder unavailable until the result is disposed.</summary>
        public IDisposable Hide()
        {
            Directory.Move(_root, _root + "-hidden");
            return new Restore(() => { if (Directory.Exists(_root + "-hidden")) Directory.Move(_root + "-hidden", _root); });
        }

        private sealed class Restore(Action action) : IDisposable { public void Dispose() => action(); }

        public SlideshowSession Session(
            IWallpaperTransitionService transition,
            bool loop,
            Func<TimeSpan, CancellationToken, Task> delay,
            TimeSpan? interval = null)
        {
            var profile = new MonitorWallpaperProfile
            {
                MonitorId = Monitor.Id,
                Mode = WallpaperMode.Slideshow,
                SlideshowFolderPath = _root,
                SlideshowInterval = interval ?? TimeSpan.FromMilliseconds(1),
                ShuffleEnabled = false,
                LoopEnabled = loop
            };
            return new SlideshowSession(Monitor, profile, transition, delay);
        }

        public void Dispose()
        {
            if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
        }
    }

    private sealed class DelegateTransition(
        Func<MonitorInfo, string, MonitorWallpaperProfile, CancellationToken, Task> apply) : IWallpaperTransitionService
    {
        public Task ApplyAsync(MonitorInfo monitor, string imagePath, MonitorWallpaperProfile profile, CancellationToken token = default)
            => apply(monitor, imagePath, profile, token);
    }
}

