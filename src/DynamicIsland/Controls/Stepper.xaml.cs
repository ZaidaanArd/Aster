using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace DynamicIsland.Controls;

/// <summary>
/// Compact "− value +" number picker (press and hold to repeat, mouse wheel works too).
/// <see cref="Text"/> mirrors <see cref="Value"/> so settings code written for text boxes keeps working.
/// <see cref="ValueChanged"/> fires only for user changes, not when the value is set from code.
/// </summary>
public partial class Stepper : UserControl
{
    private int _value;

    public Stepper()
    {
        InitializeComponent();
        MouseWheel += OnWheel;
        Render();
    }

    public event EventHandler? ValueChanged;

    public int Minimum { get; set; }

    public int Maximum { get; set; } = 100;

    public int Step { get; set; } = 1;

    /// <summary>Shown after the number, e.g. "min" or "%".</summary>
    public string Suffix { get; set; } = string.Empty;

    /// <summary>Formats the value as a two-digit hour ("08:00") instead of a plain number.</summary>
    public bool IsHour { get; set; }

    public int Value
    {
        get => _value;
        set
        {
            _value = Math.Clamp(value, Minimum, Maximum);
            Render();
        }
    }

    public string Text
    {
        get => _value.ToString(CultureInfo.InvariantCulture);
        set
        {
            if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
            {
                Value = parsed;
            }
        }
    }

    private void OnMinusClick(object sender, RoutedEventArgs e) => Nudge(-Step);

    private void OnPlusClick(object sender, RoutedEventArgs e) => Nudge(Step);

    private void OnWheel(object sender, MouseWheelEventArgs e)
    {
        Nudge(e.Delta > 0 ? Step : -Step);
        e.Handled = true;
    }

    private void Nudge(int delta)
    {
        var next = Math.Clamp(_value + delta, Minimum, Maximum);
        if (next == _value)
        {
            return;
        }

        _value = next;
        Render();
        ValueChanged?.Invoke(this, EventArgs.Empty);
    }

    private void Render()
    {
        if (ValueText is null)
        {
            return;
        }

        var number = IsHour ? $"{_value:00}:00" : _value.ToString(CultureInfo.CurrentCulture);
        ValueText.Text = string.IsNullOrEmpty(Suffix) ? number : $"{number} {Suffix}";
        MinusButton.IsEnabled = _value > Minimum;
        PlusButton.IsEnabled = _value < Maximum;
    }
}
