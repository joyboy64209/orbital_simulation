using System;
using OrbitalCollapse.Core;

// Validation harness for the pure physics core. It prints the paper's reference
// case and checks the exact orbit, the local approximation and the edge cases.

int failures = 0;

void Check(bool condition, string message)
{
    if (condition)
    {
        Console.WriteLine($"  PASS  {message}");
    }
    else
    {
        failures++;
        Console.WriteLine($"  FAIL  {message}");
    }
}

bool Close(double actual, double expected, double relativeTolerance)
{
    if (double.IsNaN(actual) || double.IsNaN(expected))
    {
        return false;
    }

    double scale = Math.Max(Math.Abs(expected), 1e-12);
    return Math.Abs(actual - expected) / scale <= relativeTolerance;
}

Console.WriteLine("== Paper reference case ==");
var conditions = LaunchConditions.PaperReference;
var solution = new OrbitSolution(conditions);
var local = LocalTrajectory.Create(solution)
            ?? throw new InvalidOperationException("Local trajectory was not created.");

Console.WriteLine($"  g0            = {conditions.SurfaceGravity:G10} m/s^2");
Console.WriteLine($"  v_r0          = {conditions.RadialSpeed:G10} m/s");
Console.WriteLine($"  v_t0          = {conditions.TangentialSpeed:G10} m/s");
Console.WriteLine($"  epsilon       = {solution.SpecificEnergy:G10} J/kg");
Console.WriteLine($"  h             = {solution.SpecificAngularMomentum:G10} m^2/s");
Console.WriteLine($"  e             = {solution.Eccentricity:G12}");
Console.WriteLine($"  a             = {solution.SemiMajorAxis:G10} m");
Console.WriteLine($"  p             = {solution.SemiLatusRectum:G10} m");
Console.WriteLine($"  r_p           = {solution.Periapsis:G10} m");
Console.WriteLine($"  r_a           = {solution.Apoapsis:G10} m");
Console.WriteLine($"  r_a - R       = {solution.Apoapsis - conditions.Radius:G10} m");
Console.WriteLine($"  T             = {solution.Period:G10} s  ({solution.Period / 60.0:G8} min)");
Console.WriteLine($"  v_p           = {solution.PeriapsisSpeed:G10} m/s");
Console.WriteLine($"  local apex    = {local.ApexParabola:G10} m");
Console.WriteLine($"  local range   = {local.RangeParabola:G10} m");
Console.WriteLine($"  apex diff     = {(local.ApexDifference * 1e6):G6} um");
Console.WriteLine($"  max |d| local = {(local.MaxAbsoluteDifference * 1e6):G6} um");
Console.WriteLine($"  orbit kind    = {solution.Kind}");
Console.WriteLine();

Check(Close(conditions.SurfaceGravity, 9.820240, 1e-6), "g0 matches 9.82024 m/s^2");
Check(Close(conditions.RadialSpeed, 14.1421, 1e-5), "v_r0 matches 14.1421 m/s");
Check(Close(conditions.TangentialSpeed, 14.1421, 1e-5), "v_t0 matches 14.1421 m/s");
Check(Close(solution.SpecificEnergy, -6.25645e7, 1e-6), "epsilon matches -6.25645e7 J/kg");
Check(Close(solution.SpecificAngularMomentum, 9.00995e7, 1e-6), "h matches 9.00995e7 m^2/s");
Check(Close(solution.Eccentricity, 0.999996803, 1e-8), "e matches 0.999996803");
Check(Close(solution.SemiMajorAxis, 3.18551e6, 1e-6), "a matches 3.18551e6 m");
Check(Close(solution.SemiLatusRectum, 20.366102, 1e-6), "p matches 20.366102 m");
Check(Close(solution.Periapsis, 10.1831, 1e-5), "r_p matches 10.1831 m");
Check(Close(solution.Apoapsis, 6371010.1831, 1e-9), "r_a matches 6 371 010.1831 m");
Check(Close(solution.Period, 1789.286, 1e-6), "T matches 1789.286 s");
Check(Close(solution.PeriapsisSpeed, 8.8480e6, 1e-5), "v_p matches 8.8480e6 m/s");
Check(solution.Kind == OrbitKind.Ellipse, "reference orbit is classified as an ellipse");
Check(Close(local.ApexParabola, 10.18305, 1e-6), "local apex matches 10.18305 m");
Check(Close(local.RangeParabola, 40.73220, 1e-6), "local range matches 40.73220 m");
Check(Math.Abs(local.ApexDifference) < 1e-4 && local.ApexDifference > 0.0, "exact apoapsis is above the local parabola by < 0.1 mm");
Check(Close(local.ApexDifference * 1e6, 48.8, 0.2), "apex difference is about 48.8 um");
Console.WriteLine();

Console.WriteLine("== Exact propagation consistency ==");
var rng = new Random(7);
double worstEnergy = 0.0;
double worstAngular = 0.0;
double worstPeriodic = 0.0;
for (int i = 0; i < 200; i++)
{
    double t = rng.NextDouble() * solution.Period;
    Vec2 pos = solution.PositionInLaunchFrame(t);
    Vec2 vel = solution.VelocityInLaunchFrame(t);
    double r = pos.Length;
    double v2 = vel.LengthSquared;
    double energy = v2 / 2.0 - conditions.Mu / r;
    double h = Math.Abs(Vec2.Cross(pos, vel));
    worstEnergy = Math.Max(worstEnergy, Math.Abs(energy - solution.SpecificEnergy) / Math.Abs(solution.SpecificEnergy));
    worstAngular = Math.Max(worstAngular, Math.Abs(h - solution.SpecificAngularMomentum) / solution.SpecificAngularMomentum);
}

{
    Vec2 start = solution.PositionInLaunchFrame(0.0);
    Vec2 end = solution.PositionInLaunchFrame(solution.Period);
    worstPeriodic = (end - start).Length / conditions.Radius;
}

Check(worstEnergy < 1e-8, $"energy conserved along the orbit (worst relative error {worstEnergy:G3})");
Check(worstAngular < 1e-8, $"angular momentum conserved along the orbit (worst relative error {worstAngular:G3})");
Check(worstPeriodic < 1e-8, $"position repeats after one period (worst relative error {worstPeriodic:G3})");
Check(Close(solution.PositionInLaunchFrame(0.0).Length, conditions.Radius, 1e-8), "starts at the launch radius");
Check(Math.Abs(solution.AltitudeAboveTangentPlane(0.0)) < 1e-3, "starts at zero altitude above the tangent plane");
Check(Close(solution.TrueAnomalyAtLaunch * 180.0 / Math.PI, 180.0, 2e-3), "launch point is very close to apoapsis");
Check((solution.VelocityInLaunchFrame(0.0) - new Vec2(conditions.RadialSpeed, conditions.TangentialSpeed)).Length < 1e-6,
      "velocity at t=0 equals the launch velocity");

// Periapsis speed must equal h / r_p, which also equals mu (1 + e) / h at theta = 0.
double periapsisSpeedFromConic = conditions.Mu * (1.0 + solution.Eccentricity) / solution.SpecificAngularMomentum;
Check(Close(periapsisSpeedFromConic, solution.PeriapsisSpeed, 1e-12), "periapsis speed equals h/r_p");
Console.WriteLine();

Console.WriteLine("== Edge cases ==");

var circularConditions = new LaunchConditions(6.371e6, 3.986e14, Math.Sqrt(3.986e14 / 6.371e6), 0.0);
var circular = new OrbitSolution(circularConditions);
Check(circular.Kind == OrbitKind.Circle, $"circular launch is classified as a circle (e = {circular.Eccentricity:G3})");
Check(Close(circular.Periapsis, circular.SemiMajorAxis, 1e-9), "circle periapsis equals its semi-major axis");

var parabolicConditions = new LaunchConditions(6.371e6, 3.986e14, Math.Sqrt(2.0 * 3.986e14 / 6.371e6), 45.0);
var parabolic = new OrbitSolution(parabolicConditions);
Check(parabolic.Kind == OrbitKind.Parabola, $"escape-energy launch is classified as a parabola (e = {parabolic.Eccentricity:G6})");
Check(double.IsPositiveInfinity(parabolic.Apoapsis) && double.IsPositiveInfinity(parabolic.SemiMajorAxis), "parabola has no finite apoapsis or semi-major axis");
Check(Close(parabolic.Periapsis, parabolic.SemiLatusRectum / 2.0, 1e-9), "parabola periapsis is p/2");

var hyperbolicConditions = new LaunchConditions(6.371e6, 3.986e14, 15000.0, 30.0);
var hyperbolic = new OrbitSolution(hyperbolicConditions);
Check(hyperbolic.Kind == OrbitKind.Hyperbola && hyperbolic.Eccentricity > 1.0, $"fast launch is a hyperbola (e = {hyperbolic.Eccentricity:G6})");
Check(hyperbolic.SemiMajorAxis < 0.0, "hyperbola semi-major axis is negative");
Check(hyperbolic.AnimationSpan > 0.0 && double.IsFinite(hyperbolic.AnimationSpan), $"hyperbola has a finite animation span ({hyperbolic.AnimationSpan:G6} s)");
var path = hyperbolic.BuildPathSamples();
bool insideFrame = true;
foreach (Vec2 point in path)
{
    if (point.Length > hyperbolic.SuggestedFrameRadius * 1.001)
    {
        insideFrame = false;
        break;
    }
}

Check(insideFrame, "hyperbola drawing samples stay inside the frame radius");
Check(Close(hyperbolic.PositionInLaunchFrame(0.0).Length, 6.371e6, 1e-12), "hyperbola starts at the launch radius");

var radialConditions = new LaunchConditions(6.371e6, 3.986e14, 100.0, 90.0);
var radial = new OrbitSolution(radialConditions);
Check(radial.Kind == OrbitKind.RadialFall && !radial.CanPropagate, "horizontal launch is a zero-angular-momentum radial fall");
Check(double.IsNaN(radial.PositionPerifocal(0.0).X), "radial fall does not propagate through the singularity");
Check(LocalTrajectory.Create(radial) is null, "radial fall has no local parabola");

// Time and true anomaly round-trip for all conic types.
double worstRoundTrip = 0.0;
foreach (OrbitSolution orbit in new[] { solution, hyperbolic, parabolic })
{
    for (int i = 1; i <= 40; i++)
    {
        double t = orbit.AnimationSpan * i / 41.0;
        double theta = orbit.TrueAnomalyAtTime(t);
        double back = orbit.TimeSincePeriapsis(theta) - orbit.TimeSincePeriapsis(orbit.TrueAnomalyAtLaunch);
        double difference = back - t;
        if (orbit.IsBound)
        {
            difference -= Math.Round(difference / orbit.Period) * orbit.Period;
        }

        worstRoundTrip = Math.Max(worstRoundTrip, Math.Abs(difference) / Math.Max(1.0, Math.Abs(t)));
    }
}

Check(worstRoundTrip < 1e-8, $"time/anomaly round-trip is accurate for all conics (worst {worstRoundTrip:G3})");

Console.WriteLine();
Console.WriteLine("== Random input robustness ==");
var random = new Random(12345);
bool robust = true;
int tested = 0;
for (int i = 0; i < 400; i++)
{
    double radius = Math.Pow(10.0, 3.0 + random.NextDouble() * 7.0);
    double mu = Math.Pow(10.0, 10.0 + random.NextDouble() * 20.0);
    double speed = random.NextDouble() * 80000.0;
    double angle = random.NextDouble() * 90.0;

    try
    {
        var randomConditions = new LaunchConditions(radius, mu, speed, angle);
        var orbit = new OrbitSolution(randomConditions);
        tested++;

        Vec2 start = orbit.PositionPerifocal(0.0);
        if (orbit.CanPropagate && (!double.IsFinite(start.X) || !double.IsFinite(start.Y)))
        {
            robust = false;
            Console.WriteLine($"  non-finite start: R={radius:G4} mu={mu:G4} v={speed:G4} gamma={angle:G4}");
        }

        if (orbit.CanPropagate)
        {
            if (!orbit.IsBound && orbit.BuildPathSamples().Count < 2)
            {
                robust = false;
                Console.WriteLine($"  empty path: R={radius:G4} mu={mu:G4} v={speed:G4} gamma={angle:G4}");
            }

            Vec2 middle = orbit.PositionPerifocal(orbit.AnimationSpan * 0.37);
            if (!double.IsFinite(middle.X) || !double.IsFinite(middle.Y))
            {
                robust = false;
                Console.WriteLine($"  non-finite propagation: R={radius:G4} mu={mu:G4} v={speed:G4} gamma={angle:G4}");
            }

            var randomLocal = LocalTrajectory.Create(orbit);
            if (randomLocal is not null &&
                (!double.IsFinite(randomLocal.ApexParabola) || !double.IsFinite(randomLocal.RangeParabola) ||
                 !double.IsFinite(randomLocal.MaxAbsoluteDifference)))
            {
                robust = false;
                Console.WriteLine($"  non-finite local arc: R={radius:G4} mu={mu:G4} v={speed:G4} gamma={angle:G4}");
            }
        }
    }
    catch (Exception exception)
    {
        robust = false;
        Console.WriteLine($"  exception: R={radius:G4} mu={mu:G4} v={speed:G4} gamma={angle:G4}: {exception.Message}");
    }
}

Check(robust, $"400 random launches run without exceptions or invalid values ({tested} created)");

Console.WriteLine();
Console.WriteLine(failures == 0 ? "ALL CHECKS PASSED" : $"{failures} CHECK(S) FAILED");
return failures == 0 ? 0 : 1;
