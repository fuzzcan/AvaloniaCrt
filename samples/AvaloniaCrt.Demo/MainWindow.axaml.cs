using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;

namespace AvaloniaCrt.Demo;

public partial class MainWindow : Window
{
    public MainWindow()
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

    private void ZoomWithWheel(object? sender, PointerWheelEventArgs e)
    {
        if (e.KeyModifiers.HasFlag(KeyModifiers.Control) && e.Delta.Y != 0)
        {
            SetInterfaceSize(SizeSlider.Value + (0.1 * Math.Sign(e.Delta.Y)));
            e.Handled = true;
        }
    }
}
