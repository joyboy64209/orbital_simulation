using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace OrbitalCollapse.App.Controls;

internal enum TextAlign
{
    Left,
    Center,
    Right
}

/// <summary>Small drawing helpers shared by the custom plot controls.</summary>
internal static class PlotDraw
{
    public static readonly FontFamily UiFont = new("Segoe UI");
    public static readonly FontFamily MonoFont = new("Consolas");

    public static SolidColorBrush Brush(byte r, byte g, byte b, byte a = 255)
    {
        var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
        brush.Freeze();
        return brush;
    }

    public static SolidColorBrush BrushFromHex(string hex)
    {
        var converted = (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
        converted.Freeze();
        return converted;
    }

    public static Pen Pen(SolidColorBrush brush, double thickness, double[]? dash = null)
    {
        var pen = new Pen(brush, thickness)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round
        };

        if (dash is not null)
        {
            pen.DashStyle = new DashStyle(dash, 0);
            pen.DashCap = PenLineCap.Round;
        }

        pen.Freeze();
        return pen;
    }

    public static FormattedText Format(string text, double size, Brush brush, bool bold, double pixelsPerDip,
                                      bool mono = false)
    {
        var typeface = new Typeface(mono ? MonoFont : UiFont, FontStyles.Normal,
                                    bold ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal);
        return new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, typeface,
                                 size, brush, pixelsPerDip);
    }

    public static void Text(DrawingContext dc, string text, Point anchor, double size, Brush brush,
                            bool bold, double pixelsPerDip, TextAlign align = TextAlign.Left,
                            bool mono = false)
    {
        FormattedText formatted = Format(text, size, brush, bold, pixelsPerDip, mono);
        double x = anchor.X;
        if (align == TextAlign.Center)
        {
            x -= formatted.Width / 2.0;
        }
        else if (align == TextAlign.Right)
        {
            x -= formatted.Width;
        }

        dc.DrawText(formatted, new Point(x, anchor.Y));
    }

    public static void Chip(DrawingContext dc, Rect rect, Brush background, Brush border, string text,
                            Brush textBrush, double pixelsPerDip, double fontSize = 10.5)
    {
        var pen = new Pen(border, 1.0);
        pen.Freeze();
        dc.DrawRoundedRectangle(background, pen, rect, rect.Height / 2.0, rect.Height / 2.0);
        Text(dc, text, new Point(rect.Left + 8.0, rect.Top + rect.Height / 2.0 - fontSize * 0.62),
             fontSize, textBrush, true, pixelsPerDip);
    }

    public static void DashedLine(DrawingContext dc, Pen pen, Point a, Point b)
    {
        dc.DrawLine(pen, a, b);
    }

    /// <summary>Chooses a 1/2/2.5/5 x 10^n tick step.</summary>
    public static double NiceStep(double span, int targetTicks)
    {
        if (!(span > 0.0) || !double.IsFinite(span))
        {
            return 1.0;
        }

        double raw = span / Math.Max(1, targetTicks);
        double magnitude = Math.Pow(10.0, Math.Floor(Math.Log10(raw)));
        double normalized = raw / magnitude;
        double nice = normalized <= 1.0 ? 1.0
            : normalized <= 2.0 ? 2.0
            : normalized <= 2.5 ? 2.5
            : normalized <= 5.0 ? 5.0
            : 10.0;
        return nice * magnitude;
    }

    public static string TickLabel(double value, double step)
    {
        if (Math.Abs(value) < step * 1e-6)
        {
            return "0";
        }

        double abs = Math.Abs(value);
        if (abs >= 1e9)
        {
            return Number(value / 1e9, 1) + " G";
        }

        if (abs >= 1e6)
        {
            return Number(value / 1e6, 1) + " M";
        }

        if (abs >= 1e3)
        {
            return Number(value / 1e3, 1) + " k";
        }

        return Number(value, abs < 10.0 ? 1 : 0);
    }

    private static string Number(double value, int decimals)
    {
        return value.ToString("#,0." + new string('0', Math.Max(0, decimals)), CultureInfo.InvariantCulture);
    }
}
