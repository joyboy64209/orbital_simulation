using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using OrbitalCollapse.Core;

namespace OrbitalCollapse.App.Controls;

/// <summary>
/// The global exact inverse-square orbit. For a very thin ellipse the minor
/// (tangential) axis is stretched and the stretch factor is shown on the plot,
/// so the figure can never be mistaken for a to-scale drawing.
/// </summary>
public sealed class GlobalOrbitView : FrameworkElement
{
    private static readonly SolidColorBrush PanelBrush = PlotDraw.Brush(0x0B, 0x15, 0x1D);
    private static readonly SolidColorBrush GridBrush = PlotDraw.Brush(0x16, 0x26, 0x32);
    private static readonly SolidColorBrush AxisBrush = PlotDraw.Brush(0x2A, 0x3F, 0x50);
    private static readonly SolidColorBrush TextBrush = PlotDraw.Brush(0xE8, 0xF1, 0xF8);
    private static readonly SolidColorBrush MutedBrush = PlotDraw.Brush(0x84, 0x9B, 0xAE);
    private static readonly SolidColorBrush FaintBrush = PlotDraw.Brush(0x4E, 0x64, 0x76);
    private static readonly SolidColorBrush OrbitBrush = PlotDraw.Brush(0x38, 0xBD, 0xF8);
    private static readonly SolidColorBrush PeriapsisBrush = PlotDraw.Brush(0xF4, 0x72, 0xB6);
    private static readonly SolidColorBrush ApoapsisBrush = PlotDraw.Brush(0xA7, 0x8B, 0xFA);
    private static readonly SolidColorBrush LaunchBrush = PlotDraw.Brush(0x4A, 0xDE, 0x80);
    private static readonly SolidColorBrush WarnBrush = PlotDraw.Brush(0xFB, 0xBF, 0x24);
    private static readonly SolidColorBrush MassBrush = PlotDraw.Brush(0xF8, 0x71, 0x71);
    private static readonly SolidColorBrush ProjectileBrush = PlotDraw.Brush(0xFA, 0xFC, 0xFF);
    private static readonly SolidColorBrush TagBackdrop = PlotDraw.Brush(0x0B, 0x15, 0x1D, 0xD8);

    private static readonly Pen OrbitPen = PlotDraw.Pen(OrbitBrush, 1.9);
    private static readonly Pen OrbitGlowPen = PlotDraw.Pen(PlotDraw.Brush(0x38, 0xBD, 0xF8, 0x30), 7.0);
    private static readonly Pen GridPen = PlotDraw.Pen(GridBrush, 1.0);
    private static readonly Pen AxisPen = PlotDraw.Pen(AxisBrush, 1.0);
    private static readonly Pen LeaderPen = PlotDraw.Pen(PlotDraw.Brush(0xB0, 0xC4, 0xD4, 0x50), 0.9);

    private OrbitSolution? _solution;
    private double _time;

    private OrbitSolution? _buildSolution;
    private Size _buildSize;
    private StreamGeometry? _orbitGeometry;
    private IReadOnlyList<Vec2>? _samples;
    private ViewTransform _transform;
    private double _stretch = 1.0;
    private double _frameRadius;

    public GlobalOrbitView()
    {
        SnapsToDevicePixels = true;
    }

    public void SetState(OrbitSolution? solution, double time)
    {
        _solution = solution;
        _time = time;
        InvalidateVisual();
    }

    private readonly record struct ViewTransform(double Scale, double Stretch, double Ox, double Oy)
    {
        public Point Map(Vec2 point) => new(Ox + point.X * Scale, Oy - point.Y * Scale * Stretch);

        public Point Map(double x, double y) => new(Ox + x * Scale, Oy - y * Scale * Stretch);
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth;
        double h = ActualHeight;
        if (w < 40.0 || h < 40.0)
        {
            return;
        }

        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        dc.PushClip(new RectangleGeometry(new Rect(0, 0, w, h)));
        dc.DrawRoundedRectangle(PanelBrush, null, new Rect(0, 0, w, h), 8, 8);

        OrbitSolution? solution = _solution;
        if (solution is null)
        {
            PlotDraw.Text(dc, "No valid orbit.", new Point(24, 24), 12, MutedBrush, false, dpi);
            dc.Pop();
            return;
        }

        if (solution.Kind == OrbitKind.RadialFall)
        {
            DrawRadialFall(dc, solution, w, h, dpi);
            dc.Pop();
            return;
        }

        if (_orbitGeometry is null || !ReferenceEquals(_buildSolution, solution) ||
            Math.Abs(_buildSize.Width - w) > 0.01 || Math.Abs(_buildSize.Height - h) > 0.01)
        {
            BuildGeometry(solution, w, h);
        }

        DrawGrid(dc, w, h, dpi);
        DrawOrbit(dc);
        DrawMarkers(dc, solution, w, h, dpi);
        DrawLegend(dc, solution, w, h, dpi);
        DrawHud(dc, solution, w, h, dpi);

        dc.Pop();
    }

    private void BuildGeometry(OrbitSolution solution, double w, double h)
    {
        IReadOnlyList<Vec2> samples = solution.BuildPathSamples();
        _samples = samples;
        _buildSolution = solution;
        _buildSize = new Size(w, h);
        _frameRadius = solution.SuggestedFrameRadius;

        double minX = double.MaxValue, maxX = double.MinValue;
        double minY = double.MaxValue, maxY = double.MinValue;
        foreach (Vec2 point in samples)
        {
            if (!double.IsFinite(point.X) || !double.IsFinite(point.Y))
            {
                continue;
            }

            minX = Math.Min(minX, point.X);
            maxX = Math.Max(maxX, point.X);
            minY = Math.Min(minY, point.Y);
            maxY = Math.Max(maxY, point.Y);
        }

        if (minX > maxX)
        {
            minX = -solution.Conditions.Radius;
            maxX = solution.Conditions.Radius;
            minY = -solution.Conditions.Radius;
            maxY = solution.Conditions.Radius;
        }

        double widthX = Math.Max(1e-6, maxX - minX);
        double heightY = Math.Max(0.0, maxY - minY);

        double stretch = 1.0;
        if (solution.IsBound && heightY > 0.0 && heightY < 0.16 * widthX)
        {
            stretch = Math.Clamp(0.36 * widthX / heightY, 1.0, 600.0);
        }

        double left = 58.0, right = 26.0, top = 48.0, bottom = 62.0;
        double availW = Math.Max(60.0, w - left - right);
        double availH = Math.Max(60.0, h - top - bottom);
        double plottedHeight = Math.Max(heightY * stretch, 1e-9);
        double scale = Math.Min(availW / widthX, availH / plottedHeight);
        if (!double.IsFinite(scale) || scale <= 0.0)
        {
            scale = 1.0;
        }

        double midX = 0.5 * (minX + maxX);
        double midY = 0.5 * (minY + maxY);
        double ox = left + availW / 2.0 - midX * scale;
        double oy = top + availH / 2.0 + midY * scale * stretch;

        _stretch = stretch;
        _transform = new ViewTransform(scale, stretch, ox, oy);

        var geometry = new StreamGeometry();
        using (StreamGeometryContext context = geometry.Open())
        {
            bool started = false;
            foreach (Vec2 point in samples)
            {
                if (!double.IsFinite(point.X) || !double.IsFinite(point.Y))
                {
                    continue;
                }

                Point screen = _transform.Map(point);
                if (!started)
                {
                    context.BeginFigure(screen, false, false);
                    started = true;
                }
                else
                {
                    context.LineTo(screen, true, false);
                }
            }
        }

        geometry.Freeze();
        _orbitGeometry = geometry;
    }

    private void DrawGrid(DrawingContext dc, double w, double h, double dpi)
    {
        if (_samples is null)
        {
            return;
        }

        double minX = double.MaxValue, maxX = double.MinValue;
        double minY = double.MaxValue, maxY = double.MinValue;
        foreach (Vec2 point in _samples)
        {
            if (!double.IsFinite(point.X))
            {
                continue;
            }

            minX = Math.Min(minX, point.X);
            maxX = Math.Max(maxX, point.X);
            minY = Math.Min(minY, point.Y);
            maxY = Math.Max(maxY, point.Y);
        }

        double width = Math.Max(1e-6, maxX - minX);
        double step = PlotDraw.NiceStep(width, 5);
        double first = Math.Ceiling(minX / step) * step;

        for (double x = first; x <= maxX; x += step)
        {
            Point top = _transform.Map(x, 0.0);
            if (top.X < 40.0 || top.X > w - 10.0)
            {
                continue;
            }

            dc.DrawLine(GridPen, new Point(top.X, 46.0), new Point(top.X, h - 58.0));
            PlotDraw.Text(dc, PlotDraw.TickLabel(x, step), new Point(top.X, h - 48.0), 10.0, FaintBrush,
                          false, dpi, TextAlign.Center);
        }

        // horizontal axis through the focus, labelled with the major-axis scale
        Point focus = _transform.Map(0.0, 0.0);
        if (focus.Y > 46.0 && focus.Y < h - 58.0)
        {
            dc.DrawLine(AxisPen, new Point(48.0, focus.Y), new Point(w - 14.0, focus.Y));
        }

        PlotDraw.Text(dc, "major-axis distance from the point mass  (m; k = 10³, M = 10⁶)",
                      new Point(w - 26.0, h - 28.0), 9.5, FaintBrush, false, dpi, TextAlign.Right);

        if (_stretch > 1.001)
        {
            PlotDraw.Text(dc, $"vertical (tangential) axis exaggerated ×{_stretch:0} — schematic, not a scale drawing",
                          new Point(58.0, 54.0), 10.0, WarnBrush, false, dpi);
        }
        else
        {
            PlotDraw.Text(dc, "axes at equal scale", new Point(58.0, 54.0), 10.0, MutedBrush, false, dpi);
        }
    }

    private void DrawOrbit(DrawingContext dc)
    {
        if (_orbitGeometry is null)
        {
            return;
        }

        dc.DrawGeometry(null, OrbitGlowPen, _orbitGeometry);
        dc.DrawGeometry(null, OrbitPen, _orbitGeometry);
        DrawDirectionArrows(dc);
    }

    private void DrawDirectionArrows(DrawingContext dc)
    {
        if (_samples is null || _samples.Count < 12)
        {
            return;
        }

        for (int k = 1; k <= 3; k++)
        {
            int index = _samples.Count * k / 4;
            index = Math.Clamp(index, 2, _samples.Count - 3);
            Point a = _transform.Map(_samples[index - 2]);
            Point b = _transform.Map(_samples[index]);
            Vec2 direction = new(b.X - a.X, b.Y - a.Y);
            if (direction.Length < 1.0)
            {
                continue;
            }

            DrawArrowHead(dc, b, direction.Normalized(), OrbitBrush, 4.5);
        }
    }

    private void DrawMarkers(DrawingContext dc, OrbitSolution solution, double w, double h, double dpi)
    {
        void Tag(DrawingContext context, Point target, string text, Brush brush, double pixelsPerDip,
                 double dx, double dy, TextAlign align, bool leader)
            => DrawTag(context, target, text, brush, pixelsPerDip, dx, dy, align, leader, w, h);

        Point focus = _transform.Map(0.0, 0.0);
        Point periapsis = _transform.Map(solution.Periapsis, 0.0);
        Point launch = _transform.Map(solution.LaunchPosition);

        // central point mass
        dc.DrawEllipse(MassBrush, null, focus, 3.6, 3.6);
        dc.DrawEllipse(null, PlotDraw.Pen(PlotDraw.Brush(0xF8, 0x71, 0x71, 0x55), 4.0), focus, 7.5, 7.5);

        // periapsis and apoapsis
        dc.DrawEllipse(PeriapsisBrush, PlotDraw.Pen(ProjectileBrush, 1.0), periapsis, 3.2, 3.2);
        Tag(dc, periapsis, $"PERIAPSIS  rₚ = {Formats.Length(solution.Periapsis)} from centre",
            PeriapsisBrush, dpi, -10.0, -34.0, TextAlign.Right, true);

        if (solution.IsBound)
        {
            Point apoapsis = _transform.Map(-solution.Apoapsis, 0.0);
            dc.DrawEllipse(ApoapsisBrush, null, apoapsis, 3.2, 3.2);
            Tag(dc, apoapsis, $"APOAPSIS  rₐ = {Formats.Length(solution.Apoapsis)} from centre",
                ApoapsisBrush, dpi, 10.0, 16.0, TextAlign.Left, true);
        }

        // launch point
        dc.DrawEllipse(null, PlotDraw.Pen(LaunchBrush, 1.6), launch, 4.6, 4.6);
        Tag(dc, launch, $"LAUNCH  R = {Formats.Length(solution.Conditions.Radius)} from centre",
            LaunchBrush, dpi, 10.0, -32.0, TextAlign.Left, true);

        Tag(dc, focus, "collapsed mass (point)", MutedBrush, dpi, -9.0, 9.0, TextAlign.Right, false);

        // current projectile
        if (solution.CanPropagate)
        {
            Vec2 perifocal = solution.PositionPerifocal(_time);
            Point current = _transform.Map(perifocal);
            if (double.IsFinite(current.X) && double.IsFinite(current.Y) &&
                current.X > -40 && current.X < w + 40 && current.Y > -40 && current.Y < h + 40)
            {
                dc.DrawEllipse(PlotDraw.Brush(0x38, 0xBD, 0xF8, 0x28), null, current, 9.5, 9.5);
                dc.DrawEllipse(ProjectileBrush, null, current, 3.4, 3.4);

                Vec2 velocity = solution.VelocityPerifocal(_time);
                var screenVelocity = new Vec2(velocity.X, -velocity.Y * _stretch);
                if (screenVelocity.Length > 0.0)
                {
                    Vec2 unit = screenVelocity.Normalized();
                    Point tip = new(current.X + unit.X * 30.0, current.Y + unit.Y * 30.0);
                    dc.DrawLine(PlotDraw.Pen(ProjectileBrush, 1.4), current, tip);
                    DrawArrowHead(dc, tip, unit, ProjectileBrush, 4.0);
                }

                if ((current - launch).Length > 36.0)
                {
                    Tag(dc, current, "projectile", ProjectileBrush, dpi, 12.0, -24.0, TextAlign.Left, false);
                }
            }
        }
    }

    private void DrawLegend(DrawingContext dc, OrbitSolution solution, double w, double h, double dpi)
    {
        double y = h - 82.0;
        dc.DrawLine(OrbitPen, new Point(20.0, y + 4.0), new Point(44.0, y + 4.0));
        PlotDraw.Text(dc, "exact inverse-square orbit", new Point(50.0, y - 4.0), 10.5, MutedBrush, false, dpi);

        string kind = solution.Kind switch
        {
            OrbitKind.Circle => "circle",
            OrbitKind.Ellipse => "ellipse",
            OrbitKind.Parabola => "parabolic escape",
            OrbitKind.Hyperbola => "hyperbolic flyby",
            _ => "radial fall"
        };
        PlotDraw.Text(dc, $"classified: {kind}", new Point(20.0, h - 62.0), 10.0, FaintBrush, false, dpi);

        if (!solution.IsBound)
        {
            PlotDraw.Text(dc, $"unbound path clipped at r = {Formats.Length(_frameRadius)}",
                          new Point(w - 26.0, 74.0), 9.5, MutedBrush, false, dpi, TextAlign.Right);
        }
    }

    private void DrawHud(DrawingContext dc, OrbitSolution solution, double w, double h, double dpi)
    {
        Vec2 position = solution.PositionPerifocal(_time);
        Vec2 velocity = solution.VelocityPerifocal(_time);
        if (!double.IsFinite(position.Length))
        {
            return;
        }

        double boxW = 196.0;
        var rect = new Rect(w - boxW - 14.0, 12.0, boxW, 70.0);
        dc.DrawRoundedRectangle(PlotDraw.Brush(0x08, 0x11, 0x18, 0xE6),
                                PlotDraw.Pen(PlotDraw.Brush(0x2C, 0x44, 0x57), 1.0), rect, 6.0, 6.0);

        PlotDraw.Text(dc, "SIMULATION TIME", new Point(rect.Left + 10.0, rect.Top + 7.0), 8.5, FaintBrush,
                      false, dpi);
        PlotDraw.Text(dc, $"{Formats.Number(_time, 1)} s", new Point(rect.Left + 10.0, rect.Top + 19.0),
                      12.0, TextBrush, true, dpi, mono: true);

        PlotDraw.Text(dc, $"r = {Formats.Length(position.Length)}", new Point(rect.Left + 10.0, rect.Top + 37.0),
                      9.5, MutedBrush, false, dpi, mono: true);
        PlotDraw.Text(dc, $"|v| = {Formats.Speed(velocity.Length)}", new Point(rect.Left + 10.0, rect.Top + 51.0),
                      9.5, MutedBrush, false, dpi, mono: true);
    }

    private void DrawRadialFall(DrawingContext dc, OrbitSolution solution, double w, double h, double dpi)
    {
        Point center = new(w * 0.5, h * 0.55);
        double radius = Math.Min(w, h) * 0.26;

        dc.DrawEllipse(null, PlotDraw.Pen(PlotDraw.Brush(0xF8, 0x71, 0x71, 0x90), 1.0), center, 4.0, 4.0);
        dc.DrawLine(PlotDraw.Pen(PlotDraw.Brush(0xF8, 0x71, 0x71, 0x60), 1.2, new[] { 4.0, 4.0 }),
                    new Point(center.X, center.Y - radius), center);
        dc.DrawEllipse(PlotDraw.Brush(0x4A, 0xDE, 0x80), null, new Point(center.X, center.Y - radius), 4.0, 4.0);
        PlotDraw.Text(dc, "launch", new Point(center.X + 10.0, center.Y - radius - 6.0), 10.0, MutedBrush,
                      false, dpi);

        PlotDraw.Text(dc, "ZERO ANGULAR MOMENTUM", new Point(w / 2.0, h * 0.16), 15.0, WarnBrush,
                      true, dpi, TextAlign.Center);
        PlotDraw.Text(dc, "The launch direction is radial, so h = 0.",
                      new Point(w / 2.0, h * 0.16 + 24.0), 11.5, TextBrush, false, dpi, TextAlign.Center);
        PlotDraw.Text(dc, "In this point-mass model the projectile falls through the singularity.",
                      new Point(w / 2.0, h * 0.16 + 42.0), 11.5, MutedBrush, false, dpi, TextAlign.Center);
        PlotDraw.Text(dc, "Propagation is stopped. Use a launch angle below 90° to get a finite periapsis.",
                      new Point(w / 2.0, h * 0.16 + 60.0), 11.5, MutedBrush, false, dpi, TextAlign.Center);

        PlotDraw.Text(dc, $"R = {Formats.Length(solution.Conditions.Radius)}   ·   v₀ = {Formats.Speed(solution.Conditions.Speed)}",
                      new Point(w / 2.0, h - 22.0), 10.0, FaintBrush, false, dpi, TextAlign.Center);
    }

    private void DrawTag(DrawingContext dc, Point target, string text, Brush brush, double dpi,
                     double dx, double dy, TextAlign align, bool leader, double w, double h)
    {
        FormattedText formatted = PlotDraw.Format(text, 10.0, brush, false, dpi);
        double x = target.X + dx;
        if (align == TextAlign.Right)
        {
            x -= formatted.Width;
        }
        else if (align == TextAlign.Center)
        {
            x -= formatted.Width / 2.0;
        }

        x = Math.Clamp(x, 10.0, Math.Max(10.0, w - formatted.Width - 10.0));
        double y = Math.Clamp(target.Y + dy, 42.0, Math.Max(42.0, h - 20.0));

        if (leader)
        {
            double edgeX = align == TextAlign.Right ? x + formatted.Width : x;
            dc.DrawLine(LeaderPen, target, new Point(edgeX, y + formatted.Height * 0.55));
        }

        var backdrop = new Rect(x - 4.0, y - 2.0, formatted.Width + 8.0, formatted.Height + 4.0);
        dc.DrawRoundedRectangle(TagBackdrop, null, backdrop, 3.0, 3.0);
        dc.DrawText(formatted, new Point(x, y));
    }

    private static void DrawArrowHead(DrawingContext dc, Point tip, Vec2 direction, Brush brush, double size)
    {
        Vec2 normal = direction.Rotate90Ccw();
        Point back = new(tip.X - direction.X * size, tip.Y - direction.Y * size);
        Point left = new(back.X + normal.X * size * 0.55, back.Y + normal.Y * size * 0.55);
        Point right = new(back.X - normal.X * size * 0.55, back.Y - normal.Y * size * 0.55);

        var geometry = new StreamGeometry();
        using (StreamGeometryContext context = geometry.Open())
        {
            context.BeginFigure(tip, true, true);
            context.LineTo(left, true, false);
            context.LineTo(right, true, false);
        }

        geometry.Freeze();
        dc.DrawGeometry(brush, null, geometry);
    }
}
