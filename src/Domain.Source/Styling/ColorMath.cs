using System.Globalization;

namespace Domain.Source.Styling;

/// <summary>
/// A light color's dark counterpart, and back: lightness turned over with the hue kept, by what the
/// color does (a surface goes to a warm near-black, text goes light, lines sit between). The
/// editor's dark window, the palette's suggest buttons and moving colors into the palette all use
/// this one rule.
/// </summary>
public static class ColorMath
{
    /// <summary>surface, line or text: the lightness range each lands in once dark.</summary>
    static (double From, double Span) Range(string use) => use switch
    {
        "surface" => (0.075, 0.34),
        "line" => (0.2, 0.4),
        _ => (0.42, 0.48),
    };

    public static string ToDark(string hex, string use)
    {
        var (h, s, l) = Hsl(hex);
        var (from, span) = Range(use);
        // Very pale tints (paper, rules) lose most of their saturation in the dark; strong colors keep it.
        return Hex(h, l > 0.85 ? s * 0.45 : s, from + span * (1 - l));
    }

    public static string ToLight(string hex, string use)
    {
        var (h, s, dl) = Hsl(hex);
        var (from, span) = Range(use);
        var l = Math.Clamp(1 - (dl - from) / span, 0, 1);
        return Hex(h, l > 0.85 ? Math.Min(1, s / 0.45) : s, l);
    }

    public static (double R, double G, double B) Rgb(string hex)
    {
        var h = hex.Trim().TrimStart('#');
        if (h.Length == 3) h = string.Concat(h.Select(c => $"{c}{c}"));
        return (int.Parse(h[..2], NumberStyles.HexNumber) / 255.0, int.Parse(h[2..4], NumberStyles.HexNumber) / 255.0,
                int.Parse(h[4..6], NumberStyles.HexNumber) / 255.0);
    }

    public static (double H, double S, double L) Hsl(string hex)
    {
        var (r, g, b) = Rgb(hex);
        double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b));
        double l = (max + min) / 2, s = 0, h = 0;
        if (max > min)
        {
            var d = max - min;
            s = l > 0.5 ? d / (2 - max - min) : d / (max + min);
            h = max == r ? (g - b) / d + (g < b ? 6 : 0) : max == g ? (b - r) / d + 2 : (r - g) / d + 4;
            h /= 6;
        }
        return (h, s, l);
    }

    public static string Hex(double h, double s, double l)
    {
        double Hue(double p, double q, double t)
        {
            if (t < 0) t += 1;
            if (t > 1) t -= 1;
            if (t < 1 / 6.0) return p + (q - p) * 6 * t;
            if (t < 1 / 2.0) return q;
            if (t < 2 / 3.0) return p + (q - p) * (2 / 3.0 - t) * 6;
            return p;
        }
        double r, g, b;
        if (s == 0) r = g = b = l;
        else
        {
            var q = l < 0.5 ? l * (1 + s) : l + s - l * s;
            var p = 2 * l - q;
            r = Hue(p, q, h + 1 / 3.0);
            g = Hue(p, q, h);
            b = Hue(p, q, h - 1 / 3.0);
        }
        int C(double v) => (int)Math.Round(Math.Clamp(v, 0, 1) * 255);
        return $"#{C(r):x2}{C(g):x2}{C(b):x2}";
    }
}
