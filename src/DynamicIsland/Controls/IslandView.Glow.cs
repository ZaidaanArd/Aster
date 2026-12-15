using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using DynamicIsland.Services;

namespace DynamicIsland.Controls;

/// <summary>
/// When a notification arrives, a rim behind the island glows twice in the app's own color:
/// green for WhatsApp, blurple for Discord. Aster's own peeks use their usual colors.
/// </summary>
public partial class IslandView
{
    private static readonly Color SoftWhiteGlow = Color.FromRgb(0xE6, 0xEC, 0xF5);
    private static readonly Color ScreenshotGlow = Color.FromRgb(0x8F, 0xD3, 0xFF);
    private static readonly Color DownloadGlow = Color.FromRgb(0x4F, 0xA3, 0xFF);

    private readonly Dictionary<string, Color> _appGlowColors = new(StringComparer.OrdinalIgnoreCase);

    private void PulseGlow(IslandNotification notification)
    {
        if (!_settings.Current.NotificationGlow || !IsVisible)
        {
            return;
        }

        var color = GlowColorFor(notification);
        NotificationGlowEffect.Color = color;
        NotificationGlowBorder.BorderBrush = new SolidColorBrush(color);
        NotificationGlowBorder.Visibility = Visibility.Visible;

        var pulse = new DoubleAnimationUsingKeyFrames();
        pulse.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        pulse.KeyFrames.Add(new EasingDoubleKeyFrame(0.9, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(260)), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
        pulse.KeyFrames.Add(new EasingDoubleKeyFrame(0.4, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(620)), new SineEase { EasingMode = EasingMode.EaseInOut }));
        pulse.KeyFrames.Add(new EasingDoubleKeyFrame(0.9, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(940)), new SineEase { EasingMode = EasingMode.EaseInOut }));
        pulse.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(1650)), new QuadraticEase { EasingMode = EasingMode.EaseIn }));
        pulse.Completed += (_, _) =>
        {
            if (NotificationGlowBorder.Opacity <= 0.01)
            {
                NotificationGlowBorder.Visibility = Visibility.Collapsed;
            }
        };
        NotificationGlowBorder.BeginAnimation(OpacityProperty, pulse);
    }

    private void StopGlow()
    {
        if (NotificationGlowBorder.Visibility != Visibility.Visible)
        {
            return;
        }

        var fade = new DoubleAnimation(NotificationGlowBorder.Opacity, 0, TimeSpan.FromMilliseconds(160));
        fade.Completed += (_, _) => NotificationGlowBorder.Visibility = Visibility.Collapsed;
        NotificationGlowBorder.BeginAnimation(OpacityProperty, fade);
    }

    private Color GlowColorFor(IslandNotification notification)
    {
        switch (notification.Kind)
        {
            case NotificationKind.Screenshot:
                return ScreenshotGlow;
            case NotificationKind.Timer:
                return ((SolidColorBrush)TimerBrush).Color;
            case NotificationKind.Prayer:
                return ((SolidColorBrush)PrayerBrush).Color;
            case NotificationKind.Summary:
                return _accentColor;
            case NotificationKind.Download:
                return DownloadGlow;
        }

        if (_appGlowColors.TryGetValue(notification.AppId, out var cached))
        {
            return cached;
        }

        var icon = AppIdentity.FromAumid(notification.AppId).Icon as BitmapSource;
        var color = ArtworkAccent.VividColor(icon) ?? SoftWhiteGlow;
        _appGlowColors[notification.AppId] = color;
        return color;
    }
}
