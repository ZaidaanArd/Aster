using System.Diagnostics;
using DynamicIsland.Services;

namespace DynamicIsland.Controls;

/// <summary>
/// Smart clipboard: copying a link, a colour code or a sum makes the pill offer something useful
/// for a few seconds: open the link, copy the colour in the other format, or copy the answer.
/// </summary>
public partial class IslandView
{
    private const int SmartToastMs = 4200;

    private ClipboardService? _clipboard;
    private DateTime _ignoreSmartUntil = DateTime.MinValue;

    /// <summary>Aster is about to copy something itself; don't offer suggestions for it.</summary>
    private void IgnoreNextSmartClipboard() => _ignoreSmartUntil = DateTime.UtcNow.AddMilliseconds(800);

    private void OnSmartClipboardText(string text)
    {
        if (DateTime.UtcNow < _ignoreSmartUntil)
        {
            _ignoreSmartUntil = DateTime.MinValue;
            return;
        }

        if (!_settings.Current.SmartClipboard || _settings.Current.Silenced || MeetingActive ||
            _gameSession is not null || _expanded || _peekActive || !IsVisible)
        {
            return;
        }

        var suggestion = ClipboardSmart.Classify(text);
        if (suggestion is not null)
        {
            ShowSmartClipboard(suggestion);
        }
    }

    private void ShowSmartClipboard(ClipSuggestion suggestion)
    {
        switch (suggestion.Kind)
        {
            case ClipKind.Link:
                ShowToast(
                    "\uE774",
                    $"Open {suggestion.Label}",
                    null,
                    SmartToastMs,
                    () => OpenCopiedLink(suggestion.Value));
                break;

            case ClipKind.Color:
                var otherFormat = suggestion.Value.StartsWith('#') ? "hex" : "rgb";
                ShowToast(
                    null,
                    $"{suggestion.Label} \u00B7 Copy as {otherFormat}",
                    null,
                    SmartToastMs,
                    () => CopySmartValue(suggestion.Value, $"Copied {suggestion.Value}"),
                    swatch: suggestion.Swatch);
                break;

            case ClipKind.Math:
                ShowToast(
                    "\uE8EF",
                    $"{suggestion.Label} \u00B7 Copy",
                    null,
                    SmartToastMs,
                    () => CopySmartValue(suggestion.Value, $"Copied {suggestion.Value}"));
                break;
        }
    }

    private void CopySmartValue(string value, string confirmation)
    {
        if (_clipboard?.CopyText(value) == true)
        {
            ShowToast("\uE73E", confirmation, null, 1400);
        }
    }

    private void OpenCopiedLink(string url)
    {
        // Classify only lets http(s) through, but check again right before handing it to the shell.
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
            HideToast();
        }
        catch (Exception ex)
        {
            DebugLog.Write($"smart clipboard: open link failed {ex.Message}");
        }
    }
}
