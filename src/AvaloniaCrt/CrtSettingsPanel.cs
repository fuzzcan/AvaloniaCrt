using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;

namespace AvaloniaCrt;

/// <summary>The rows of a <see cref="CrtSettingsPanel"/> to show.</summary>
public enum CrtSettingsPanelPart
{
    /// <summary>Every row.</summary>
    All,

    /// <summary>The on/off switch.</summary>
    Switch,

    /// <summary>The preset row, with its load, export and restore buttons.</summary>
    Presets,

    /// <summary>Every individual setting.</summary>
    Details,
}

/// <summary>
/// A settings editor for the CRT effect: a control and a description for every setting, a preset
/// picker, and buttons to save the settings to a file and load them back. It edits the global
/// settings shared by every <see cref="CrtBoundary"/>, or those of the boundary set as <see
/// cref="Target"/>. It does not scroll by itself: put it in a ScrollViewer if needed.
/// </summary>
public class CrtSettingsPanel : UserControl
{
    public static readonly StyledProperty<CrtSettingsPanelPart> PartProperty = AvaloniaProperty.Register<CrtSettingsPanel, CrtSettingsPanelPart>(nameof(Part));

    public static readonly StyledProperty<CrtBoundary?> TargetProperty = AvaloniaProperty.Register<CrtSettingsPanel, CrtBoundary?>(nameof(Target));

    // The panel width from which a setting's control is placed beside its label, and the control's
    // width in that layout.
    private const double WideFrom = 560;
    private const double ControlWidth = 340;

    private static readonly FilePickerFileType SettingsFile = new("CRT settings") { Patterns = ["*.json"] };

    // The rows of the three parts (see CrtSettingsPanelPart), the dividers between them, and the
    // panel that holds them all.
    private readonly StackPanel _switchRows = new() { Spacing = 10 };
    private readonly StackPanel _presetRows = new() { Spacing = 10 };
    private readonly StackPanel _detailRows = new() { Spacing = 10 };
    private readonly Border _afterSwitch = Divider();
    private readonly Border _afterPresets = Divider();
    private readonly StackPanel _all = new() { Spacing = 10 };

    // The part that rows are currently being added to.
    private StackPanel _rows;

    // Each action copies the current settings back into its control.
    private readonly List<Action<CrtSettings>> _show = [];

    // Each action lays out one setting's row for a wide or a narrow panel.
    private readonly List<Action<bool>> _place = [];

    private readonly TextBlock _fileNote = new() { TextWrapping = TextWrapping.Wrap, IsVisible = false };

    private bool _wide = true;

    // The description under each setting's name. Their font size follows the panel's.
    private readonly List<TextBlock> _notes = [];

    // Descriptions are smaller than the panel's text: 12 at the Fluent theme's default size of 14.
    private double NoteSize => FontSize * 6 / 7;

    // True while controls are being updated from the settings, so they do not write the values
    // back.
    private bool _showing;

    public CrtSettingsPanel()
    {
        // The Fluent theme reads these when it draws a slider's handle. They make the handle a thin
        // vertical line instead of a circle. Other themes ignore them.
        Resources["SliderHorizontalThumbWidth"] = 4.0;
        Resources["SliderThumbCornerRadius"] = new CornerRadius(2);

        _rows = _switchRows;
        AddSwitch("Effect", "Turns the CRT effect on or off.", look => look.Enabled, (look, on) => look.Enabled = on);
        _rows = _presetRows;
        AddPresets();
        _rows.Children.Add(_fileNote);
        _rows = _detailRows;
        AddMask();
        AddSwitch("Monochrome", "Single-gun, single-phosphor tube, as in a green or amber monitor. Disables the mask and convergence.", look => look.Monochrome, (look, on) => look.Monochrome = on);
        AddPhosphor();

        AddSlider("Line height", "Scanline spacing, in screen pixels", CrtSettings.MinLineHeight, CrtSettings.MaxLineHeight, l => l.LineHeight, (l, v) => l.LineHeight = v);
        AddSlider("Spot size", "Beam spot width at low brightness, in scanlines", CrtSettings.MinSpotSize, CrtSettings.MaxSpotSize, l => l.SpotSize, (l, v) => l.SpotSize = v);
        AddSlider("Bloom", "How much the spot widens at full brightness: 1 doubles its width", 0, CrtSettings.MaxBloom, l => l.Bloom, (l, v) => l.Bloom = v);
        AddSlider("Smear", "Distance the signal takes to respond to a change along a scanline, in screen pixels", 0, CrtSettings.MaxSmear, l => l.Smear, (l, v) => l.Smear = v);
        AddSlider("Mask pitch", "Width of one set of red, green and blue phosphors, in screen pixels", CrtSettings.MinMaskPitch, CrtSettings.MaxMaskPitch, l => l.MaskPitch, (l, v) => l.MaskPitch = v);
        AddSlider("Mask strength", "Mask intensity: at 1, each colour is visible only on its own phosphors", 0, 1, l => l.MaskStrength, (l, v) => l.MaskStrength = v);
        AddSlider("Convergence", "Offset of the red and blue beams from the green beam, in screen pixels", 0, CrtSettings.MaxConvergence, l => l.Convergence, (l, v) => l.Convergence = v);
        AddSlider("Edge convergence", "Additional offset towards the edges of the screen", 0, CrtSettings.MaxConvergence, l => l.EdgeConvergence, (l, v) => l.EdgeConvergence = v);
        AddSlider("Persistence", "Phosphor decay time, in sweeps: from about 0.1, moving content leaves trails", CrtSettings.MinPersistence, CrtSettings.MaxPersistence, l => l.Persistence, (l, v) => l.Persistence = v, evenRatios: true);
        AddSlider("Band", "Height of the dark rolling band a camera captures at the beam's position, as a fraction of the screen height: 0 disables it", 0, CrtSettings.MaxBand, l => l.Band, (l, v) => l.Band = v);
        AddSlider("Halation", "Light scattered inside the glass around bright areas", 0, CrtSettings.MaxHalation, l => l.Halation, (l, v) => l.Halation = v);
        AddSlider("Halation spread", "Radius of that scattering, in scanlines", CrtSettings.MinHalationSpread, CrtSettings.MaxHalationSpread, l => l.HalationSpread, (l, v) => l.HalationSpread = v);
        AddSlider("Noise", "Signal noise amplitude, as a fraction of full white: 1 is static", 0, CrtSettings.MaxNoise, l => l.Noise, (l, v) => l.Noise = v, fineNearNone: true);
        AddSlider("Jitter", "Maximum horizontal offset of a scanline's start, in screen pixels", 0, CrtSettings.MaxJitter, l => l.Jitter, (l, v) => l.Jitter = v);
        AddSlider("Weave", "Amplitude of the constant horizontal weave, in screen pixels", 0, CrtSettings.MaxWeave, l => l.Weave, (l, v) => l.Weave = v);
        AddSlider("Weave bends", "Number of bends in the weave over the height of the screen", CrtSettings.MinWeaveBends, CrtSettings.MaxWeaveBends, l => l.WeaveBends, (l, v) => l.WeaveBends = v);
        AddSlider("Weave drift", "Speed at which the bends travel down the screen, in screen heights per second; negative values travel up", -CrtSettings.MaxWeaveDrift, CrtSettings.MaxWeaveDrift, l => l.WeaveDrift, (l, v) => l.WeaveDrift = v);
        AddSlider("Jolt size", "Initial weave amplitude of a jolt, in screen pixels", 0, CrtSettings.MaxJoltSize, l => l.JoltSize, (l, v) => l.JoltSize = v);
        AddSlider("Jolt length", "Time a jolt takes to decay, in seconds", CrtSettings.MinJoltLength, CrtSettings.MaxJoltLength, l => l.JoltLength, (l, v) => l.JoltLength = v);
        AddSlider("Jolt every", "Interval between automatic jolts, in seconds; 0 means only when triggered", 0, CrtSettings.MaxJoltEvery, l => l.JoltEvery, (l, v) => l.JoltEvery = v);
        AddJolt();
        AddSlider("Frame rate", "Redraws per second while the content is not changing: higher is smoother and uses more GPU time", CrtSettings.MinFrameRate, CrtSettings.MaxFrameRate, l => l.FrameRate, (l, v) => l.FrameRate = Math.Round(v));

        _all.Children.AddRange([_switchRows, _afterSwitch, _presetRows, _afterPresets, _detailRows]);
        _all.SizeChanged += (_, e) =>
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
        Content = _all;
        ShowPart();
    }

    /// <summary>
    /// The boundary whose settings the panel edits. Null, the default, edits the global settings. A
    /// setting that the boundary sets as a property in XAML keeps that value regardless of the
    /// panel.
    /// </summary>
    public CrtBoundary? Target
    {
        get => GetValue(TargetProperty);
        set => SetValue(TargetProperty, value);
    }

    /// <summary>
    /// Which of the panel's rows are shown. The default is all of them. Panels with different parts
    /// can be placed in different places, for example the switch and the presets in a fixed header
    /// and the details in a scrolling area; they stay in step because they edit the same settings.
    /// </summary>
    public CrtSettingsPanelPart Part
    {
        get => GetValue(PartProperty);
        set => SetValue(PartProperty, value);
    }

    private void ShowPart()
    {
        var all = Part == CrtSettingsPanelPart.All;
        _switchRows.IsVisible = all || Part == CrtSettingsPanelPart.Switch;
        _presetRows.IsVisible = all || Part == CrtSettingsPanelPart.Presets;
        _detailRows.IsVisible = all || Part == CrtSettingsPanelPart.Details;
        _afterSwitch.IsVisible = _afterPresets.IsVisible = all;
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
        if (change.Property == FontSizeProperty)
        {
            foreach (var note in _notes)
            {
                note.FontSize = NoteSize;
            }
        }
        else if (change.Property == PartProperty)
        {
            ShowPart();
        }
        else if (change.Property == TargetProperty)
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

    // Settings changes are only detected on a new object, so a copy is modified.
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

    // A row: the setting's name with its description below, and its control. When there is room
    // they are side by side, with the control on the right and vertically centred on the text.
    // Otherwise the control is below the text. 'filling' is for a control that stretches to the
    // available width.
    private TextBlock AddRow(string name, string about, Control control, bool filling = false)
    {
        var note = new TextBlock { Text = about, FontSize = NoteSize, Opacity = 0.65, TextWrapping = TextWrapping.Wrap };
        _notes.Add(note);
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

    // A faint separator line between settings, visible in both themes.
    private static Border Divider() => new() { Height = 1, Background = Brushes.Gray, Opacity = 0.3 };

    private void AddSwitch(string name, string about, Func<CrtSettings, bool> get, Action<CrtSettings, bool> set)
    {
        var toggle = new ToggleSwitch { OnContent = "On", OffContent = "Off" };
        toggle.IsCheckedChanged += (_, _) => Change(look => set(look, toggle.IsChecked == true));
        _show.Add(look => toggle.IsChecked = get(look));
        AddRow(name, about, toggle);
    }

    // 'evenRatios' is for a setting whose small values matter as much as its large ones: the slider
    // is logarithmic, so each step multiplies the value by the same factor. 'fineNearNone' is for a
    // setting that starts at zero and is mostly used near zero: the slider maps the value's cube
    // root, so its first fifth covers the first hundredth of the range.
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

    // A button that triggers a jolt on the target boundary, or on every boundary if there is no target.
    private void AddJolt()
    {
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
        AddRow("Jolt now", "Triggers a jolt with the size and length set above.", jolt);
    }

    // The preset picker, with the load, export and restore buttons in a line below it. Together
    // they are as wide as a slider, so they line up with the other rows' controls. Applying a preset keeps the
    // current Enabled state and frame rate, which are not properties of a device. The preset stays
    // selected for as long as the other settings still equal it.
    private void AddPresets()
    {
        var presets = new Dropdown { HorizontalAlignment = HorizontalAlignment.Stretch, PlaceholderText = "Custom", ItemsSource = CrtPresets.All };
        presets.SelectionChanged += (_, _) =>
        {
            if (presets.SelectedItem is CrtPreset preset)
            {
                Change(look => preset.Settings with { Enabled = look.Enabled, FrameRate = look.FrameRate });
            }
        };
        var load = new Button { Content = "Load…" };
        load.Click += async (_, _) => await Load();
        var export = new Button { Content = "Export…" };
        export.Click += async (_, _) => await Export();
        var restore = new Button { Content = "Restore Defaults" };
        restore.Click += (_, _) => Change(look => new CrtSettings { Enabled = look.Enabled, FrameRate = look.FrameRate });
        // Load and Export share the width that Restore Defaults leaves.
        var buttons = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,Auto") };
        foreach (var button in new[] { load, export, restore })
        {
            button.HorizontalAlignment = HorizontalAlignment.Stretch;
            button.HorizontalContentAlignment = HorizontalAlignment.Center;
            Grid.SetColumn(button, buttons.Children.Count);
            buttons.Children.Add(button);
        }

        load.Margin = export.Margin = new Thickness(0, 0, 8, 0);
        var note = AddRow("Preset", "", new StackPanel { Spacing = 8, Children = { presets, buttons } }, filling: true);
        _show.Add(look =>
        {
            var same = look with { Enabled = true };
            var preset = CrtPresets.All.FirstOrDefault(preset => preset.Settings with { FrameRate = look.FrameRate } == same);
            presets.SelectedItem = preset;
            note.Text = preset?.Description ?? "Custom settings.";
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
        AddRow("Mask", "Phosphor mask type: continuous stripes, stripes broken into staggered slots, or dot triads.", mask);
    }

    // The colour as #RRGGBB, with buttons for the three standard phosphor colours.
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
            // Not updated while the text already matches, so typing is not interrupted.
            if (!string.Equals(hex.Text, look.Phosphor, StringComparison.OrdinalIgnoreCase))
            {
                hex.Text = look.Phosphor;
            }

            swatch.Background = Color.TryParse(look.Phosphor, out var colour) ? new SolidColorBrush(colour) : null;
            row.IsEnabled = look.Monochrome;
        });
        AddRow("Phosphor", "Phosphor colour of a monochrome tube, as #RRGGBB.", row);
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

    // A ComboBox that ignores the mouse wheel while closed, so scrolling a page of settings past it
    // cannot change its value. The wheel event is left for the page's scroll viewer.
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

    // Reports the result of the last save or load.
    private void Note(string text)
    {
        _fileNote.Text = text;
        _fileNote.IsVisible = true;
    }
}
