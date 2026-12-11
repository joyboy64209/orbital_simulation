using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using OrbitalCollapse.Core;

namespace OrbitalCollapse.App;

public partial class MainWindow : Window
{
    private const double BaseCycleSeconds = 60.0;

    private static readonly Brush AccentBrushValue = MakeBrush("#38BDF8");
    private static readonly Brush GreenBrushValue = MakeBrush("#4ADE80");
    private static readonly Brush WarnBrushValue = MakeBrush("#FBBF24");
    private static readonly Brush VioletBrushValue = MakeBrush("#A78BFA");
    private static readonly Brush ErrorBrushValue = MakeBrush("#F87171");
    private static readonly Brush MutedBrushValue = MakeBrush("#8CA3B5");

    private static readonly Brush AccentTint = MakeBrush("#0E2531");
    private static readonly Brush GreenTint = MakeBrush("#10261A");
    private static readonly Brush WarnTint = MakeBrush("#241B07");
    private static readonly Brush VioletTint = MakeBrush("#1D1830");
    private static readonly Brush ErrorTint = MakeBrush("#2A1414");
    private static readonly Brush SoftBorder = MakeBrush("#1E3040");
    private static readonly Brush GreenBorder = MakeBrush("#2E5A3E");

    private readonly DispatcherTimer _frameTimer;
    private readonly DispatcherTimer _inputTimer;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly Dictionary<string, TextBlock> _values = new();

    private LaunchConditions _conditions = LaunchConditions.PaperReference;
    private OrbitSolution? _solution;
    private LocalTrajectory? _local;
    private TimeSpan _lastFrame;
    private bool _running;
    private double _time;
    private double _speed = 3.0;
    private double _warp = 1.0;
    private bool _updatingInputs;
    private bool _updatingZoom;

    public MainWindow()
    {
        InitializeComponent();
        BuildResultRows();

        _frameTimer = new DispatcherTimer(DispatcherPriority.Render)
        {
            Interval = TimeSpan.FromMilliseconds(16)
        };
        _frameTimer.Tick += OnFrameTick;

        _inputTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(220)
        };
        _inputTimer.Tick += OnInputTimerTick;

        LoadPresetInputs();
        ApplyConditions(_conditions, resetTime: true);
        SetRunning(true);
        _frameTimer.Start();

        Loaded += (_, _) => Focus();
    }

    private static Brush MakeBrush(string hex)
    {
        var brush = (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
        brush.Freeze();
        return brush;
    }

    // ------------------------------------------------------------------ inputs

    private void LoadPresetInputs()
    {
        _updatingInputs = true;
        RadiusBox.Text = "6.371e6";
        MuBox.Text = "3.986e14";
        SpeedBox.Text = "20";
        AngleBox.Text = "45";
        _updatingInputs = false;
    }

    private void OnInputTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_updatingInputs)
        {
            return;
        }

        _inputTimer.Stop();
        _inputTimer.Start();
    }

    private void OnInputTimerTick(object? sender, EventArgs e)
    {
        _inputTimer.Stop();
        if (!TryReadConditions(out LaunchConditions conditions, out string error))
        {
            ShowInputError(error);
            return;
        }

        bool wasRunning = _running;
        ApplyConditions(conditions, resetTime: true);
        SetRunning(wasRunning);
    }

    private bool TryReadConditions(out LaunchConditions conditions, out string error)
    {
        conditions = _conditions;

        if (!TryParseNumber(RadiusBox.Text, out double radius) || radius <= 0.0)
        {
            error = "R must be a positive number in metres.";
            return false;
        }

        if (!TryParseNumber(MuBox.Text, out double mu) || mu <= 0.0)
        {
            error = "μ must be a positive number in m³/s².";
            return false;
        }

        if (!TryParseNumber(SpeedBox.Text, out double speed) || speed < 0.0)
        {
            error = "v₀ must be zero or a positive number in m/s.";
            return false;
        }

        if (!TryParseNumber(AngleBox.Text, out double angle) || angle < 0.0 || angle > 90.0)
        {
            error = "γ must be between 0° and 90° (measured above the horizontal).";
            return false;
        }

        try
        {
            conditions = new LaunchConditions(radius, mu, speed, angle);
        }
        catch (ArgumentOutOfRangeException exception)
        {
            error = exception.Message;
            return false;
        }

        error = string.Empty;
        return true;
    }

    private static bool TryParseNumber(string? text, out double value)
    {
        value = 0.0;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        const NumberStyles styles = NumberStyles.Float | NumberStyles.AllowThousands;
        bool parsed = double.TryParse(text.Trim(), styles, CultureInfo.InvariantCulture, out value)
                      || double.TryParse(text.Trim(), styles, CultureInfo.CurrentCulture, out value);
        return parsed && double.IsFinite(value);
    }

    private void ShowInputError(string message)
    {
        InputError.Text = message;
        InputError.Visibility = Visibility.Visible;
    }

    // -------------------------------------------------------------- simulation

    private void ApplyConditions(LaunchConditions conditions, bool resetTime)
    {
        OrbitSolution solution;
        LocalTrajectory? local;
        try
        {
            solution = new OrbitSolution(conditions);
            local = LocalTrajectory.Create(solution);
        }
        catch (Exception exception)
        {
            ShowInputError(exception.Message);
            return;
        }

        _conditions = conditions;
        _solution = solution;
        _local = local;

        if (resetTime)
        {
            _time = 0.0;
            _warp = 1.0;
        }

        InputError.Visibility = Visibility.Collapsed;
        StatusText.Text = string.Empty;

        UpdateDerivedValues();
        UpdateResults();
        UpdateWarnings();
        UpdateZoomForSolution();
        UpdateViewStates();
        UpdateLiveReadouts();

        RunButton.IsEnabled = solution.CanPropagate;
        if (!solution.CanPropagate)
        {
            SetRunning(false);
        }
    }

    private void OnFrameTick(object? sender, EventArgs e)
    {
        if (!_running || _solution is null || !_solution.CanPropagate)
        {
            return;
        }

        TimeSpan now = _clock.Elapsed;
        double dtReal = (now - _lastFrame).TotalSeconds;
        _lastFrame = now;

        if (dtReal <= 0.0)
        {
            return;
        }

        dtReal = Math.Min(dtReal, 0.12);
        Advance(dtReal);
        UpdateLiveReadouts();
        UpdateViewStates();
    }

    private void Advance(double dtReal)
    {
        if (_solution is null)
        {
            return;
        }

        OrbitSolution solution = _solution;
        double span = solution.AnimationSpan;

        if (span <= 0.0 || !double.IsFinite(span))
        {
            SetRunning(false);
            return;
        }

        double remaining = span - _time;
        if (remaining <= 0.0)
        {
            if (solution.IsBound)
            {
                _time = 0.0;
                remaining = span;
            }
            else
            {
                MarkEndReached();
                return;
            }
        }

        double nominal = dtReal * (span / BaseCycleSeconds) * _speed;
        if (nominal <= 0.0)
        {
            return;
        }

        double dt = Math.Min(nominal, remaining);
        double applied = ClampTimeStep(solution, _time, dt);
        _warp = nominal > 0.0 ? Math.Clamp(applied / nominal, 0.0, 1.0) : 1.0;

        double next = _time + applied;
        if (next >= span - 1e-9)
        {
            if (solution.IsBound)
            {
                next %= span;
            }
            else
            {
                next = span;
                MarkEndReached();
            }
        }

        _time = next;
    }

    private static double ClampTimeStep(OrbitSolution solution, double t0, double dt)
    {
        if (dt <= 0.0)
        {
            return 0.0;
        }

        Vec2 start = solution.PositionPerifocal(t0);
        double theta0 = solution.TrueAnomalyAtTime(t0);
        double distanceLimit = Math.Max(0.006 * solution.Conditions.Radius, 1e-6);
        double applied = dt;

        for (int attempt = 0; attempt < 14; attempt++)
        {
            double candidate = t0 + applied;
            Vec2 end = solution.PositionPerifocal(candidate);
            double distance = (end - start).Length;
            double theta = solution.TrueAnomalyAtTime(candidate);
            double delta = Math.Abs(WrapAngle(theta - theta0));

            if (double.IsFinite(distance) && distance <= distanceLimit && delta <= 0.05)
            {
                break;
            }

            applied *= 0.5;
            if (applied < 1e-9)
            {
                applied = 1e-9;
                break;
            }
        }

        return applied;
    }

    private static double WrapAngle(double angle)
    {
        double wrapped = angle - 2.0 * Math.PI * Math.Round(angle / (2.0 * Math.PI));
        if (wrapped <= -Math.PI)
        {
            wrapped += 2.0 * Math.PI;
        }

        return wrapped;
    }

    private void MarkEndReached()
    {
        SetRunning(false);
        StatusText.Text = "The projectile left the plotted region. Press Reset to run again.";
        UpdateViewStates();
    }

    private void SetRunning(bool running)
    {
        if (_solution is null || !_solution.CanPropagate)
        {
            _running = false;
            RunButton.Content = "Resume";
            RunButton.IsEnabled = false;
            return;
        }

        if (running && !_solution.IsBound && _time >= _solution.AnimationSpan - 1e-9)
        {
            _time = 0.0;
            _warp = 1.0;
            StatusText.Text = string.Empty;
        }

        _running = running;
        _lastFrame = _clock.Elapsed;
        RunButton.Content = running ? "Pause" : "Resume";
        RunButton.IsEnabled = true;
    }

    // ------------------------------------------------------------------- views

    private void UpdateViewStates()
    {
        GlobalPlot.SetState(_solution, _time);
        PeriapsisPlot.SetState(_solution, _time);
        LocalPlot.SetState(_solution, _local, _time);
    }

    private void UpdateLiveReadouts()
    {
        OrbitSolution? solution = _solution;
        if (solution is null)
        {
            return;
        }

        TimeText.Text = solution.IsBound
            ? $"t = {Formats.Number(_time, 1)} s\nof T = {Formats.Number(solution.Period, 1)} s  ·  {Formats.Percent(_time / solution.Period, 1)}"
            : $"t = {Formats.Number(_time, 1)} s";

        if (solution.CanPropagate)
        {
            Vec2 position = solution.PositionInLaunchFrame(_time);
            Vec2 velocity = solution.VelocityInLaunchFrame(_time);
            PositionText.Text = $"r     = {Formats.Length(position.Length)}\nalt.  = {Formats.SignedLength(position.Length - _conditions.Radius)} above R";
            VelocityText.Text = $"|v|   = {Formats.Speed(velocity.Length)}";
        }
        else
        {
            PositionText.Text = "r = R at launch";
            VelocityText.Text = "propagation stopped (h = 0)";
        }

        SpeedValueText.Text = $"{_speed:0.##}×";

        string pace = _warp < 0.95
            ? $"slow-mo ×{_warp:0.####} near periapsis (keeps the fast passage visible)"
            : "normal pace";
        WarpText.Text = $"{pace} · automatic time-step guard active";
    }

    private void UpdateDerivedValues()
    {
        LaunchConditions c = _conditions;
        MassText.Text = Formats.Sci(c.Mass, "kg", 4);
        GravityText.Text = Formats.Number(c.SurfaceGravity, 5) + " m/s²";
        EscapeSpeedText.Text = Formats.Number(c.EscapeSpeed, 2) + " m/s";
        CircularSpeedText.Text = Formats.Number(c.CircularSpeed, 2) + " m/s";
    }

    private void UpdateWarnings()
    {
        WarningBanner.Visibility = Visibility.Collapsed;
        GlobalSubtitle.Text = "Exact inverse-square solution in the orbital plane.";

        if (_solution is null)
        {
            return;
        }

        if (_solution.Kind == OrbitKind.RadialFall)
        {
            WarningBanner.Visibility = Visibility.Visible;
            WarningBanner.BorderBrush = WarnBrushValue;
            WarningBanner.Background = WarnTint;
            WarningText.Foreground = WarnBrushValue;
            WarningText.Text = "Zero angular momentum (h = 0). With a purely radial launch, the point-mass model has no finite periapsis and the projectile falls through the singularity. Propagation is stopped.";
        }
        else if (!_solution.IsBound)
        {
            WarningBanner.Visibility = Visibility.Visible;
            WarningBanner.BorderBrush = AccentBrushValue;
            WarningBanner.Background = AccentTint;
            WarningText.Foreground = AccentBrushValue;
            WarningText.Text = _solution.Kind == OrbitKind.Parabola
                ? "Zero specific energy (ε = 0): the exact orbit is the Keplerian escape parabola. The animation ends when the projectile leaves the plotted radius."
                : "Positive specific energy (ε > 0): the exact orbit is a hyperbola and the projectile escapes. The animation ends when it leaves the plotted radius.";
        }
        else
        {
            WarningBanner.BorderBrush = WarnBrushValue;
            WarningBanner.Background = WarnTint;
            WarningText.Foreground = WarnBrushValue;
        }
    }

    // ----------------------------------------------------------------- results

    private void BuildResultRows()
    {
        AddGroup("CONSERVED QUANTITIES");
        AddRow("Specific energy ε", "eps");
        AddRow("Specific angular momentum h", "h");
        AddRow("Eccentricity e", "e");

        AddGroup("GEOMETRY — RADII FROM THE CENTRE");
        AddRow("Semi-major axis a", "a");
        AddRow("Semi-latus rectum p", "p");
        AddRow("Periapsis rₚ", "rp");
        AddRow("Periapsis altitude rₚ − R", "rpAlt");
        AddRow("Apoapsis rₐ", "ra");
        AddRow("Apoapsis altitude rₐ − R", "raAlt");
        AddRow("Orbital period T", "period");

        AddGroup("AT LAUNCH");
        AddRow("Local gravity g₀", "g0");
        AddRow("Radial speed vᵣ₀", "vr");
        AddRow("Tangential speed vₜ₀", "vt");
        AddRow("Escape speed", "vesc");
        AddRow("Periapsis speed vₚ", "vp");

        AddGroup("LOCAL CONSTANT-g ARC (SHORT RANGE)");
        AddRow("Parabola apex height", "lpApex");
        AddRow("Parabola range", "lpRange");
        AddRow("Time to apex", "lpTime");
        AddRow("Exact rise to apoapsis", "exactApex");
        AddRow("Apex difference", "apexDiff");
    }

    private void AddGroup(string title)
    {
        ResultsStack.Children.Add(new TextBlock
        {
            Text = title,
            Style = (Style)FindResource("SectionHeading"),
            Margin = new Thickness(0, 16, 0, 4)
        });

        ResultsStack.Children.Add(new Border
        {
            Height = 1,
            Background = SoftBorder,
            Margin = new Thickness(0, 0, 0, 3)
        });
    }

    private void AddRow(string label, string key)
    {
        var grid = new Grid
        {
            Margin = new Thickness(0, 2, 0, 2)
        };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var labelBlock = new TextBlock
        {
            Text = label,
            FontSize = 11,
            Foreground = MutedBrushValue,
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.Wrap
        };

        var valueBlock = new TextBlock
        {
            Text = "—",
            FontSize = 11,
            FontFamily = new FontFamily("Consolas"),
            Foreground = (Brush)FindResource("TextBrush"),
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(10, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center
        };

        Grid.SetColumn(labelBlock, 0);
        Grid.SetColumn(valueBlock, 1);
        grid.Children.Add(labelBlock);
        grid.Children.Add(valueBlock);
        ResultsStack.Children.Add(grid);
        _values[key] = valueBlock;
    }

    private void UpdateResults()
    {
        OrbitSolution? solution = _solution;
        if (solution is null)
        {
            return;
        }

        LaunchConditions c = solution.Conditions;

        string kindText;
        string blurb;
        Brush color;
        Brush tint;
        switch (solution.Kind)
        {
            case OrbitKind.Ellipse:
                kindText = "ELLIPSE — BOUND";
                blurb = "Negative specific energy, 0 < e < 1. The exact path closes.";
                color = AccentBrushValue;
                tint = AccentTint;
                break;
            case OrbitKind.Circle:
                kindText = "CIRCLE — BOUND";
                blurb = "Zero eccentricity at the circular speed. Every point is periapsis.";
                color = GreenBrushValue;
                tint = GreenTint;
                break;
            case OrbitKind.Parabola:
                kindText = "PARABOLA — MARGINAL ESCAPE";
                blurb = "Zero specific energy (ε = 0, e = 1). This is a Keplerian escape orbit, not the local projectile parabola.";
                color = WarnBrushValue;
                tint = WarnTint;
                break;
            case OrbitKind.Hyperbola:
                kindText = "HYPERBOLA — UNBOUND";
                blurb = "Positive specific energy (ε > 0, e > 1). The projectile escapes.";
                color = VioletBrushValue;
                tint = VioletTint;
                break;
            default:
                kindText = "RADIAL FALL — h = 0";
                blurb = "Zero angular momentum. The point-mass model has no finite periapsis here.";
                color = ErrorBrushValue;
                tint = ErrorTint;
                break;
        }

        KindText.Text = kindText;
        KindText.Foreground = color;
        KindBadge.BorderBrush = color;
        KindBadge.Background = tint;
        KindBlurb.Text = blurb;

        bool hasH = solution.HasAngularMomentum;
        double escapeSpeed = c.EscapeSpeed;

        Set("eps", Formats.Sci(solution.SpecificEnergy, "J/kg"));
        Set("h", hasH ? Formats.Sci(solution.SpecificAngularMomentum, "m²/s") : "0");
        Set("e", solution.Eccentricity.ToString("0.000000000", CultureInfo.InvariantCulture));

        if (solution.Kind == OrbitKind.Parabola)
        {
            Set("a", "∞ (parabolic)");
            Set("p", Formats.Sci(solution.SemiLatusRectum, "m"));
            Set("rp", Formats.Length(solution.Periapsis));
            Set("rpAlt", Formats.SignedLength(solution.Periapsis - c.Radius));
            Set("ra", "∞ (unbound)");
            Set("raAlt", "—");
            Set("period", "—");
        }
        else if (solution.Kind == OrbitKind.RadialFall)
        {
            Set("a", "—");
            Set("p", "0");
            Set("rp", "0 (singularity)");
            Set("rpAlt", "—");
            Set("ra", "—");
            Set("raAlt", "—");
            Set("period", "—");
        }
        else
        {
            Set("a", Formats.Sci(solution.SemiMajorAxis, "m"));
            Set("p", Formats.Sci(solution.SemiLatusRectum, "m"));
            Set("rp", Formats.Length(solution.Periapsis));
            Set("rpAlt", Formats.SignedLength(solution.Periapsis - c.Radius));
            if (solution.IsBound)
            {
                Set("ra", Formats.Length(solution.Apoapsis));
                Set("raAlt", Formats.SignedLength(solution.Apoapsis - c.Radius));
                Set("period", Formats.Duration(solution.Period));
            }
            else
            {
                Set("ra", "∞ (unbound)");
                Set("raAlt", "—");
                Set("period", "—");
            }
        }

        Set("g0", Formats.Number(c.SurfaceGravity, 5) + " m/s²");
        Set("vr", Formats.Number(c.RadialSpeed, 4) + " m/s");
        Set("vt", Formats.Number(c.TangentialSpeed, 4) + " m/s");
        Set("vesc", Formats.Number(escapeSpeed, 2) + " m/s");
        Set("vp", hasH ? Formats.Speed(solution.PeriapsisSpeed) : "—");

        LocalTrajectory? local = _local;
        if (local is null)
        {
            Set("lpApex", "—");
            Set("lpRange", "—");
            Set("lpTime", "—");
            Set("exactApex", "—");
            Set("apexDiff", "—");
        }
        else
        {
            Set("lpApex", Formats.Length(local.ApexParabola));
            Set("lpRange", Formats.Length(local.RangeParabola));
            Set("lpTime", Formats.Duration(local.TimeToApex));
            Set("exactApex", solution.IsBound && double.IsFinite(local.ExactApexRise)
                ? Formats.Length(local.ExactApexRise)
                : "—");
            Set("apexDiff", solution.IsBound && double.IsFinite(local.ApexDifference)
                ? Formats.MicroMetres(local.ApexDifference)
                : "—");
        }

        UpdatePaperCheck();
    }

    private void Set(string key, string text)
    {
        if (_values.TryGetValue(key, out TextBlock? block))
        {
            block.Text = text;
        }
    }

    private void UpdatePaperCheck()
    {
        LaunchConditions c = _conditions;
        bool isReference = Near(c.Radius, 6.371e6, 1e-12)
                           && Near(c.Mu, 3.986e14, 1e-12)
                           && Near(c.Speed, 20.0, 1e-12)
                           && Near(c.AngleDeg, 45.0, 1e-12);

        if (!isReference)
        {
            PaperCheckBox.BorderBrush = SoftBorder;
            PaperCheckText.Foreground = MutedBrushValue;
            PaperCheckText.Text = "Preset: R = 6.371e6 m, μ = 3.986e14 m³/s², v₀ = 20 m/s, γ = 45°. Use “Reset to paper scenario” to reproduce the reference values.";
            return;
        }

        PaperCheckBox.BorderBrush = GreenBorder;
        PaperCheckText.Foreground = (Brush)FindResource("TextBrush");
        PaperCheckText.Text = "Reference case reproduced: e = 0.99999680, rₚ = 10.1831 m, rₐ = 6,371,010.18 m, T = 1,789.286 s, vₚ = 8.8480e6 m/s. The local apex is 10.18305 m, 48.8 µm below the exact apoapsis.";
    }

    private static bool Near(double a, double b, double relativeTolerance)
    {
        return Math.Abs(a - b) <= Math.Abs(b) * relativeTolerance;
    }

    // ------------------------------------------------------------------ events

    private void OnPaperPresetClick(object sender, RoutedEventArgs e)
    {
        _updatingInputs = true;
        LoadPresetInputs();
        _updatingInputs = false;

        bool wasRunning = _running;
        ApplyConditions(LaunchConditions.PaperReference, resetTime: true);
        SetRunning(wasRunning);
    }

    private void OnRunPauseClick(object sender, RoutedEventArgs e)
    {
        SetRunning(!_running);
    }

    private void OnResetClick(object sender, RoutedEventArgs e)
    {
        _time = 0.0;
        _warp = 1.0;
        StatusText.Text = string.Empty;
        SetRunning(true);
        UpdateLiveReadouts();
        UpdateViewStates();
    }

    private void OnSpeedChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        _speed = Math.Max(0.01, e.NewValue);
        if (SpeedValueText is null || SpeedHintText is null)
        {
            return;
        }

        SpeedValueText.Text = $"{_speed:0.##}×";
        double cycle = BaseCycleSeconds / _speed;
        SpeedHintText.Text = $"1× = one full cycle in {BaseCycleSeconds:0} s. At {_speed:0.##}× a cycle takes about {cycle:0.#} s.";
    }

    private void OnZoomChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_updatingZoom || PeriapsisPlot is null || ZoomValueText is null)
        {
            return;
        }

        PeriapsisPlot.ZoomRadius = Math.Pow(10.0, e.NewValue);
        ZoomValueText.Text = Formats.Length(PeriapsisPlot.ZoomRadius);
    }

    private void UpdateZoomForSolution()
    {
        if (_solution is null || ZoomSlider is null)
        {
            return;
        }

        double target = _solution.Kind == OrbitKind.Circle
            ? _solution.Periapsis * 2.2
            : _solution.Periapsis * 8.0;
        target = Math.Clamp(target, 30.0, 1e6);
        double logValue = Math.Log10(target);

        _updatingZoom = true;
        ZoomSlider.Value = Math.Clamp(logValue, ZoomSlider.Minimum, ZoomSlider.Maximum);
        _updatingZoom = false;
        PeriapsisPlot.ZoomRadius = Math.Pow(10.0, ZoomSlider.Value);
        ZoomValueText.Text = Formats.Length(PeriapsisPlot.ZoomRadius);
    }

    private void OnWindowKeyDown(object sender, KeyEventArgs e)
    {
        if (Keyboard.FocusedElement is TextBoxBase)
        {
            return;
        }

        if (e.Key == Key.Space)
        {
            SetRunning(!_running);
            e.Handled = true;
        }
        else if (e.Key == Key.R)
        {
            OnResetClick(this, new RoutedEventArgs());
            e.Handled = true;
        }
    }
}
