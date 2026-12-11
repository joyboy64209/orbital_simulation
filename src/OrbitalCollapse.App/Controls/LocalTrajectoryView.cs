using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using OrbitalCollapse.Core;

namespace OrbitalCollapse.App.Controls;

/// <summary>
/// Compares the short-range constant-gravity parabola with the exact Keplerian
/// path in the launch tangent-plane frame. The two curves almost coincide, so a
/// magenta trace exaggerates their vertical difference (clearly labelled) and
/// the actual difference is reported in micrometres.
/// </summary>
public sealed class LocalTrajectoryView : FrameworkElement
{
    private static readonly SolidColorBrush PanelBrush = PlotDraw.Brush(0x0B, 0x15, 0x1D);
    private static readonly SolidColorBrush GridBrush = PlotDraw.Brush(0x18, 0x28, 0x35);
    private static readonly SolidColorBrush AxisBrush = PlotDraw.Brush(0x2A, 0x3F, 0x50);
    private static readonly SolidColorBrush MutedBrush = PlotDraw.Brush(0x84, 0x9B, 0xAE);
    private static readonly SolidColorBrush FaintBrush = PlotDraw.Brush(0x4E, 0x64, 0x76);
    private static readonly SolidColorBrush TextBrush = PlotDraw.Brush(0xE8, 0xF1, 0xF8);
    private static readonly SolidColorBrush ExactBrush = PlotDraw.Brush(0x38, 0xBD, 0xF8);
    private static readonly SolidColorBrush ParabolaBrush = PlotDraw.Brush(0xFB, 0xBF, 0x24);
    private static readonly SolidColorBrush DiffBrush = PlotDraw.Brush(0xF4, 0x72, 0xB6);
    private static readonly SolidColorBrush LaunchBrush = PlotDraw.Brush(0x4A, 0xDE, 0x80);

    private static readonly Pen ExactPen = PlotDraw.Pen(ExactBrush, 1.9);
    private static readonly Pen ParabolaPen = PlotDraw.Pen(ParabolaBrush, 1.8, new[] { 5.0, 3.5 });
    private static readonly Pen DiffPen = PlotDraw.Pen(DiffBrush, 1.1, new[] { 2.5, 2.5 });
    private static readonly Pen GridPen = PlotDraw.Pen(GridBrush, 1.0);
    private static readonly Pen AxisPen = PlotDraw.Pen(AxisBrush, 1.0);

    private OrbitSolution? _solution;
    private LocalTrajectory? _local;
    private double _time;

    private Size _buildSize;
    private LocalTrajectory? _buildLocal;
    private StreamGeometry? _exactGeometry;
    private StreamGeometry? _parabolaGeometry;
    private StreamGeometry? _differenceGeometry;

    private Point _origin;
    private double _scale;
    private double _yTop;
    private double _gain;
    private double _plotLeft;
    private double _plotTop;
    private double _plotRight;
    private double _plotBottom;

    public LocalTrajectoryView()
    {
        SnapsToDevicePixels = true;
    }

    public void SetState(OrbitSolution? solution, LocalTrajectory? local, double time)
    {
        _solution = solution;
        _local = local;
        _time = time;
        InvalidateVisual();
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

        LocalTrajectory? local = _local;
        OrbitSolution? solution = _solution;
        if (local is null || solution is null)
        {
            PlotDraw.Text(dc, "The constant-gravity parabola is undefined for this launch.",
                          new Point(w / 2.0, h / 2.0 - 8.0), 11.5, ParabolaBrush, false, dpi, TextAlign.Center);
            PlotDraw.Text(dc, "It needs a launch speed with a horizontal component.",
                          new Point(w / 2.0, h / 2.0 + 12.0), 10.0, MutedBrush, false, dpi, TextAlign.Center);
            dc.Pop();
            return;
        }

        if (_exactGeometry is null || !ReferenceEquals(_buildLocal, local) ||
            Math.Abs(_buildSize.Width - w) > 0.01 || Math.Abs(_buildSize.Height - h) > 0.01)
        {
            BuildGeometry(local, w, h);
        }

        DrawHeader(dc, local, w, h, dpi);
        DrawGrid(dc, local, w, h, dpi);
        DrawCurves(dc);
        DrawMarkers(dc, local, solution, w, h, dpi);

        dc.Pop();
    }

    private void BuildGeometry(LocalTrajectory local, double w, double h)
    {
        _buildLocal = local;
        _buildSize = new Size(w, h);

        _plotLeft = 56.0;
        _plotTop = 54.0;
        _plotRight = w - 16.0;
        _plotBottom = h - 34.0;

        double xSpan = Math.Max(1e-6, local.XMax);
        _gain = local.MaxAbsoluteDifference > 1e-12 ? 3.0 / local.MaxAbsoluteDifference : 0.0;

        double maxY = Math.Max(local.ApexParabola, local.ExactMaxHeight);
        maxY = Math.Max(maxY, local.ApexParabola + _gain * local.MaxAbsoluteDifference);
        _yTop = Math.Max(0.5, maxY * 1.15);
        double yBottom = -0.06 * _yTop;

        double scale = Math.Min((_plotRight - _plotLeft) / xSpan,
                                (_plotBottom - _plotTop) / (_yTop - yBottom));
        _scale = scale > 0.0 && double.IsFinite(scale) ? scale : 1.0;
        _origin = new Point(_plotLeft, _plotBottom + yBottom * _scale);

        _exactGeometry = BuildCurve(local.ExactPoints, point => point);
        _parabolaGeometry = BuildCurve(local.ParabolaPoints, point => point);
        _differenceGeometry = BuildAmplifiedCurve(local);
    }

    private StreamGeometry BuildCurve(IReadOnlyList<Vec2> points, Func<Vec2, Vec2> transform)
    {
        var geometry = new StreamGeometry();
        using (StreamGeometryContext context = geometry.Open())
        {
            bool started = false;
            foreach (Vec2 source in points)
            {
                Vec2 point = transform(source);
                if (!double.IsFinite(point.X) || !double.IsFinite(point.Y))
                {
                    continue;
                }

                Point screen = Map(point);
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
        return geometry;
    }

    private StreamGeometry BuildAmplifiedCurve(LocalTrajectory local)
    {
        var amplified = new List<Vec2>(local.ParabolaPoints.Count);
        int count = Math.Min(local.ExactPoints.Count, local.ParabolaPoints.Count);
        for (int i = 0; i < count; i++)
        {
            Vec2 exact = local.ExactPoints[i];
            Vec2 parabola = local.ParabolaPoints[i];
            if (!double.IsFinite(exact.Y) || !double.IsFinite(parabola.Y))
            {
                continue;
            }

            double y = parabola.Y + _gain * (exact.Y - parabola.Y);
            amplified.Add(new Vec2(parabola.X, y));
        }

        return BuildCurve(amplified, point => point);
    }

    private Point Map(Vec2 point) => new(_origin.X + point.X * _scale, _origin.Y - point.Y * _scale);

    private void DrawGrid(DrawingContext dc, LocalTrajectory local, double w, double h, double dpi)
    {
        dc.DrawLine(AxisPen, new Point(_plotLeft, _origin.Y), new Point(_plotRight, _origin.Y));
        dc.DrawLine(AxisPen, new Point(_origin.X, _plotBottom), new Point(_origin.X, _plotTop));

        double xStep = PlotDraw.NiceStep(local.XMax, 5);
        for (double x = 0.0; x <= local.XMax + 1e-9; x += xStep)
        {
            double px = _origin.X + x * _scale;
            if (px > _plotRight + 1.0)
            {
                break;
            }

            dc.DrawLine(GridPen, new Point(px, _plotTop), new Point(px, _plotBottom));
            PlotDraw.Text(dc, PlotDraw.TickLabel(x, xStep), new Point(px, _plotBottom + 6.0), 9.0,
                          FaintBrush, false, dpi, TextAlign.Center);
        }

        double yStep = PlotDraw.NiceStep(_yTop, 4);
        for (double y = 0.0; y <= _yTop + 1e-9; y += yStep)
        {
            double py = _origin.Y - y * _scale;
            if (py < _plotTop - 1.0)
            {
                break;
            }

            dc.DrawLine(GridPen, new Point(_plotLeft, py), new Point(_plotRight, py));
            PlotDraw.Text(dc, PlotDraw.TickLabel(y, yStep), new Point(_plotLeft - 7.0, py - 5.0), 9.0,
                          FaintBrush, false, dpi, TextAlign.Right);
        }

        PlotDraw.Text(dc, "x (m)", new Point(_plotRight, h - 12.0), 9.0, FaintBrush, false, dpi, TextAlign.Right);
        PlotDraw.Text(dc, "y (m)", new Point(8.0, _plotTop - 14.0), 9.0, FaintBrush, false, dpi);
    }

    private void DrawHeader(DrawingContext dc, LocalTrajectory local, double w, double h, double dpi)
    {
        PlotDraw.Text(dc, $"difference ×{_gain:0,0} (visual)",
                      new Point(12.0, 10.0), 8.5, DiffBrush, false, dpi);

        double legendY = 26.0;
        double x = Math.Max(12.0, w - 168.0);
        dc.DrawLine(ExactPen, new Point(x, legendY + 4.0), new Point(x + 18.0, legendY + 4.0));
        PlotDraw.Text(dc, "exact", new Point(x + 23.0, legendY - 2.0), 9.0, MutedBrush, false, dpi);

        double x2 = x + 68.0;
        dc.DrawLine(ParabolaPen, new Point(x2, legendY + 4.0), new Point(x2 + 18.0, legendY + 4.0));
        PlotDraw.Text(dc, "parabola", new Point(x2 + 23.0, legendY - 2.0), 9.0, MutedBrush, false, dpi);

        PlotDraw.Text(dc, $"apex {Formats.Length(local.ApexParabola)}  ·  max sep {Formats.MicroMetres(local.MaxAbsoluteDifference)}",
                      new Point(12.0, h - 12.0), 8.5, FaintBrush, false, dpi);
    }

    private void DrawCurves(DrawingContext dc)
    {
        if (_exactGeometry is not null)
        {
            dc.DrawGeometry(null, ExactPen, _exactGeometry);
        }

        if (_parabolaGeometry is not null)
        {
            dc.DrawGeometry(null, ParabolaPen, _parabolaGeometry);
        }

        if (_differenceGeometry is not null)
        {
            dc.DrawGeometry(null, DiffPen, _differenceGeometry);
        }
    }

    private void DrawMarkers(DrawingContext dc, LocalTrajectory local, OrbitSolution solution, double w, double h,
                             double dpi)
    {
        dc.DrawEllipse(null, PlotDraw.Pen(LaunchBrush, 1.5), _origin, 4.0, 4.0);

        Point apex = Map(new Vec2(local.RangeParabola / 2.0, local.ApexParabola));
        if (apex.Y > _plotTop - 2.0 && apex.Y < _plotBottom)
        {
            dc.DrawLine(PlotDraw.Pen(ParabolaBrush, 1.0, new[] { 3.0, 3.0 }),
                        new Point(apex.X, apex.Y), new Point(apex.X, _origin.Y));
            PlotDraw.Text(dc, "apex", new Point(apex.X + 5.0, apex.Y + 5.0), 9.0, ParabolaBrush, false, dpi);
        }

        if (solution.CanPropagate)
        {
            double x = solution.TangentOffset(_time);
            double y = solution.AltitudeAboveTangentPlane(_time);
            Point current = Map(new Vec2(x, y));
            if (x >= 0.0 && x <= local.XMax * 1.02 &&
                current.Y > _plotTop - 2.0 && current.Y < _plotBottom + 2.0)
            {
                dc.DrawEllipse(PlotDraw.Brush(0x38, 0xBD, 0xF8, 0x30), null, current, 7.5, 7.5);
                dc.DrawEllipse(TextBrush, null, current, 2.8, 2.8);
            }
        }

        if (_origin.X > _plotLeft - 30.0)
        {
            PlotDraw.Text(dc, "launch", new Point(_origin.X + 8.0, _origin.Y + 4.0), 8.5, LaunchBrush, false, dpi);
        }
    }
}
