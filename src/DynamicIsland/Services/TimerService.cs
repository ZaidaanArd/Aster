using System.Windows.Threading;

namespace DynamicIsland.Services;

public sealed class TimerPreset
{
    public string Name { get; set; } = "Timer";
    public int Minutes { get; set; } = 5;

    public static List<TimerPreset> Defaults() => new()
    {
        new TimerPreset { Name = "Masak mie", Minutes = 3 },
        new TimerPreset { Name = "Teh", Minutes = 5 },
        new TimerPreset { Name = "Istirahat mata", Minutes = 20 },
        new TimerPreset { Name = "Laundry", Minutes = 40 }
    };
}

public sealed class NamedTimer
{
    internal DateTime EndAt;
    internal TimeSpan PausedRemaining;

    public required Guid Id { get; init; }
    public required string Name { get; init; }
    public TimeSpan Duration { get; internal set; }
    public bool IsPaused { get; internal set; }

    public TimeSpan Remaining
    {
        get
        {
            var value = IsPaused ? PausedRemaining : EndAt - DateTime.Now;
            return value < TimeSpan.Zero ? TimeSpan.Zero : value;
        }
    }

    public double Progress => Duration.TotalSeconds <= 0 ? 1 : Math.Clamp(1 - Remaining.TotalSeconds / Duration.TotalSeconds, 0, 1);
}

/// <summary>Any number of named countdowns ("Masak mie 3m") running alongside the Pomodoro timer. UI thread only.</summary>
public sealed class TimerService : IDisposable
{
    private readonly List<NamedTimer> _timers = new();
    private readonly DispatcherTimer _tick;

    public event Action? Changed;
    public event Action? Tick;
    public event Action<NamedTimer>? Completed;

    public IReadOnlyList<NamedTimer> Timers => _timers;

    /// <summary>The running timer that will finish first (falls back to a paused one).</summary>
    public NamedTimer? Soonest =>
        _timers.Where(t => !t.IsPaused).OrderBy(t => t.Remaining).FirstOrDefault() ??
        _timers.OrderBy(t => t.Remaining).FirstOrDefault();

    public TimerService()
    {
        _tick = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(250) };
        _tick.Tick += (_, _) => OnTick();
    }

    public NamedTimer Start(string name, int minutes)
    {
        var duration = TimeSpan.FromMinutes(Math.Clamp(minutes, 1, 600));
        var timer = new NamedTimer
        {
            Id = Guid.NewGuid(),
            Name = string.IsNullOrWhiteSpace(name) ? "Timer" : name.Trim(),
            Duration = duration,
            EndAt = DateTime.Now + duration
        };
        _timers.Add(timer);
        _tick.Start();
        Changed?.Invoke();
        return timer;
    }

    public void TogglePause(NamedTimer timer)
    {
        if (timer.IsPaused)
        {
            timer.EndAt = DateTime.Now + timer.PausedRemaining;
            timer.IsPaused = false;
        }
        else
        {
            timer.PausedRemaining = timer.Remaining;
            timer.IsPaused = true;
        }

        Changed?.Invoke();
    }

    public void Cancel(NamedTimer timer)
    {
        if (_timers.Remove(timer))
        {
            StopIfIdle();
            Changed?.Invoke();
        }
    }

    /// <summary>Adds or removes time (never below 10 seconds left).</summary>
    public void Adjust(NamedTimer timer, TimeSpan delta)
    {
        var remaining = timer.Remaining + delta;
        if (remaining < TimeSpan.FromSeconds(10))
        {
            remaining = TimeSpan.FromSeconds(10);
        }

        if (timer.IsPaused)
        {
            timer.PausedRemaining = remaining;
        }
        else
        {
            timer.EndAt = DateTime.Now + remaining;
        }

        if (remaining > timer.Duration)
        {
            timer.Duration = remaining;
        }

        Changed?.Invoke();
    }

    private void OnTick()
    {
        var finished = _timers.Where(t => !t.IsPaused && t.Remaining <= TimeSpan.Zero).ToList();
        foreach (var timer in finished)
        {
            _timers.Remove(timer);
        }

        Tick?.Invoke();
        foreach (var timer in finished)
        {
            Completed?.Invoke(timer);
        }

        if (finished.Count > 0)
        {
            StopIfIdle();
            Changed?.Invoke();
        }
    }

    private void StopIfIdle()
    {
        if (_timers.Count == 0)
        {
            _tick.Stop();
        }
    }

    public void Dispose() => _tick.Stop();
}
