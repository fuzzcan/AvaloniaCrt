using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;

namespace AvaloniaCrt.Demo;

public partial class MainView : UserControl
{
    public MainView()
    {
        InitializeComponent();

        ThemeBox.SelectionChanged += (_, _) => Application.Current!.RequestedThemeVariant = ThemeBox.SelectedIndex switch
        {
            1 => ThemeVariant.Light,
            2 => ThemeVariant.Dark,
            _ => ThemeVariant.Default,
        };

        SizeSlider.ValueChanged += (_, _) => SetInterfaceSize(SizeSlider.Value);
        // Handled before the settings' scroll viewer sees the wheel event, otherwise it would
        // scroll as well.
        AddHandler(PointerWheelChangedEvent, ZoomWithWheel, RoutingStrategies.Tunnel);
        SetInterfaceSize(1);

        TerminalJoltButton.Click += (_, _) => Terminal.Jolt();
    }

    // The interface size is a demo setting, not one of the effect's settings. 1 is the designed
    // size.
    private void SetInterfaceSize(double size)
    {
        size = Math.Clamp(Math.Round(size * 10) / 10, SizeSlider.Minimum, SizeSlider.Maximum);
        Zoom.LayoutTransform = new ScaleTransform(size, size);
        SizeSlider.Value = size;
        SizeText.Text = $"{size * 100:0}%";
    }

    // Key events go to the focused control, or to the top level when nothing has focus, so the
    // shortcut is handled on the top level to work in both cases.
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        TopLevel.GetTopLevel(this)?.AddHandler(KeyDownEvent, ResetSizeWithKey, RoutingStrategies.Tunnel);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        TopLevel.GetTopLevel(this)?.RemoveHandler(KeyDownEvent, ResetSizeWithKey);
        base.OnDetachedFromVisualTree(e);
    }

    // Ctrl+0 resets the interface size. In the browser, a handled key is not passed on, so the
    // page zoom is not reset as well.
    private void ResetSizeWithKey(object? sender, KeyEventArgs e)
    {
        if (e.KeyModifiers == KeyModifiers.Control && e.Key is Key.D0 or Key.NumPad0)
        {
            SetInterfaceSize(1);
            e.Handled = true;
        }
    }

    private void ZoomWithWheel(object? sender, PointerWheelEventArgs e)
    {
        if (e.KeyModifiers.HasFlag(KeyModifiers.Control) && e.Delta.Y != 0)
        {
            SetInterfaceSize(SizeSlider.Value + (0.1 * Math.Sign(e.Delta.Y)));
            e.Handled = true;
        }
    }
}
