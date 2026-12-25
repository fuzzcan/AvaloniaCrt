using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Look = AvaloniaCRT.ScreenEffectSettings;

namespace AvaloniaCRT.Demo;

public partial class MainWindow : Window
{
    // Each puts the look in use back into its own control.
    private readonly List<Action> _show = [];

    // True while controls are being set from the look, so they don't write it back.
    private bool _showing;

    public MainWindow()
    {
        InitializeComponent();
        ScreenEffectLayer.CoverWindow(this, WindowBorder);

        ThemeBox.SelectionChanged += (_, _) => Application.Current!.RequestedThemeVariant = ThemeBox.SelectedIndex switch
        {
            1 => ThemeVariant.Light,
            2 => ThemeVariant.Dark,
            _ => ThemeVariant.Default,
        };

        EnabledSwitch.IsCheckedChanged += (_, _) => Change(look => look.Enabled = EnabledSwitch.IsChecked == true);
        _show.Add(() => EnabledSwitch.IsChecked = ScreenEffectLayer.Look.Enabled);

        KindBox.SelectionChanged += (_, _) => Change(look => look.Kind = (ScreenEffectKind)KindBox.SelectedIndex);
        _show.Add(() => KindBox.SelectedIndex = (int)ScreenEffectLayer.Look.Kind);

        AddSlider("Pixel size", "Screen pixels per panel pixel; 1 is native", Look.MinPixelSize, Look.MaxPixelSize, l => l.PixelSize, (l, v) => l.PixelSize = v);
        AddSlider("Grid strength", "How distinct the subpixels or stripes are: 0 none, 1 with black between", 0, 1, l => l.GridStrength, (l, v) => l.GridStrength = v);
        AddSlider("Blockiness", "How much each panel pixel is one flat colour: 0 the sharp picture", 0, 1, l => l.Blockiness, (l, v) => l.Blockiness = v);
        AddSlider("Fringe", "Red and blue offset from green everywhere, in screen pixels", 0, Look.MaxFringe, l => l.Fringe, (l, v) => l.Fringe = v);
        AddSlider("Edge fringe", "Extra offset towards the edges", 0, Look.MaxFringe, l => l.EdgeFringe, (l, v) => l.EdgeFringe = v);
        AddSlider("Glow strength", "Light added around bright areas", 0, Look.MaxGlowStrength, l => l.GlowStrength, (l, v) => l.GlowStrength = v);
        AddSlider("Glow spread", "The glow's reach, in panel pixels", Look.MinGlowSpread, Look.MaxGlowSpread, l => l.GlowSpread, (l, v) => l.GlowSpread = v);
        AddSlider("Unevenness", "Random brightness difference between subpixels", 0, Look.MaxUnevenness, l => l.Unevenness, (l, v) => l.Unevenness = v);
        AddSlider("Grain", "Noise over everything", 0, Look.MaxGrain, l => l.Grain, (l, v) => l.Grain = v);
        AddSlider("Sway", "Sideways jitter of scan lines; 1 is a CRT in good order", 0, Look.MaxUnsteadiness, l => l.Sway, (l, v) => l.Sway = v, crtOnly: true);
        AddSlider("Sway height", "Scan lines that sway together as a band", Look.MinSwayHeight, Look.MaxSwayHeight, l => l.SwayHeight, (l, v) => l.SwayHeight = v, crtOnly: true);
        AddSlider("Sway coverage", "Share of the picture swaying at any moment", 0, 1, l => l.SwayCoverage, (l, v) => l.SwayCoverage = v, crtOnly: true);
        AddSlider("Flicker", "Brightness change from moment to moment", 0, Look.MaxUnsteadiness, l => l.Flicker, (l, v) => l.Flicker = v, crtOnly: true);
        AddSlider("Roll", "Darkness of the band rolling down the picture", 0, Look.MaxUnsteadiness, l => l.Roll, (l, v) => l.Roll = v, crtOnly: true);

        ResetButton.Click += (_, _) => ScreenEffectLayer.Use(new Look());

        ScreenEffectLayer.LookChanged += ShowLook;
        Closed += (_, _) => ScreenEffectLayer.LookChanged -= ShowLook;
        ShowLook();
    }

    private void AddSlider(string name, string about, double from, double to, Func<Look, double> get, Action<Look, double> set, bool crtOnly = false)
    {
        var label = new TextBlock { Text = name, VerticalAlignment = VerticalAlignment.Center };
        ToolTip.SetTip(label, crtOnly ? about + " (CRT only)" : about);
        var slider = new Slider { Minimum = from, Maximum = to, SmallChange = (to - from) / 200, LargeChange = (to - from) / 20 };
        var value = new TextBlock { VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Right };
        Grid.SetColumn(slider, 1);
        Grid.SetColumn(value, 2);
        Sliders.Children.Add(new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("150,*,64"),
            Children = { label, slider, value },
        });

        slider.ValueChanged += (_, _) => Change(look => set(look, slider.Value));
        _show.Add(() =>
        {
            var look = ScreenEffectLayer.Look;
            slider.Value = get(look);
            slider.IsEnabled = !crtOnly || look.Kind == ScreenEffectKind.Crt;
            value.Text = get(look).ToString("0.####");
        });
    }

    // Use only acts on a look that differs from the one in use, so a copy is changed.
    private void Change(Action<Look> change)
    {
        if (_showing)
        {
            return;
        }

        var look = ScreenEffectLayer.Look with { };
        change(look);
        ScreenEffectLayer.Use(look);
    }

    private void ShowLook()
    {
        _showing = true;
        foreach (var show in _show)
        {
            show();
        }

        _showing = false;
    }
}
