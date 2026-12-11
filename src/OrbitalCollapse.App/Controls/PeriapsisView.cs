using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using OrbitalCollapse.Core;

namespace OrbitalCollapse.App.Controls;

/// <summary>
/// Equal-scale zoom around the point mass, so the very small periapsis of a
/// highly eccentric orbit can be seen without distorting either axis.
/// </summary>
public sealed class PeriapsisView : FrameworkElement
{
    private static readonly SolidColorBrush PanelBrush = PlotDraw.Brush(0x0B, 0x15, 0x1D);
    private static readonly SolidColorBrush GridBrush = PlotDraw.Brush(0x18, 0x28, 0x35);
    private static readonly SolidColorBrush MutedBrush = PlotDraw.Brush(0x84, 0x9B, 0xAE);
    private static readonly SolidColorBrush FaintBrush = PlotDraw.Brush(0x4E, 0x64, 0x76);
    private static readonly SolidColorBrush TextBrush = PlotDraw.Brush(0xE8, 0xF1, 0xF8);
    private static readonly SolidColorBrush OrbitBrush = PlotDraw.Brush(0x38, 0xBD, 0xF8);
    private static readonly SolidColorBrush PeriapsisBrush = PlotDraw.Brush(0xF4, 0x72, 0xB6);
    private static readonly SolidColorBrush MassBrush = PlotDraw.Brush(0xF8, 0x71, 0x71);
    private static readonly SolidColorBrush LaunchBrush = PlotDraw.Brush(0x4A, 0xDE, 0x80);
    private static readonly SolidColorBrush WarnBrush = PlotDraw.Brush(0xFB, 0xBF, 0x24);

    private static readonly Pen OrbitPen = PlotDraw.Pen(OrbitBrush, 1.9);
    private static readonly Pen GlowPen = PlotDraw.Pen(PlotDraw.Brush(0x38, 0xBD, 0xF8, 0x28), 7.0);
    private static readonly Pen GridPen = PlotDraw.Pen(GridBrush, 1.0);
    private static readonly Pen AxisPen = PlotDraw.Pen(PlotDraw.Brush(0x2A, 0x3F, 0x50), 1.0);
    private static readonly Pen LeaderPen = PlotDraw.Pen(PlotDraw.Brush(0xB0, 0xC4, 0xD4, 0x50), 0.9);

    private OrbitSolution? _solution;
    private double _time;
    private double _zoom = 120.0;

    private OrbitSolution? _buildSolution;
    private Size _buildSize;
    private double _buildZoom;
    private StreamGeometry? _geometry;
    private Point _origin;
    private double _scale;

    public PeriapsisView()
    {
        SnapsToDevicePixels = true;
    }

    public double ZoomRadius
    {
        get => _zoom;
        set
        {
            double clamped = Math.Clamp(value, 20.0, 3e6);
            if (Math.Abs(clamped - _zoom) < 1e-9)
            {
                return;
            }

            _zoom = clamped;
            _geometry = null;
            InvalidateVisual();
        }
    }

    public void SetState(OrbitSolution? solution, double time)
    {
        _solution = solution;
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

        OrbitSolution? solution = _solution;
        if (solution is null || !solution.CanPropagate)
        {
            PlotDraw.Text(dc, "No finite periapsis for this launch.",
                          new Point(w / 2.0, h / 2.0 - 8.0), 12.0, WarnBrush, false, dpi, TextAlign.Center);
            PlotDraw.Text(dc, "Set an angle below 90° and a positive tangential speed.",
                          new Point(w / 2.0, h / 2.0 + 12.0), 10.5, MutedBrush, false, dpi, TextAlign.Center);
            dc.Pop();
            return;
        }

        if (_geometry is null || !ReferenceEquals(_buildSolution, solution) ||
            Math.Abs(_buildZoom - _zoom) > 1e-9 ||
            Math.Abs(_buildSize.Width - w) > 0.01 || Math.Abs(_buildSize.Height - h) > 0.01)
        {
            BuildGeometry(solution, w, h);
        }

        DrawScale(dc, w, h, dpi);
        DrawOrbit(dc);
        DrawMarkers(dc, solution, w, h, dpi);
        DrawHeader(dc, solution, w, h, dpi);

        dc.Pop();
    }

    private void BuildGeometry(OrbitSolution solution, double w, double h)
    {
        _buildSolution = solution;
        _buildSize = new Size(w, h);
        _buildZoom = _zoom;

        _origin = new Point(w * 0.5, h * 0.51);
        _scale = (Math.Min(w, h) * 0.5 - 24.0) / _zoom;
        if (_scale <= 0.0 || !double.IsFinite(_scale))
        {
            _scale = 1.0;
        }

        IReadOnlyList<Vec2> samples = solution.BuildSectorSamples(_zoom * 1.35, 6000);
        var geometry = new StreamGeometry();
        using (StreamGeometryContext context = geometry.Open())
        {
            bool started = false;
            foreach (Vec2 point in samples)
            {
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
        _geometry = geometry;
    }

    private Point Map(Vec2 point) => new(_origin.X + point.X * _scale, _origin.Y - point.Y * _scale);

    private void DrawScale(DrawingContext dc, double w, double h, double dpi)
    {
        dc.DrawLine(AxisPen, new Point(18.0, _origin.Y), new Point(w - 18.0, _origin.Y));
        dc.DrawLine(AxisPen, new Point(_origin.X, 40.0), new Point(_origin.X, h - 24.0));

        foreach (double fraction in new[] { 0.5, 1.0 })
        {
            double radius = _zoom * fraction;
            dc.DrawEllipse(null, GridPen, _origin, radius * _scale, radius * _scale);
            PlotDraw.Text(dc, Formats.Length(radius), new Point(_origin.X + radius * _scale, _origin.Y + 3.0),
                          9.0, FaintBrush, false, dpi);
        }

        PlotDraw.Text(dc, "equal horizontal and vertical scale", new Point(16.0, 10.0), 9.5, FaintBrush, false, dpi);
        PlotDraw.Text(dc, "toward periapsis →", new Point(w - 16.0, h - 20.0), 9.0, FaintBrush,
                      false, dpi, TextAlign.Right);
    }

    private void DrawOrbit(DrawingContext dc)
    {
        if (_geometry is null)
        {
            return;
        }

        dc.DrawGeometry(null, GlowPen, _geometry);
        dc.DrawGeometry(null, OrbitPen, _geometry);
    }

    private void DrawMarkers(DrawingContext dc, OrbitSolution solution, double w, double h, double dpi)
    {
        Point focus = _origin;
        dc.DrawEllipse(MassBrush, null, focus, 3.4, 3.4);
        dc.DrawEllipse(null, PlotDraw.Pen(PlotDraw.Brush(0xF8, 0x71, 0x71, 0x55), 4.0), focus, 7.0, 7.0);

        Point periapsis = Map(new Vec2(solution.Periapsis, 0.0));
        bool periapsisVisible = IsInside(periapsis, w, h);
        if (periapsisVisible)
        {
            dc.DrawEllipse(PeriapsisBrush, PlotDraw.Pen(TextBrush, 1.0), periapsis, 3.4, 3.4);
        }

        Point launch = Map(solution.LaunchPosition);
        if (IsInside(launch, w, h))
        {
            dc.DrawEllipse(null, PlotDraw.Pen(LaunchBrush, 1.4), launch, 4.0, 4.0);
            PlotDraw.Text(dc, "launch", new Point(launch.X + 9.0, launch.Y - 6.0), 9.5, LaunchBrush, false, dpi);
        }

        if (solution.CanPropagate)
        {
            Vec2 position = solution.PositionPerifocal(_time);
            Point current = Map(position);
            if (IsInside(current, w, h))
            {
                dc.DrawEllipse(PlotDraw.Brush(0x38, 0xBD, 0xF8, 0x30), null, current, 8.0, 8.0);
                dc.DrawEllipse(TextBrush, null, current, 2.8, 2.8);
            }
        }

        PlotDraw.Text(dc, "point mass", new Point(focus.X + 9.0, focus.Y + 6.0), 9.5, MutedBrush, false, dpi);

        if (periapsisVisible)
        {
            double tx = Math.Clamp(periapsis.X - 8.0, 100.0, w - 12.0);
            PlotDraw.Text(dc, $"periapsis  rₚ = {Formats.Length(solution.Periapsis)}", new Point(tx, periapsis.Y - 26.0),
                          10.0, PeriapsisBrush, false, dpi, TextAlign.Right);
            dc.DrawLine(LeaderPen, periapsis, new Point(tx, periapsis.Y - 10.0));
        }
        else
        {
            PlotDraw.Text(dc, $"periapsis is {Formats.Length(solution.Periapsis)} from the centre — increase the zoom",
                          new Point(w / 2.0, h - 46.0), 10.5, WarnBrush, false, dpi, TextAlign.Center);
        }
    }

    private void DrawHeader(DrawingContext dc, OrbitSolution solution, double w, double h, double dpi)
    {
        PlotDraw.Text(dc, $"view radius = {Formats.Length(_zoom)}", new Point(16.0, h - 36.0), 10.0,
                      TextBrush, true, dpi, mono: true);
        string orbit = solution.Kind == OrbitKind.Circle
            ? "circular orbit: every point is periapsis"
            : $"exact path near periapsis (rₚ = {Formats.Length(solution.Periapsis)})";
        PlotDraw.Text(dc, orbit, new Point(16.0, h - 20.0), 9.5, FaintBrush, false, dpi);
    }

    private static bool IsInside(Point point, double w, double h)
    {
        return double.IsFinite(point.X) && double.IsFinite(point.Y) &&
               point.X > 12.0 && point.X < w - 12.0 && point.Y > 36.0 && point.Y < h - 48.0;
    }
}
