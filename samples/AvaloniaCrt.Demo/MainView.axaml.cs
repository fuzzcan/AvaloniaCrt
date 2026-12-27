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

        EffectToggle.IsCheckedChanged += (_, _) =>
        {
            var on = EffectToggle.IsChecked == true;
            if (Crt.Settings.Enabled != on)
            {
                Crt.Use(Crt.Settings with { Enabled = on });
            }
        };
        ShowEnabled();

        Root.SizeChanged += (_, e) => PlaceHeader(e.NewSize.Width >= WideFrom);
        PlaceHeader(false);
    }

    // The width, at the current interface size, from which the header has two columns.
    private const double WideFrom = 1000;

    // Arranges the parts of the header below the title. Narrow: the demo's settings, the presets,
    // the colours and the nested display, in one column. Wide: the demo's settings beside the
    // presets, then the colours beside the nested display.
    private void PlaceHeader(bool wide)
    {
        Header.RowDefinitions = new RowDefinitions(wide ? "Auto,Auto,Auto" : "Auto,Auto,Auto,Auto,Auto");

        Place(DemoSettings, 1, 0);
        Place(Presets, wide ? 1 : 2, wide ? 1 : 0);
        Place(Swatches, wide ? 2 : 3, 0);
        Place(Terminal, wide ? 2 : 4, wide ? 1 : 0);

        void Place(Control part, int row, int column)
        {
            Grid.SetRow(part, row);
            Grid.SetColumn(part, column);
            Grid.SetColumnSpan(part, wide ? 1 : 2);
        }
    }

    // Shows the effect's on/off state in the header's switch, which other controls can change too.
    private void ShowEnabled() => EffectToggle.IsChecked = Crt.Settings.Enabled;

    // The scale at an interface size of 100%. The whole interface is enlarged, not only its text,
    // so that the Fluent theme's 14-point text is 16 and its toggles, sliders and spacing stay in
    // proportion. Larger text is easier to read through the effect.
    private const double BaseScale = 16.0 / 14;

    // The interface size is a demo setting, not one of the effect's settings. 1 is the designed
    // size.
    private void SetInterfaceSize(double size)
    {
        size = Math.Clamp(Math.Round(size * 10) / 10, SizeSlider.Minimum, SizeSlider.Maximum);
        Zoom.LayoutTransform = new ScaleTransform(size * BaseScale, size * BaseScale);
        SizeSlider.Value = size;
        SizeText.Text = $"{size * 100:0}%";
    }

    // Key events go to the focused control, or to the top level when nothing has focus, so the
    // shortcut is handled on the top level to work in both cases.
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Crt.SettingsChanged += ShowEnabled;
        ShowEnabled();
        TopLevel.GetTopLevel(this)?.AddHandler(KeyDownEvent, ResetSizeWithKey, RoutingStrategies.Tunnel);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        TopLevel.GetTopLevel(this)?.RemoveHandler(KeyDownEvent, ResetSizeWithKey);
        Crt.SettingsChanged -= ShowEnabled;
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
