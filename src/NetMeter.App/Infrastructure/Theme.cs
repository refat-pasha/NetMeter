using System.Drawing.Text;
using NetMeter.Core.Models;

namespace NetMeter.App.Infrastructure;

/// <summary>
/// The app's visual language: an "instrument panel" palette of deep ink surfaces, with
/// download in green and upload in violet so the two are told apart at a glance.
/// </summary>
internal static class Theme
{
    /// <summary>
    /// How many physical pixels one design pixel takes, from the actual display DPI.
    /// </summary>
    /// <remarks>
    /// 96 DPI is the design baseline; a 125%-scaled display reports 120 and a scale of 1.25.
    /// Custom-painted controls need this because WinForms' own auto-scaling does not reach
    /// hand-drawn geometry — a square dial stays 150 px wide on a 4K display and ends up a
    /// millimetre across. Setting <see cref="Scale"/> once at startup makes every fixed
    /// pixel value below scale with the display.
    /// </remarks>
    public static float Scale { get; set; } = 1f;

    /// <summary>Converts a design-space pixel value to physical pixels.</summary>
    public static int Px(int designPixels) => (int)Math.Round(designPixels * Scale);

    /// <summary>Converts a design-space pixel value to physical pixels.</summary>
    public static float Px(float designPixels) => designPixels * Scale;

    /// <summary>
    /// Builds a font at a design-space point size. Point sizes are already DPI-relative,
    /// so this keeps the design size unchanged.
    /// </summary>
    public static Font Font(float designPointSize, FontStyle style = FontStyle.Regular) =>
        new(FontFamily, designPointSize, style, GraphicsUnit.Point);

    /// <summary>Builds a font at a design-space point size in the display family.</summary>
    public static Font DisplayFont(float designPointSize, FontStyle style = FontStyle.Regular) =>
        new(DisplayFontFamily, designPointSize, style, GraphicsUnit.Point);

    // Surfaces. A touch bluer than pure grey, so a dark window reads as ink on paper
    // rather than black on white and stays comfortable to sit in front of.
    public static readonly Color Background = Color.FromArgb(16, 20, 27);
    public static readonly Color Surface = Color.FromArgb(24, 30, 40);
    public static readonly Color SurfaceRaised = Color.FromArgb(32, 40, 53);
    public static readonly Color SurfaceSunken = Color.FromArgb(13, 17, 23);
    public static readonly Color Border = Color.FromArgb(46, 56, 74);
    public static readonly Color BorderSoft = Color.FromArgb(34, 42, 56);

    // Text
    public static readonly Color TextPrimary = Color.FromArgb(232, 237, 244);
    public static readonly Color TextSecondary = Color.FromArgb(142, 155, 174);
    public static readonly Color TextDisabled = Color.FromArgb(92, 102, 117);

    // Traffic colours. The two hues sit far apart — green and violet — so download and
    // upload stay distinguishable in the graph, the dials and the tray readout without
    // relying on position. Both are lightened to sit well against the dark surfaces.
    public static readonly Color Download = Color.FromArgb(74, 222, 152);
    public static readonly Color Upload = Color.FromArgb(167, 139, 250);
    public static readonly Color Quota = Color.FromArgb(251, 146, 113);

    // Font family names, in order of preference. See ResolveFontFamily for why these are
    // not simply handed straight to Font.
    /// <summary>
    /// Download and upload colours for the compact always-on-top widget.
    /// </summary>
    /// <remarks>
    /// Deliberately red for download and green for upload, as requested — the opposite of
    /// the main window, where download is green and upload violet. The two views do not
    /// need to agree (they are never visible at the same time), and red/green is the
    /// pairing people already read as "in / out" on a two-line readout.
    /// </remarks>
    public static readonly Color CompactDownload = Color.FromArgb(248, 113, 113);

    /// <summary>Upload colour in the compact widget. See <see cref="CompactDownload"/>.</summary>
    public static readonly Color CompactUpload = Color.FromArgb(74, 222, 152);

    public const string PreferredFontFamily = "Segoe UI";
    public const string PreferredDisplayFontFamily = "Segoe UI Light";
    public const string PreferredSemiboldFontFamily = "Segoe UI Semibold";

    /// <summary>
    /// Resolves a font family name to one that is actually installed and usable.
    /// </summary>
    /// <remarks>
    /// Asking for a family by name is not safe. <see cref="Font"/> does not fail when the
    /// family is absent or damaged — GDI substitutes something, and if that substitute has
    /// no usable outlines the result is not a legible string but a run of solid
    /// rectangles the same size as the text. That failure is silent and only shows up on
    /// screen, so the family is looked up in the installed collection first, and the
    /// application font is used as the fallback before giving up on the system one.
    /// </remarks>
    private static readonly Lazy<HashSet<string>> InstalledFamilies = new(() =>
    {
        using var collection = new InstalledFontCollection();

        return collection.Families
            .Select(family => family.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    });

    private static readonly Lazy<FontFamily> ResolvedFont = new(
        () => ResolveFontFamily(PreferredFontFamily),
        isThreadSafe: true);

    private static readonly Lazy<FontFamily> ResolvedDisplayFont = new(
        () => ResolveFontFamily(PreferredDisplayFontFamily, PreferredFontFamily),
        isThreadSafe: true);

    private static readonly Lazy<FontFamily> ResolvedSemiboldFont = new(
        () => ResolveFontFamily(PreferredSemiboldFontFamily, PreferredFontFamily),
        isThreadSafe: true);

    private static FontFamily ResolveFontFamily(string preferred, string? fallback = null)
    {
        var installed = InstalledFamilies.Value;

        if (installed.Contains(preferred))
        {
            return new FontFamily(preferred);
        }

        if (fallback is not null && installed.Contains(fallback))
        {
            return new FontFamily(fallback);
        }

        // Segoe UI is present on every Windows install that has a desktop; if even that is
        // missing, the generic sans-serif family always resolves and always has glyphs.
        return installed.Contains(PreferredFontFamily)
            ? new FontFamily(PreferredFontFamily)
            : FontFamily.GenericSansSerif;
    }

    /// <summary>Body text family: Segoe UI where available.</summary>
    public static FontFamily FontFamily => ResolvedFont.Value;

    /// <summary>Large-number family for readouts.</summary>
    public static FontFamily DisplayFontFamily => ResolvedDisplayFont.Value;

    /// <summary>Emphasised family for headings and figures.</summary>
    public static FontFamily SemiboldFontFamily => ResolvedSemiboldFont.Value;

    // Fonts are cached for the app's lifetime: WinForms Font wraps a GDI handle, and
    // creating one per paint would exhaust handles within minutes.
    private static readonly Font CaptionFont = new(SemiboldFontFamily, 10f);
    private static readonly Font DialValueFont = new(DisplayFontFamily, 21f);
    private static readonly Font SettingValueFont = new(SemiboldFontFamily, 10f);
    private static readonly Font CompactValueFont = new(SemiboldFontFamily, 10.5f);
    private static readonly Font CompactValueSmallFont = new(SemiboldFontFamily, 9f);
    private static readonly Font CompactValueTinyFont = new(SemiboldFontFamily, 7.5f);
    private static readonly Font CompactArrowFont = new(SemiboldFontFamily, 10f);
    private static readonly Font CompactCaptionFont = new(FontFamily, 6f);
    private static readonly Font DialUnitFont = new(FontFamily, 8f);
    private static readonly Font DialLabelFont = new(FontFamily, 7.5f);
    private static readonly Font StatValueFont = new(SemiboldFontFamily, 14f);
    private static readonly Font StatLabelFont = new(FontFamily, 7.5f);
    private static readonly Font BodyFont = new(FontFamily, 9f);
    private static readonly Font SmallFont = new(FontFamily, 8f);
    private static readonly Font TinyFont = new(FontFamily, 7.5f);

    public static Font Caption => CaptionFont;
    public static Font DialValue => DialValueFont;

    /// <summary>Value shown in a settings number field.</summary>
    public static Font SettingValue => SettingValueFont;

    /// <summary>Rate figure in the compact widget.</summary>
    public static Font CompactValue => CompactValueFont;

    /// <summary>Fallback rate figure, used when the full one will not fit its segment.</summary>
    public static Font CompactValueSmall => CompactValueSmallFont;

    /// <summary>Last-resort rate figure, for readings in the hundreds of MB/s.</summary>
    public static Font CompactValueTiny => CompactValueTinyFont;

    /// <summary>Direction arrow in the compact widget.</summary>
    public static Font CompactArrow => CompactArrowFont;


    /// <summary>Connection name in the compact widget.</summary>
    public static Font CompactCaption => CompactCaptionFont;
    public static Font DialUnit => DialUnitFont;
    public static Font DialLabel => DialLabelFont;
    public static Font StatValue => StatValueFont;
    public static Font StatLabel => StatLabelFont;
    public static Font Body => BodyFont;
    public static Font Small => SmallFont;
    public static Font Tiny => TinyFont;

    /// <summary>
    /// Draws text with a foreground colour and nothing else.
    /// </summary>
    /// <remarks>
    /// <see cref="TextRenderer"/> also has an overload taking a background colour, and it is
    /// a trap: passing the foreground twice fills the layout rectangle with an opaque block
    /// of that colour and paints the glyphs in the same colour on top, so the result is a
    /// solid rectangle sized like the string rather than readable text. Every control paints
    /// through this helper instead, whose signature has no room for a background at all.
    /// </remarks>
    public static void DrawText(
        Graphics graphics,
        string text,
        Font font,
        Rectangle bounds,
        Color foreground,
        TextFormatFlags flags = default) =>
        TextRenderer.DrawText(graphics, text, font, bounds, foreground, flags);

    /// <summary>Measures text with the same flags used for drawing, so the two agree.</summary>
    public static Size MeasureText(string text, Font font, TextFormatFlags flags) =>
        TextRenderer.MeasureText(text, font, new Size(int.MaxValue, int.MaxValue), flags);

    /// <summary>Colour for a traffic direction.</summary>
    public static Color For(TrafficDirection direction) => direction switch
    {
        TrafficDirection.Download => Download,
        TrafficDirection.Upload => Upload,
        _ => TextSecondary,
    };

    /// <summary>
    /// Colour of the empty part of a dial's arc.
    /// </summary>
    /// <remarks>
    /// A barely-visible track makes an idle dial look like an undrawn one, so this sits a
    /// couple of steps above the background while still reading as empty.
    /// </remarks>
    public static Color GetTrackColor() => Color.FromArgb(44, 54, 71);

    /// <summary>Blends two colours; <paramref name="amount"/> of 0 keeps <paramref name="from"/>.</summary>
    public static Color Blend(Color from, Color to, double amount)
    {
        amount = Math.Clamp(amount, 0d, 1d);
        return Color.FromArgb(
            (int)Math.Round(from.R + ((to.R - from.R) * amount)),
            (int)Math.Round(from.G + ((to.G - from.G) * amount)),
            (int)Math.Round(from.B + ((to.B - from.B) * amount)));
    }

    /// <summary>Lightens a colour toward white.</summary>
    public static Color Lighten(Color color, double amount) => Blend(color, Color.White, amount);

    /// <summary>Darkens a colour toward black.</summary>
    public static Color Darken(Color color, double amount) => Blend(color, Color.Black, amount);

    /// <summary>
    /// Reads the DPI the primary display is running at and converts it to a scale factor.
    /// </summary>
    /// <remarks>
    /// 96 DPI is the design baseline, so a 125%-scaled display yields 1.25. The value is
    /// clamped because a bogus zero (no display) or an absurd reading from a virtual
    /// desktop would produce a window no larger than a postage stamp.
    /// </remarks>
    public static float ScaleForFirstWindow()
    {
        try
        {
            using var graphics = Graphics.FromHwnd(IntPtr.Zero);
            var dpi = graphics.DpiX;

            if (dpi <= 0)
            {
                return 1f;
            }

            return Math.Clamp(dpi / 96f, 0.75f, 4f);
        }
        catch (Exception)
        {
            // No display available (a service or a headless session): the design size is
            // the only sensible fallback.
            return 1f;
        }
    }

    /// <summary>
    /// Frees all app fonts' GDI handles — and the font families they were built from —
    /// called once from the entry point.
    /// </summary>
    public static void DisposeResources()
    {
        CaptionFont.Dispose();
        DialValueFont.Dispose();
        SettingValueFont.Dispose();
        CompactValueFont.Dispose();
        CompactValueSmallFont.Dispose();
        CompactValueTinyFont.Dispose();
        CompactArrowFont.Dispose();
        CompactCaptionFont.Dispose();
        DialUnitFont.Dispose();
        DialLabelFont.Dispose();
        StatValueFont.Dispose();
        StatLabelFont.Dispose();
        BodyFont.Dispose();
        SmallFont.Dispose();
        TinyFont.Dispose();

        // The families are GDI+ resources too: a FontFamily wraps a native family
        // handle just as a Font wraps a native font, so leaving them to finalizers
        // is the same leak at one remove.
        if (ResolvedFont.IsValueCreated)
        {
            ResolvedFont.Value.Dispose();
        }

        if (ResolvedDisplayFont.IsValueCreated)
        {
            ResolvedDisplayFont.Value.Dispose();
        }

        if (ResolvedSemiboldFont.IsValueCreated)
        {
            ResolvedSemiboldFont.Value.Dispose();
        }
    }
}

/// <summary>Which way the bytes are flowing.</summary>
public enum TrafficDirection
{
    Download,
    Upload,
}
