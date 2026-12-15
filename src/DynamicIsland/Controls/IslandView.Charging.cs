using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace DynamicIsland.Controls;

/// <summary>
/// Plugging the charger in: the pill widens, a green ring fills up to the battery level around a
/// glowing bolt, then the label turns into an estimate of when the battery will be full.
/// </summary>
public partial class IslandView
{
    private const double ChargingPillWidth = 268;
    private const double ChargingToastWidth = 236;
    private const double DefaultToastWidth = 212;
    private const int ChargingToastMs = 3400;

    private double _toastPillWidth = ToastPillMinWidth;
    private DispatcherTimer? _chargingRingTimer;

    private void ShowChargingToast(int percent)
    {
        ShowToast(null, $"Charging · {percent}%", null, ChargingToastMs);
        if (!_toastVisible)
        {
            // A notification owns the pill right now.
            return;
        }

        var token = _toastToken;
        ToastGlyph.Visibility = Visibility.Collapsed;
        ToastRingHost.Visibility = Visibility.Visible;
        ToastBorder.Width = ChargingToastWidth;
        _toastPillWidth = ChargingPillWidth;
        RecomputePillWidth();

        FillChargingRing(Math.Clamp(percent, 0, 100) / 100.0);
        PulseBolt();

        RunAfter(1350, () =>
        {
            if (token != _toastToken || !_toastVisible)
            {
                return;
            }

            if (DescribeTimeToFull() is not { } full)
            {
                return;
            }

            var swap = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(120));
            swap.Completed += (_, _) =>
            {
                if (token != _toastToken)
                {
                    return;
                }

                ToastLabel.Text = full;
                ToastLabel.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180)));
            };
            ToastLabel.BeginAnimation(OpacityProperty, swap);
        });
    }

    /// <summary>Any other toast: back to the plain layout.</summary>
    private void ResetChargingToast()
    {
        _chargingRingTimer?.Stop();
        ToastRingHost.Visibility = Visibility.Collapsed;
        ToastBoltGlow.BeginAnimation(System.Windows.Media.Effects.DropShadowEffect.OpacityProperty, null);
        ToastBoltGlow.Opacity = 0;
        ToastLabel.BeginAnimation(OpacityProperty, null);
        ToastLabel.Opacity = 1;
        ToastBorder.Width = DefaultToastWidth;
        _toastPillWidth = ToastPillMinWidth;
    }

    private void FillChargingRing(double target)
    {
        _chargingRingTimer?.Stop();
        ToastRing.Data = null;

        var started = DateTime.Now;
        const double durationMs = 650;
        _chargingRingTimer ??= new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(16) };
        _chargingRingTimer.Tick -= OnChargingRingTick;
        _chargingRingTimer.Tick += OnChargingRingTick;
        _chargingRingTarget = target;
        _chargingRingStarted = started;
        _chargingRingDuration = durationMs;
        _chargingRingTimer.Start();
    }

    private double _chargingRingTarget;
    private DateTime _chargingRingStarted;
    private double _chargingRingDuration;

    private void OnChargingRingTick(object? sender, EventArgs e)
    {
        var t = Math.Clamp((DateTime.Now - _chargingRingStarted).TotalMilliseconds / _chargingRingDuration, 0, 1);
        var eased = 1 - Math.Pow(1 - t, 3);
        ToastRing.Data = BuildRingArc(_chargingRingTarget * eased, 11, 9.8);
        if (t >= 1)
        {
            _chargingRingTimer?.Stop();
        }
    }

    private void PulseBolt()
    {
        var glow = new DoubleAnimationUsingKeyFrames { BeginTime = TimeSpan.FromMilliseconds(280) };
        glow.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        glow.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(220))));
        glow.KeyFrames.Add(new EasingDoubleKeyFrame(0.25, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(520))));
        glow.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(760))));
        glow.KeyFrames.Add(new EasingDoubleKeyFrame(0.45, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(1200))));
        ToastBoltGlow.BeginAnimation(System.Windows.Media.Effects.DropShadowEffect.OpacityProperty, glow);
    }

    /// <summary>"Full in ~1h 10m", from the battery's own charge rate; null when Windows doesn't report one.</summary>
    private static string? DescribeTimeToFull()
    {
        try
        {
            var report = Windows.Devices.Power.Battery.AggregateBattery.GetReport();
            if (report.ChargeRateInMilliwatts is not int rate || rate <= 0 ||
                report.FullChargeCapacityInMilliwattHours is not int full ||
                report.RemainingCapacityInMilliwattHours is not int remaining ||
                full <= remaining)
            {
                return null;
            }

            var time = TimeSpan.FromHours((full - remaining) / (double)rate);
            if (time.TotalMinutes < 1 || time.TotalHours > 12)
            {
                return null;
            }

            return time.TotalHours >= 1
                ? $"Full in ~{(int)time.TotalHours}h {time.Minutes}m"
                : $"Full in ~{Math.Max(1, (int)Math.Round(time.TotalMinutes))}m";
        }
        catch
        {
            return null;
        }
    }
}
