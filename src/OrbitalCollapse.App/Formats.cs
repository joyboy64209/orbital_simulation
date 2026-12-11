using System;
using System.Globalization;

namespace OrbitalCollapse.App;

/// <summary>Consistent SI value formatting for labels and the results panel.</summary>
internal static class Formats
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static string Sci(double value, string unit = "", int decimals = 5)
    {
        if (!double.IsFinite(value))
        {
            return "—";
        }

        string text = value.ToString("0." + new string('0', decimals) + "E+0", Inv);
        return unit.Length == 0 ? text : text + " " + unit;
    }

    public static string Number(double value, int decimals = 2)
    {
        if (!double.IsFinite(value))
        {
            return "—";
        }

        return value.ToString("#,0." + new string('0', decimals), Inv);
    }

    public static string Integer(double value)
    {
        if (!double.IsFinite(value))
        {
            return "—";
        }

        return value.ToString("#,0", Inv);
    }

    /// <summary>Readable length: fixed metres near 1 m, thousands separators up to 10 Mm.</summary>
    public static string Length(double metres, string unit = "m")
    {
        if (!double.IsFinite(metres))
        {
            return "—";
        }

        double abs = Math.Abs(metres);
        if (abs >= 1e7)
        {
            return Sci(metres, unit);
        }

        if (abs >= 1000.0)
        {
            return Number(metres, 2) + " " + unit;
        }

        if (abs >= 1.0)
        {
            return Number(metres, 4) + " " + unit;
        }

        if (abs >= 0.001)
        {
            return Number(metres, 6) + " " + unit;
        }

        if (abs == 0.0)
        {
            return "0 " + unit;
        }

        return Sci(metres, unit);
    }

    public static string Speed(double metresPerSecond)
    {
        if (!double.IsFinite(metresPerSecond))
        {
            return "—";
        }

        double abs = Math.Abs(metresPerSecond);
        if (abs >= 1e5)
        {
            return Sci(metresPerSecond, "m/s");
        }

        return Number(metresPerSecond, 4) + " m/s";
    }

    public static string Duration(double seconds)
    {
        if (!double.IsFinite(seconds))
        {
            return "—";
        }

        if (Math.Abs(seconds) >= 120.0)
        {
            return Number(seconds, 3) + " s (" + Number(seconds / 60.0, 3) + " min)";
        }

        return Number(seconds, 3) + " s";
    }

    public static string Angle(double degrees)
    {
        if (!double.IsFinite(degrees))
        {
            return "—";
        }

        return Number(degrees, 4) + "°";
    }

    public static string MicroMetres(double metres)
    {
        if (!double.IsFinite(metres))
        {
            return "—";
        }

        return Number(metres * 1e6, 1) + " µm";
    }

    public static string SignedLength(double metres)
    {
        if (!double.IsFinite(metres))
        {
            return "—";
        }

        string prefix = metres >= 0.0 ? "+" : "−";
        return prefix + Length(Math.Abs(metres));
    }

    public static string Percent(double fraction, int decimals = 3)
    {
        if (!double.IsFinite(fraction))
        {
            return "—";
        }

        return Number(fraction * 100.0, decimals) + " %";
    }
}
