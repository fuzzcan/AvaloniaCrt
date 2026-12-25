using SkiaSharp;

namespace AvaloniaCRT;

/// <summary>
/// Renders a picture as if photographed off a screen showing it: an LCD's pixel grid or a CRT's
/// scan lines, chromatic aberration from the lens, and glow around bright areas. It needs only
/// SkiaSharp, so anything that draws with Skia can use it, not just an Avalonia window.
/// </summary>
public static class ScreenEffectPainter
{
    private static readonly SKRuntimeEffect? ScreenShaderEffect = TryCreateScreenShaderEffect();
    private static readonly SKRuntimeEffect? BrightShaderEffect = TryCreateBrightShaderEffect();

    /// <summary>False if the shaders failed to compile.</summary>
    public static bool IsAvailable => ScreenShaderEffect is not null && BrightShaderEffect is not null;

    /// <summary>How far the effect spreads a picture past its own edges, in screen pixels.</summary>
    public static int Reach(ScreenEffectSettings look) =>
        (int)Math.Ceiling(Math.Max(1, look.PixelSize) + Math.Max(look.Fringe, 0) + Math.Max(look.EdgeFringe, 0)) + 1;

    /// <summary>The glow's blur radius, in screen pixels.</summary>
    public static float GlowSpread(ScreenEffectSettings look) => (float)(look.GlowSpread * Math.Max(1, look.PixelSize));

    /// <summary>
    /// Paints <paramref name="picture"/> with the effect over the canvas's existing content. All
    /// coordinates are in the canvas's device pixels, so its matrix must be the identity.
    /// </summary>
    /// <param name="graphics">The canvas's GPU context, if it has one, for the glow's own drawing.</param>
    /// <param name="at">The picture's top-left corner.</param>
    /// <param name="area">The area to paint; may extend past the picture to include what the effect spreads beyond its edges.</param>
    /// <param name="screen">The whole screen the picture is part of; the grid, the aberration and a CRT's dark corners are laid out relative to it.</param>
    /// <param name="beyond">How the picture is sampled past its edges.</param>
    /// <param name="time">In seconds, for a CRT's animated effects.</param>
    /// <param name="onLight">
    /// Whether the picture is dark on a light background. The dark areas then spread instead, like
    /// ink in paper, since a glow off the white would thin them; and the grid fades as a colour nears
    /// white, where the subpixels can't get brighter to make up for the dark gaps between them.
    /// </param>
    /// <param name="scratch">Surfaces to draw on that are kept from one painting to the next, for a caller painting often.</param>
    public static void Paint(SKCanvas canvas, GRContext? graphics, SKImage picture, SKPointI at, SKRect area, SKRect screen, SKShaderTileMode beyond, ScreenEffectSettings look, float time, bool onLight = false, ScreenEffectScratch? scratch = null)
    {
        if (!IsAvailable)
        {
            return;
        }

        var cell = (float)Math.Max(1, look.PixelSize);
        using var imageShader = picture.ToShader(beyond, beyond, new SKSamplingOptions(SKFilterMode.Linear), SKMatrix.CreateTranslation(at.X, at.Y));
        using var glow = look.GlowStrength > 0 ? Glow(graphics, imageShader, area, look, onLight, scratch) : null;
        using var glowShader = glow?.Shader ?? SKShader.CreateColor(SKColors.Transparent);
        using var uniforms = new SKRuntimeEffectUniforms(ScreenShaderEffect!);
        uniforms["u_origin"] = new[] { screen.Left, screen.Top };
        uniforms["u_size"] = new[] { Math.Max(1f, screen.Width), Math.Max(1f, screen.Height) };
        uniforms["u_cell"] = cell;
        uniforms["u_fringeBase"] = (float)look.Fringe;
        uniforms["u_fringeAtEdge"] = (float)look.EdgeFringe;
        uniforms["u_gridStrength"] = (float)look.GridStrength;
        uniforms["u_blockiness"] = (float)look.Blockiness;
        var lightCell = Math.Max(3, cell);
        var layout = LightLayout(lightCell);
        uniforms["u_lightCell"] = lightCell;
        uniforms["u_lights"] = layout.Middles;
        uniforms["u_lightEdges"] = new[] { layout.Lit, layout.Dark };
        uniforms["u_unevenness"] = (float)look.Unevenness;
        uniforms["u_grain"] = (float)look.Grain;
        var soft = 0.5f / lightCell;
        uniforms["u_soft"] = soft;
        uniforms["u_gain"] = LightGain(layout, soft, hasRows: true);
        uniforms["u_gainAcross"] = LightGain(layout, soft, hasRows: false);
        uniforms["u_crt"] = look.Kind == ScreenEffectKind.Crt ? 1f : 0f;
        uniforms["u_time"] = time;
        uniforms["u_sway"] = (float)look.Sway;
        uniforms["u_swayHeight"] = (float)Math.Max(1, look.SwayHeight);
        uniforms["u_swayCoverage"] = (float)look.SwayCoverage;
        uniforms["u_flicker"] = (float)look.Flicker;
        uniforms["u_roll"] = (float)look.Roll;
        uniforms["u_onLight"] = onLight ? 1f : 0f;
        uniforms["u_glowStrength"] = glow is null ? 0f : (float)look.GlowStrength;
        using var children = new SKRuntimeEffectChildren(ScreenShaderEffect!);
        children["u_image"] = imageShader;
        children["u_glow"] = glowShader;
        using var shader = ScreenShaderEffect!.ToShader(uniforms, children);
        using var screenPaint = new SKPaint { Shader = shader, BlendMode = SKBlendMode.Src, IsAntialias = false };
        canvas.DrawRect(area, screenPaint);
    }

    /// <summary>The glow over an area, drawn on its own and kept until the screen is drawn with it.</summary>
    private sealed class GlowImage(SKSurface? ownSurface, SKImage image, SKShader shader) : IDisposable
    {
        public SKShader Shader => shader;

        public void Dispose()
        {
            shader.Dispose();
            image.Dispose();
            ownSurface?.Dispose();
        }
    }

    // The bright areas only, blurred, as lens bloom. On light it's the dark areas instead, as the same
    // glow of the picture's negative. Blurred across a pixel and a half or more of it, it loses
    // nothing drawn at a half or a quarter of the screen's resolution, which spares most of the work
    // on a large window.
    private static GlowImage? Glow(GRContext? graphics, SKShader picture, SKRect area, ScreenEffectSettings look, bool onLight, ScreenEffectScratch? scratch)
    {
        var spread = GlowSpread(look);
        var step = spread >= 6 ? 4 : spread >= 3 ? 2 : 1;
        var origin = new SKPoint(MathF.Floor(area.Left), MathF.Floor(area.Top));
        var width = (int)Math.Ceiling((area.Right - origin.X) / step);
        var height = (int)Math.Ceiling((area.Bottom - origin.Y) / step);
        if (width <= 0 || height <= 0)
        {
            return null;
        }

        var ownSurface = scratch is null ? NewSurface(graphics, width, height) : null;
        var surface = ownSurface ?? scratch?.GlowSurface(graphics, width, height);
        if (surface is null)
        {
            return null;
        }

        var (scale, shift) = onLight ? (-1.5f, 1.08f) : (1.5f, -0.42f);
        using (var uniforms = new SKRuntimeEffectUniforms(BrightShaderEffect!))
        using (var children = new SKRuntimeEffectChildren(BrightShaderEffect!))
        {
            uniforms["u_origin"] = new[] { origin.X, origin.Y };
            uniforms["u_step"] = (float)step;
            uniforms["u_scale"] = scale;
            uniforms["u_shift"] = shift;
            children["u_image"] = picture;
            using var bright = BrightShaderEffect!.ToShader(uniforms, children);
            using var blur = spread > 0 ? SKImageFilter.CreateBlur(spread / step, spread / step) : null;
            using var paint = new SKPaint { Shader = bright, ImageFilter = blur };
            // A kept surface can be larger than this glow, and still hold the last one. Its first
            // pixel past the glow is cleared too, as filtering reads that far.
            var canvas = surface.Canvas;
            canvas.Save();
            canvas.ClipRect(SKRect.Create(width + 1, height + 1));
            canvas.Clear(SKColors.Transparent);
            canvas.ClipRect(SKRect.Create(width, height));
            canvas.DrawRect(SKRect.Create(width, height), paint);
            canvas.Restore();
        }

        // All of it: a part would be copied out, where the whole shares the surface's pixels.
        var image = surface.Snapshot();
        var toScreen = SKMatrix.CreateScale(step, step).PostConcat(SKMatrix.CreateTranslation(origin.X, origin.Y));
        var shader = image.ToShader(SKShaderTileMode.Clamp, SKShaderTileMode.Clamp, new SKSamplingOptions(SKFilterMode.Linear), toScreen);
        return new GlowImage(ownSurface, image, shader);
    }

    internal static SKSurface? NewSurface(GRContext? graphics, int width, int height)
    {
        var info = new SKImageInfo(width, height, SKImageInfo.PlatformColorType, SKAlphaType.Premul);
        return (graphics is null ? null : SKSurface.Create(graphics, true, info)) ?? SKSurface.Create(info);
    }

    private static SKRuntimeEffect? TryCreateScreenShaderEffect()
    {
        const string sksl = """
            // The picture, one unit per screen pixel.
            uniform shader u_image;
            uniform float2 u_origin;
            uniform float2 u_size;
            uniform float u_cell;
            uniform float u_fringeBase;
            uniform float u_fringeAtEdge;
            uniform float u_gridStrength;
            uniform float u_blockiness;
            // Screen pixels per RGB subpixel triplet. Like u_cell but at least 3, as each subpixel
            // needs a screen pixel of its own; finer panels share a triplet across panel pixels.
            uniform float u_lightCell;
            // Each subpixel's centre across a panel pixel, and the distances from it at which it's
            // fully lit and then dark, all in panel pixels.
            uniform float3 u_lights;
            uniform float2 u_lightEdges;
            // Half a screen pixel, in panel pixels. Every edge is softened by this much so a panel
            // pixel that isn't a whole number of screen pixels wide doesn't shimmer along its rows.
            uniform float u_soft;
            // Compensates for the dark area around each subpixel so average brightness is kept:
            // u_gain includes the gaps between LCD rows, u_gainAcross omits them for a CRT.
            uniform float3 u_gain;
            uniform float3 u_gainAcross;
            uniform float u_unevenness;
            uniform float u_grain;
            // 1 for CRT, 0 for LCD.
            uniform float u_crt;
            // In seconds, for the CRT's animated effects.
            uniform float u_time;
            // Strength of the CRT's line sway, flicker and rolling dark band; 1 is a CRT in good order.
            uniform float u_sway;
            // Lines per swaying band, and the fraction of bands swaying at any moment.
            uniform float u_swayHeight;
            uniform float u_swayCoverage;
            uniform float u_flicker;
            uniform float u_roll;
            // 1 for a picture that's dark on light.
            uniform float u_onLight;
            // The picture's bright areas, blurred (see Glow), and how much light they add.
            uniform shader u_glow;
            uniform float u_glowStrength;

            // Dave Hoskins' sine-free hash: fract(sin(x)) loses precision on GPUs and shows up as stripes.
            float3 hash3(float2 p) {
                float3 p3 = fract(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
                p3 += dot(p3, p3.yxz + 33.33);
                return fract((p3.xxy + p3.yzz) * p3.zyx);
            }

            // The same hash over position and time together, so each frame's values are
            // uncorrelated with the last's.
            float3 hash3At(float3 p) {
                float3 p3 = fract(p * float3(0.1031, 0.1030, 0.0973));
                p3 += dot(p3, p3.yxz + 33.33);
                return fract((p3.xxy + p3.yxx) * p3.zyx);
            }

            // A panel pixel's single colour: the picture averaged over it (four samples).
            half4 cellColour(float2 id) {
                float2 c = ((id + 0.5) * u_cell) + u_origin;
                float o = u_cell * 0.25;
                return (u_image.eval(c + float2(-o, -o)) + u_image.eval(c + float2(o, -o)) +
                        u_image.eval(c + float2(-o, o)) + u_image.eval(c + float2(o, o))) * 0.25;
            }

            // A band of lines' horizontal offset this frame, from -0.5 to 0.5; zero for bands not
            // currently swaying.
            float bandSway(float band, float coverage) {
                float3 chance = hash3(float2(band, floor(u_time * 30.0)));
                return (chance.x - 0.5) * step(chance.y, coverage);
            }

            // How far a line is offset sideways this frame, in screen pixels. Each band's sway blends
            // into the next so the picture bends between bands rather than tearing.
            float swayOf(float line, float strength, float height, float coverage) {
                float acrossBands = line / height;
                float band = floor(acrossBands);
                float lean = smoothstep(0.0, 1.0, fract(acrossBands));
                return mix(bandSway(band, coverage), bandSway(band + 1.0, coverage), lean) * 0.25 * u_cell * strength;
            }

            // What a CRT beam draws at a point: the picture averaged vertically over each scan line
            // and smeared horizontally, as nothing separates points along a line. Each line is
            // offset slightly sideways, differently every frame.
            half4 beamColour(float2 p, float line) {
                float sway = swayOf(line, u_sway, u_swayHeight, u_swayCoverage);
                float2 c = float2(p.x + sway, ((line + 0.5) * u_cell) + u_origin.y);
                float2 along = float2(u_cell * 0.5, 0.0);
                float2 down = float2(0.0, u_cell * 0.25);
                return ((u_image.eval(c - along - down) + u_image.eval(c - along + down)) * 0.125) +
                       ((u_image.eval(c - down) + u_image.eval(c + down)) * 0.25) +
                       ((u_image.eval(c + along - down) + u_image.eval(c + along + down)) * 0.125);
            }

            // How lit each of a panel pixel's three subpixels (or a CRT's three phosphor stripes) is
            // at a point.
            float3 lightsAt(float2 p) {
                float x = fract((p.x - u_origin.x) / u_lightCell);
                float3 across = abs(fract((float3(x) - u_lights) + 0.5) - 0.5);
                return 1.0 - smoothstep(u_lightEdges.x - u_soft, u_lightEdges.y + u_soft, across);
            }

            // How much of the grid a colour shows on a light picture: all of it while its subpixels
            // can be brightened as much as the gain asks, falling to a quarter as they saturate.
            // Otherwise white would only be darkened by its grid, and striped all over.
            float gridRoom(half4 colour, float3 gain) {
                float brightest = pow(max(max(colour.r, max(colour.g, colour.b)), 0.001), 2.2);
                float most = max(gain.r, max(gain.g, gain.b));
                float room = clamp(((1.0 / brightest) - 1.0) / max(most - 1.0, 0.001), 0.25, 1.0);
                return mix(1.0, room, u_onLight);
            }

            // The light the screen emits at a point. Computed in linear light, not gamma-encoded
            // values, or the dark gaps would remove more brightness than the gain restores.
            half4 screen(float2 p) {
                float2 g = (p - u_origin) / u_cell;
                float2 id = floor(g);
                float2 f = g - id;
                half4 colour;
                float3 lit;

                if (u_crt > 0.5) {
                    // CRT: vertical phosphor stripes with no gaps between rows, crossed by scan
                    // lines that are brightest along their centre and wider when brighter. Lines
                    // too fine to resolve are faded out.
                    colour = mix(u_image.eval(p), beamColour(p, id.y), half(u_blockiness));
                    float bright = max(colour.r, max(colour.g, colour.b));
                    float width = mix(0.45, 0.95, bright) + u_soft;
                    float off = (f.y - 0.5) * 2.0;
                    float line = exp(-(off * off) / (width * width)) / min(1.0, 0.886 * width);
                    // Scan lines are most of what makes a CRT look like one, so they reach full strength before the stripes.
                    float room = gridRoom(colour, u_gainAcross);
                    float lines = clamp(u_gridStrength * 2.5, 0.0, 1.0) * smoothstep(1.0, 3.0, u_cell) * room;
                    lit = mix(float3(1.0), lightsAt(p) * u_gainAcross, u_gridStrength * room) * mix(1.0, line, lines);
                } else {
                    // LCD: each pixel is red, green and blue subpixels side by side, each lit by
                    // its channel of the pixel's colour, with dark gaps between them and between
                    // rows. The subpixels can be coarser than the colour cells: see u_lightCell.
                    colour = mix(u_image.eval(p), cellColour(id), half(u_blockiness));
                    float y = fract((p.y - u_origin.y) / u_lightCell);
                    float rows = smoothstep(-u_soft, 0.3 + u_soft, y) * (1.0 - smoothstep(0.7 - u_soft, 1.0 + u_soft, y));
                    lit = mix(float3(1.0), lightsAt(p) * rows * u_gain, u_gridStrength * gridRoom(colour, u_gain));
                }

                // Each subpixel's brightness is off by a small fixed random amount.
                float3 own = hash3(floor((p - u_origin) / u_lightCell) + float2(17.0, 59.0));
                lit *= 1.0 + ((own - 0.5) * 2.0 * u_unevenness);

                half3 light = pow(max(colour.rgb, half3(0.0)), half3(2.2)) * half3(lit);
                return half4(pow(min(light, half3(1.0)), half3(1.0 / 2.2)), colour.a);
            }

            half4 main(float2 p) {
                // Chromatic aberration over the whole screen as the lens sees it, so the grid
                // fringes too: red shifted outwards from the centre and blue inwards, plus a small
                // horizontal offset everywhere so the centre isn't left clean. On a CRT it stands
                // for the three beams' misconvergence.
                float2 fromMiddle = ((p - u_origin) / u_size) - 0.5;
                float2 shift = (fromMiddle * 2.0 * u_fringeAtEdge) + float2(u_fringeBase, 0.0);

                half4 centre = screen(p);
                half3 colour = half3(screen(p + shift).r, centre.g, screen(p - shift).b);

                // Grain per screen pixel: mostly the same across channels, and weaker on bright
                // areas. On an LCD it's static camera noise; on a CRT it's signal noise that changes
                // every frame. Time goes into the hash as a separate coordinate: added to the
                // position, it would only slide one pattern across the screen.
                float frame = mod(floor(u_time * 24.0), 1024.0) * u_crt;
                float3 speck = hash3At(float3(floor(p) + float2(3.0, 71.0), frame));
                float3 grain = mix(float3(speck.x), speck, 0.35) - 0.5;
                float noisy = u_grain * mix(1.0, 3.0, u_crt);
                colour += half3(grain * noisy * 2.0) * (1.0 - (0.6 * colour)) * centre.a;

                if (u_crt > 0.5) {
                    // A CRT darkens towards its corners, flickers slightly, and has a faint band
                    // rolling down where the beam's last pass is fading. The corner darkening is
                    // much weaker on light pictures: unnoticed on a dark one, it would turn a white
                    // one grey from the edges in.
                    float corners = 1.0 - (mix(0.9, 0.2, u_onLight) * dot(fromMiddle, fromMiddle));
                    float flicker = 1.0 + ((hash3(float2(floor(u_time * 30.0), 5.0)).x - 0.5) * 0.05 * u_flicker);
                    float roll = fract((fromMiddle.y + 0.5) - (u_time * 0.12));
                    float band = 1.0 - (min(0.6, 0.1 * u_roll) * smoothstep(0.0, 0.08, roll) * (1.0 - smoothstep(0.08, 0.3, roll)));
                    colour *= half(corners * flicker * band);
                }

                colour = clamp(colour, half3(0.0), centre.aaa);

                // The glow adds light, and none where the picture is transparent (outside a
                // window's rounded corners). On light it darkens instead.
                half3 glow = u_glow.eval(p).rgb * half(u_glowStrength);
                half3 lit = colour + (glow * (centre.aaa - colour));
                half3 inked = colour * (1.0 - glow);
                return half4(mix(lit, inked, half(u_onLight)), centre.a);
            }
            """;

        var effect = SKRuntimeEffect.CreateShader(sksl, out var errors);
        return string.IsNullOrWhiteSpace(errors) ? effect : null;
    }

    // The glow's source: each of its pixels is the picture's bright areas averaged over the screen
    // pixels it covers. Each is picked out before averaging, or a thin bright line would average
    // away to nothing among the dark around it.
    private static SKRuntimeEffect? TryCreateBrightShaderEffect()
    {
        const string sksl = """
            uniform shader u_image;
            // Where the glow's first pixel is on the screen, and how many screen pixels each one is across.
            uniform float2 u_origin;
            uniform float u_step;
            // Picks out the bright areas (or, on light, the dark ones) from a colour.
            uniform float u_scale;
            uniform float u_shift;

            half4 main(float2 q) {
                float2 first = u_origin + (floor(q) * u_step);
                half4 sum = half4(0.0);
                for (int y = 0; y < 4; y++) {
                    if (float(y) >= u_step) {
                        break;
                    }
                    for (int x = 0; x < 4; x++) {
                        if (float(x) >= u_step) {
                            break;
                        }
                        half4 c = u_image.eval(first + float2(float(x), float(y)) + 0.5);
                        half3 straight = c.a > 0.0 ? c.rgb / c.a : half3(0.0);
                        sum += half4(clamp((straight * half(u_scale)) + half(u_shift), 0.0, 1.0) * c.a, c.a);
                    }
                }
                return sum / half(u_step * u_step);
            }
            """;

        var effect = SKRuntimeEffect.CreateShader(sksl, out var errors);
        return string.IsNullOrWhiteSpace(errors) ? effect : null;
    }

    // The subpixel centres across a panel pixel, and the distances from a centre at which a subpixel
    // is fully lit and then dark, all in panel pixels. At three screen pixels per panel pixel each
    // subpixel gets one; wider cells leave room for the dark gap a real panel has between pixels.
    private static (float[] Middles, float Lit, float Dark) LightLayout(float cell) => cell switch
    {
        < 4 => ([1f / 6, 3f / 6, 5f / 6], 0.1f, 0.55f / 3),
        _ => ([1f / 8, 3f / 8, 5f / 8], 0.075f, 0.1375f),
    };

    // For each subpixel, the reciprocal of the share of a panel pixel it lights, found by
    // integrating the shader's own falloff across one.
    private static float[] LightGain((float[] Middles, float Lit, float Dark) layout, float soft, bool hasRows)
    {
        const int Steps = 64;
        double rows = 0;
        for (var y = 0; y < Steps; y++)
        {
            var fy = (y + 0.5) / Steps;
            rows += Smoothstep(-soft, 0.3 + soft, fy) * (1 - Smoothstep(0.7 - soft, 1 + soft, fy));
        }

        var gain = new float[3];
        for (var light = 0; light < 3; light++)
        {
            double lit = 0;
            for (var x = 0; x < Steps; x++)
            {
                var across = ((x + 0.5) / Steps) - layout.Middles[light] + 0.5;
                across = Math.Abs(across - Math.Floor(across) - 0.5);
                lit += 1 - Smoothstep(layout.Lit - soft, layout.Dark + soft, across);
            }

            var share = (lit / Steps) * (hasRows ? rows / Steps : 1);
            gain[light] = share > 0.01 ? (float)(1 / share) : 1;
        }

        return gain;
    }

    private static double Smoothstep(double from, double to, double x)
    {
        var t = Math.Clamp((x - from) / (to - from), 0, 1);
        return t * t * (3 - (2 * t));
    }
}
