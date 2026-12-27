# AvaloniaCrt

A CRT shader effect for Avalonia applications that simulates how a tube produces its picture:
scanlines, the phosphor mask, beam convergence, bloom, halation, phosphor persistence and signal
noise.

It can be applied to a whole window (including menus and tooltips), to part of a layout, or to any
SkiaSharp canvas without Avalonia.

[Live demo in the browser](https://fuzzcan.github.io/AvaloniaCrt/)

## Packages

| Package | Contents | Depends on |
|---|---|---|
| `AvaloniaCrt.Skia` | The shaders, the painter and the settings. No Avalonia dependency. | SkiaSharp 3 |
| `AvaloniaCrt` | The `CrtBoundary` and `CrtSettingsPanel` controls | Avalonia 12, `AvaloniaCrt.Skia` |
| `AvaloniaCrt.Avalonia11` | The same controls for Avalonia 11 | Avalonia 11.3, `AvaloniaCrt.Skia` |

All types are in the `AvaloniaCrt` namespace. An app references either `AvaloniaCrt` or
`AvaloniaCrt.Avalonia11`, whichever matches its Avalonia version, not both.

## Applying the effect to a window

`CrtBoundary` applies the CRT shader to everything inside it. Wrapping a window's content in one
covers the whole window:

```xml
<Window xmlns="https://github.com/avaloniaui" ...>
  <CrtBoundary CoversPopups="True">
    <!-- the window's content -->
  </CrtBoundary>
</Window>
```

`CrtBoundary` is registered in Avalonia's default XML namespace, so it needs no `xmlns` declaration
or prefix.

### Popups

`CoversPopups="True"` also applies the effect to dropdowns, menus and tooltips that open over the
boundary. This only works for popups rendered inside the window. On desktop, Avalonia gives each
popup its own native window by default, so overlay popups have to be enabled:

```csharp
AppBuilder.Configure<App>()
    .UsePlatformDetect()
    .With(new Win32PlatformOptions { OverlayPopups = true })
    .With(new X11PlatformOptions { OverlayPopups = true })
    .With(new AvaloniaNativePlatformOptions { OverlayPopups = true });
```

### Global settings

By default, all boundaries share one set of settings, which `Crt.Use` sets:

```csharp
using AvaloniaCrt;

Crt.Use(new CrtSettings
{
    Mask = CrtMask.ApertureGrille,
    Band = 0,
});
```

Changes apply on the next frame, so `Crt.Use` can be called on every slider change.

### Light and dark themes

The effect renders differently on light content: dark areas bleed outward instead of bright areas
glowing, and the corner vignette is weaker. Each boundary follows its own theme variant
automatically. `Crt.OnLight` overrides that:

```csharp
Crt.OnLight = true;   // or false; null follows the theme again
```

## Applying the effect to part of a window

A `CrtBoundary` can wrap any part of a layout and have its own settings:

```xml
<CrtBoundary Monochrome="True" Persistence="3">
  <TextBlock Text="READY." />
</CrtBoundary>
```

- Every setting is available as a property on the boundary. Setting one overrides that setting
  only; the others still come from `Crt.Use` and update with it. `Enabled` is exposed as `IsOn`.
- `Preset` starts from a named preset instead: `<CrtBoundary Preset="IBM 5151" Persistence="3">`.
  Only the letters and digits of the name are matched.
- In code, `boundary.Settings` takes a `CrtSettings` object as the base, for example one loaded
  from JSON. Changing the settings requires assigning a new object; changes made to the existing
  object are not detected.
- `boundary.Jolt()` triggers a jolt on that boundary only. `Crt.Jolt()` triggers one on all of them.

Limitations:

- The effect is drawn immediately after the boundary's content. Later elements in the layout that
  overlap the boundary are drawn on top of the effect and are not affected by it.
- Nested boundaries are not processed twice: the outer boundary skips the area covered by an inner
  one. The exception is a boundary inside a popup, which also gets the effect of a boundary that
  has `CoversPopups` set.
- The scanlines, mask and vignette are laid out over the boundary's own rectangle, which is assumed
  to be unrotated. Rotation and opacity applied by a parent are not supported.

## Settings panel

`CrtSettingsPanel` is a ready-made control with an editor and a description for every setting, a
preset picker, and buttons to save and load the settings as JSON. It can be used to tune the effect
during development, or shipped as an app's settings page:

```xml
<ScrollViewer>
  <CrtSettingsPanel />
</ScrollViewer>
```

- By default it edits the global settings. `Target` makes it edit one named boundary's settings
  instead: `<CrtSettingsPanel Target="{Binding #Screen}" />`. Settings set as properties on that
  boundary in XAML take precedence over the panel.
- It is built from standard Avalonia controls, so it follows the app's theme. Its text is English
  only.
- Each editor sits beside its label when the panel is wide and below it when the panel is narrow.
- `Part` limits it to some of its rows: `Switch` is the on/off switch, `Presets` is the preset row
  and `Details` is the individual settings. Panels with different parts can be placed separately,
  for example `Switch` and `Presets` in a fixed header and `Details` in a scrolling area.
- It does not scroll by itself, so it belongs in a `ScrollViewer` if it can be taller than its
  container.

## Settings

`CrtSettings` is a record of plain values, so it can be serialised to JSON, compared by value and
copied with `with`. It covers the scanlines and beam spot, the mask, convergence, phosphor
persistence, halation, noise, weave and jolts.

`CrtPresets` provides settings modelled on specific CRTs, including a Sony PVM, an IBM 5151 and a
Macintosh Plus:

```csharp
Crt.Use(CrtPresets.Ibm5151.Settings);
```

- [Settings reference](https://github.com/fuzzcan/AvaloniaCrt/blob/main/docs/settings.md): every
  setting and its default, the presets, saving and loading, monochrome mode, weave and jolts.
- [How it works](https://github.com/fuzzcan/AvaloniaCrt/blob/main/docs/how-it-works.md): the stages
  of a CRT that the shader simulates.

## Using it without Avalonia

`CrtPainter.Paint` renders an `SKImage` through the effect onto any `SKCanvas`:

```csharp
using AvaloniaCrt;
using SkiaSharp;

if (CrtPainter.IsAvailable)
{
    var whole = SKRect.Create(picture.Width, picture.Height);
    CrtPainter.Paint(
        canvas,
        graphics: null,              // the canvas's GRContext, if it has one
        picture,                     // the SKImage to render
        at: new SKPointI(0, 0),
        area: whole,                 // the region to paint
        screen: whole,               // the full screen the picture belongs to
        beyond: SKShaderTileMode.Clamp,
        look: new CrtSettings(),
        time: seconds);              // drives the animated parts of the effect
}
```

- The canvas matrix must be the identity. All coordinates are in device pixels.
- `IsAvailable` is false if the shaders failed to compile. `Paint` then does nothing.
- `CrtPainter.Reach(look)` returns how far the effect extends past the picture's edges, for sizing
  a surface around content smaller than the screen.
- Phosphor trails need state from previous frames. `CrtBoundary` manages this itself. With
  `CrtPainter`, the caller creates one `CrtScratch` per screen and passes it to every `Paint` call
  as `scratch`; without one, trails are not rendered. It also caches the halation surface between frames. A
  `CrtScratch` belongs to one GPU context and must be used from one thread.

## Building

```
dotnet build AvaloniaCrt.sln
dotnet run --project samples/AvaloniaCrt.Demo
```

The repository includes a demo app where every setting can be adjusted live and exported as JSON.
The same demo runs in the browser as a WebAssembly app, which needs the .NET 11 SDK and its
`wasm-tools` workload:

```
dotnet workload install wasm-tools
dotnet run --project samples/AvaloniaCrt.Demo.Browser
```

## Licence

MIT. See [LICENSE](https://github.com/fuzzcan/AvaloniaCrt/blob/main/LICENSE).

The product names used for the presets are trademarks of their respective owners. AvaloniaCrt is
not affiliated with or endorsed by them. The presets are approximations modelled on those devices.
