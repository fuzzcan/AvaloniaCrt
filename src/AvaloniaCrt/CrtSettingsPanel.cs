using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;

namespace AvaloniaCrt;

/// <summary>
/// Every setting of a CRT, each with a control to change it and a line on what it does, along with
/// the presets and a way to save the settings to a file and load them back. It changes the
/// settings every <see cref="CrtBoundary"/> shares, or those of the one it's given as
/// <see cref="Target"/>. It doesn't scroll: put it in a ScrollViewer where it needs to.
/// </summary>
public class CrtSettingsPanel : UserControl
{
    public static readonly StyledProperty<CrtBoundary?> TargetProperty = AvaloniaProperty.Register<CrtSettingsPanel, CrtBoundary?>(nameof(Target));

    // A setting's control goes beside its name from this width, and is this wide there.
    private const double WideFrom = 560;
    private const double ControlWidth = 340;

    private static readonly FilePickerFileType SettingsFile = new("CRT settings") { Patterns = ["*.json"] };

    private readonly StackPanel _rows = new() { Spacing = 10 };

    // Each puts the settings in use back into its own control.
    private readonly List<Action<CrtSettings>> _show = [];

    // Each lays one setting's row out for a wide or a narrow panel.
    private readonly List<Action<bool>> _place = [];

    private readonly TextBlock _fileNote = new() { TextWrapping = TextWrapping.Wrap, IsVisible = false };

    private bool _wide = true;

    // True while controls are being set from the settings, so they don't write them back.
    private bool _showing;

    public CrtSettingsPanel()
    {
        AddSwitch("Effect", "Shows the picture on the CRT, or as it is.", look => look.Enabled, (look, on) => look.Enabled = on);
        AddPresets();
        _rows.Children.Add(_fileNote);
        AddMask();
        AddSwitch("Monochrome", "A tube with one gun and one phosphor, as in a green or amber monitor. It has no mask.", look => look.Monochrome, (look, on) => look.Monochrome = on);
        AddPhosphor();

        AddSlider("Line height", "Screen pixels from one scan line to the next", CrtSettings.MinLineHeight, CrtSettings.MaxLineHeight, l => l.LineHeight, (l, v) => l.LineHeight = v);
        AddSlider("Spot size", "How wide a faint beam's spot is, in scan lines", CrtSettings.MinSpotSize, CrtSettings.MaxSpotSize, l => l.SpotSize, (l, v) => l.SpotSize = v);
        AddSlider("Bloom", "How much wider the spot is at full current: 1 is twice as wide", 0, CrtSettings.MaxBloom, l => l.Bloom, (l, v) => l.Bloom = v);
        AddSlider("Smear", "How far along a line the signal takes to change, in screen pixels", 0, CrtSettings.MaxSmear, l => l.Smear, (l, v) => l.Smear = v);
        AddSlider("Mask pitch", "Screen pixels across one set of red, green and blue phosphors", CrtSettings.MinMaskPitch, CrtSettings.MaxMaskPitch, l => l.MaskPitch, (l, v) => l.MaskPitch = v);
        AddSlider("Mask strength", "How much of the mask shows: 1 is each colour only on its own phosphors", 0, 1, l => l.MaskStrength, (l, v) => l.MaskStrength = v);
        AddSlider("Convergence", "How far from the green beam the red and blue land, in screen pixels", 0, CrtSettings.MaxConvergence, l => l.Convergence, (l, v) => l.Convergence = v);
        AddSlider("Edge convergence", "How much further apart they land towards the edges", 0, CrtSettings.MaxConvergence, l => l.EdgeConvergence, (l, v) => l.EdgeConvergence = v);
        AddSlider("Persistence", "How long the phosphors glow after the beam passes, in sweeps: from about 0.1, moving things leave trails", CrtSettings.MinPersistence, CrtSettings.MaxPersistence, l => l.Persistence, (l, v) => l.Persistence = v, evenRatios: true);
        AddSlider("Band", "How much of the screen's height the dark band covers that a camera catches where the beam is: 0 is none", 0, CrtSettings.MaxBand, l => l.Band, (l, v) => l.Band = v);
        AddSlider("Halation", "Light scattered inside the glass around bright areas", 0, CrtSettings.MaxHalation, l => l.Halation, (l, v) => l.Halation = v);
        AddSlider("Halation spread", "How far that light spreads, in scan lines", CrtSettings.MinHalationSpread, CrtSettings.MaxHalationSpread, l => l.HalationSpread, (l, v) => l.HalationSpread = v);
        AddSlider("Noise", "Noise on the signal, as a fraction of full white: 1 is static", 0, CrtSettings.MaxNoise, l => l.Noise, (l, v) => l.Noise = v, fineNearNone: true);
        AddSlider("Jitter", "How far a scan line can start early or late, in screen pixels", 0, CrtSettings.MaxJitter, l => l.Jitter, (l, v) => l.Jitter = v);
        AddSlider("Weave", "How far the picture weaves from side to side all the time, in screen pixels", 0, CrtSettings.MaxWeave, l => l.Weave, (l, v) => l.Weave = v);
        AddSlider("Weave bends", "How many bends the weave has down the screen", CrtSettings.MinWeaveBends, CrtSettings.MaxWeaveBends, l => l.WeaveBends, (l, v) => l.WeaveBends = v);
        AddSlider("Weave drift", "How fast the bends travel down the picture, in screens a second; below 0 they travel up", -CrtSettings.MaxWeaveDrift, CrtSettings.MaxWeaveDrift, l => l.WeaveDrift, (l, v) => l.WeaveDrift = v);
        AddSlider("Jolt size", "How far a jolt makes the picture weave at its start, in screen pixels", 0, CrtSettings.MaxJoltSize, l => l.JoltSize, (l, v) => l.JoltSize = v);
        AddSlider("Jolt length", "How long a jolt's weave takes to die away, in seconds", CrtSettings.MinJoltLength, CrtSettings.MaxJoltLength, l => l.JoltLength, (l, v) => l.JoltLength = v);
        AddSlider("Jolt every", "Seconds from one jolt to the next of its own accord; 0 is only when asked", 0, CrtSettings.MaxJoltEvery, l => l.JoltEvery, (l, v) => l.JoltEvery = v);

        var restore = new Button { Content = "Restore Defaults" };
        restore.Click += (_, _) => Change(look => new CrtSettings { Enabled = look.Enabled });
        var jolt = new Button { Content = "Jolt" };
        jolt.Click += (_, _) =>
        {
            if (Target is { } target)
            {
                target.Jolt();
            }
            else
            {
                Crt.Jolt();
            }
        };
        _rows.Children.Add(Divider());
        _rows.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { restore, jolt } });

        _rows.SizeChanged += (_, e) =>
        {
            var wide = e.NewSize.Width >= WideFrom;
            if (wide != _wide)
            {
                _wide = wide;
                foreach (var place in _place)
                {
                    place(wide);
                }
            }
        };
        Content = _rows;
    }

    /// <summary>
    /// The boundary whose settings these are. Null, as it starts, is the settings every boundary
    /// shares. A setting the boundary is given by name in markup stays as given whatever is set here.
    /// </summary>
    public CrtBoundary? Target
    {
        get => GetValue(TargetProperty);
        set => SetValue(TargetProperty, value);
    }

    private CrtSettings Now => Target?.Settings ?? Crt.Settings;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Crt.SettingsChanged += Show;
        Show();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        Crt.SettingsChanged -= Show;
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == TargetProperty)
        {
            if (change.OldValue is CrtBoundary before)
            {
                before.PropertyChanged -= TargetChanged;
            }

            if (change.NewValue is CrtBoundary after)
            {
                after.PropertyChanged += TargetChanged;
            }

            Show();
        }
    }

    private void TargetChanged(object? sender, AvaloniaPropertyChangedEventArgs change)
    {
        if (change.Property == CrtBoundary.SettingsProperty)
        {
            Show();
        }
    }

    // Settings are only noticed when they're new ones, so a copy is changed.
    private void Change(Func<CrtSettings, CrtSettings> change)
    {
        if (_showing)
        {
            return;
        }

        var look = change(Now with { });
        if (Target is { } target)
        {
            target.Settings = look;
        }
        else
        {
            Crt.Use(look);
        }
    }

    private void Change(Action<CrtSettings> change)
    {
        Change(look =>
        {
            change(look);
            return look;
        });
    }

    private void Show()
    {
        _showing = true;
        var look = Now;
        foreach (var show in _show)
        {
            show(look);
        }

        _showing = false;
    }

    // A row: the setting's name with what it does beneath, and its control. Side by side where
    // there's room, the control to the right and level with the middle of the text; otherwise the
    // control beneath the text. 'filling' is for a control that takes whatever width it's given.
    private TextBlock AddRow(string name, string about, Control control, bool filling = false)
    {
        var note = new TextBlock { Text = about, FontSize = 12, Opacity = 0.65, TextWrapping = TextWrapping.Wrap };
        var text = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center, Children = { new TextBlock { Text = name }, note } };
        control.VerticalAlignment = VerticalAlignment.Center;
        if (_rows.Children.Count > 0)
        {
            _rows.Children.Add(Divider());
        }

        _rows.Children.Add(new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            RowDefinitions = new RowDefinitions("Auto,Auto"),
            Children = { text, control },
        });

        void Place(bool wide)
        {
            Grid.SetColumnSpan(text, wide ? 1 : 2);
            text.Margin = new Thickness(0, 0, wide ? 24 : 0, wide ? 0 : 4);
            Grid.SetRow(control, wide ? 0 : 1);
            Grid.SetColumn(control, wide ? 1 : 0);
            Grid.SetColumnSpan(control, wide ? 1 : 2);
            control.HorizontalAlignment = filling && !wide ? HorizontalAlignment.Stretch : wide ? HorizontalAlignment.Right : HorizontalAlignment.Left;
            if (filling)
            {
                control.Width = wide ? ControlWidth : double.NaN;
            }
        }

        _place.Add(Place);
        Place(_wide);
        return note;
    }

    // A faint line between one setting and the next, in either theme.
    private static Border Divider() => new() { Height = 1, Background = Brushes.Gray, Opacity = 0.3 };

    private void AddSwitch(string name, string about, Func<CrtSettings, bool> get, Action<CrtSettings, bool> set)
    {
        var toggle = new ToggleSwitch { OnContent = "On", OffContent = "Off" };
        toggle.IsCheckedChanged += (_, _) => Change(look => set(look, toggle.IsChecked == true));
        _show.Add(look => toggle.IsChecked = get(look));
        AddRow(name, about, toggle);
    }

    // 'evenRatios' is for a setting whose small values matter as much as its large: each step along
    // the slider then multiplies it by the same amount, rather than adding the same amount.
    // 'fineNearNone' is for one that starts at nothing and is mostly used near it: the slider
    // goes by the value's cube root, so its first fifth covers the first hundredth.
    private void AddSlider(string name, string about, double from, double to, Func<CrtSettings, double> get, Action<CrtSettings, double> set, bool evenRatios = false, bool fineNearNone = false)
    {
        double Along(double value) => evenRatios ? Math.Log(Math.Clamp(value, from, to)) : fineNearNone ? Math.Cbrt(value) : value;
        double Value(double along) => evenRatios ? Math.Exp(along) : fineNearNone ? along * along * along : along;
        var (first, last) = (Along(from), Along(to));
        var slider = new Slider { Minimum = first, Maximum = last, SmallChange = (last - first) / 200, LargeChange = (last - first) / 20 };
        var value = new TextBlock { VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Right };
        Grid.SetColumn(value, 1);
        slider.ValueChanged += (_, _) => Change(look => set(look, Value(slider.Value)));
        _show.Add(look =>
        {
            slider.Value = Along(get(look));
            value.Text = get(look).ToString("0.####");
        });
        AddRow(name, about, new Grid { ColumnDefinitions = new ColumnDefinitions("*,64"), Children = { slider, value } }, filling: true);
    }

    // The presets, with the settings' file beside them. A preset keeps the effect on or off as it
    // is, and is the one picked for as long as the settings are still its own.
    private void AddPresets()
    {
        var presets = new Dropdown { Width = 220, PlaceholderText = "Custom", ItemsSource = CrtPresets.All };
        presets.SelectionChanged += (_, _) =>
        {
            if (presets.SelectedItem is CrtPreset preset)
            {
                Change(look => preset.Settings with { Enabled = look.Enabled });
            }
        };
        var load = new Button { Content = "Load…" };
        load.Click += async (_, _) => await Load();
        var export = new Button { Content = "Export…" };
        export.Click += async (_, _) => await Export();
        foreach (var control in new Control[] { presets, load, export })
        {
            control.Margin = new Thickness(0, 0, 8, 4);
        }

        var note = AddRow("Preset", "", new WrapPanel { Children = { presets, load, export } });
        _show.Add(look =>
        {
            var same = look with { Enabled = true };
            var preset = CrtPresets.All.FirstOrDefault(preset => preset.Settings == same);
            presets.SelectedItem = preset;
            note.Text = preset?.Description ?? "Settings of your own.";
        });
    }

    private void AddMask()
    {
        var mask = new Dropdown { Width = 220, ItemsSource = new[] { "Aperture grille", "Slot mask", "Shadow mask" } };
        mask.SelectionChanged += (_, _) =>
        {
            if (mask.SelectedIndex >= 0)
            {
                Change(look => look.Mask = (CrtMask)mask.SelectedIndex);
            }
        };
        _show.Add(look =>
        {
            mask.SelectedIndex = (int)look.Mask;
            mask.IsEnabled = !look.Monochrome;
        });
        AddRow("Mask", "What keeps each beam to its own colour's phosphors: unbroken stripes, stripes broken into bricks, or dots in threes.", mask);
    }

    // The colour as #RRGGBB, with the three it most often was a click away.
    private void AddPhosphor()
    {
        var swatch = new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(4), BorderBrush = Brushes.Gray, BorderThickness = new Thickness(1) };
        var hex = new TextBox { Width = 110, MaxLength = 7 };
        hex.TextChanged += (_, _) =>
        {
            if (hex.Text is { Length: 7 } text && Color.TryParse(text, out _))
            {
                Change(look => look.Phosphor = text.ToUpperInvariant());
            }
        };
        var row = new WrapPanel { Children = { swatch, hex } };
        foreach (var (name, colour) in new[] { ("Green", CrtSettings.GreenPhosphor), ("Amber", CrtSettings.AmberPhosphor), ("White", CrtSettings.WhitePhosphor) })
        {
            var button = new Button { Content = name };
            button.Click += (_, _) => Change(look => look.Phosphor = colour);
            row.Children.Add(button);
        }

        foreach (var control in row.Children)
        {
            control.Margin = new Thickness(0, 0, 8, 4);
        }

        _show.Add(look =>
        {
            // Left alone while it says the same, so typing isn't interrupted.
            if (!string.Equals(hex.Text, look.Phosphor, StringComparison.OrdinalIgnoreCase))
            {
                hex.Text = look.Phosphor;
            }

            swatch.Background = Color.TryParse(look.Phosphor, out var colour) ? new SolidColorBrush(colour) : null;
            row.IsEnabled = look.Monochrome;
        });
        AddRow("Phosphor", "The colour a monochrome tube glows, as #RRGGBB.", row);
    }

    private async Task Export()
    {
        if (TopLevel.GetTopLevel(this) is not { } window)
        {
            return;
        }

        var file = await window.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Export settings",
            SuggestedFileName = "crt-settings.json",
            DefaultExtension = "json",
            FileTypeChoices = [SettingsFile],
        });
        if (file is null)
        {
            return;
        }

        try
        {
            await using var stream = await file.OpenWriteAsync();
            await using var writer = new StreamWriter(stream);
            await writer.WriteAsync(Now.ToJson());
            Note($"Exported to {file.Name}.");
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            Note($"Couldn't export to {file.Name}: {problem.Message}");
        }
    }

    private async Task Load()
    {
        if (TopLevel.GetTopLevel(this) is not { } window)
        {
            return;
        }

        var files = await window.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Load settings",
            AllowMultiple = false,
            FileTypeFilter = [SettingsFile],
        });
        if (files.Count == 0)
        {
            return;
        }

        try
        {
            await using var stream = await files[0].OpenReadAsync();
            using var reader = new StreamReader(stream);
            if (CrtSettings.FromJson(await reader.ReadToEndAsync()) is { } look)
            {
                Change(_ => look);
                Note($"Loaded {files[0].Name}.");
            }
            else
            {
                Note($"{files[0].Name} isn't a settings file.");
            }
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            Note($"Couldn't load {files[0].Name}: {problem.Message}");
        }
    }

    // A dropdown the mouse wheel doesn't change while it's shut, so scrolling a page of settings
    // past one can't alter it. The wheel is left for whatever scrolls the page.
    private sealed class Dropdown : ComboBox
    {
        protected override Type StyleKeyOverride => typeof(ComboBox);

        protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
        {
            if (IsDropDownOpen)
            {
                base.OnPointerWheelChanged(e);
            }
        }
    }

    // Says how the last export or load went.
    private void Note(string text)
    {
        _fileNote.Text = text;
        _fileNote.IsVisible = true;
    }
}
