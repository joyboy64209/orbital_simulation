using System;
using System.Collections.Generic;

namespace OrbitalCollapse.Core;

/// <summary>
/// Exact two-body (Keplerian) solution for a projectile released at the launch
/// radius with a continuous position and velocity while the central mass is a
/// fixed point at the origin.
///
/// The plane of motion is described in two coordinate frames:
///  - the <b>launch frame</b>: x = initial outward radial direction, y = initial
///    tangential direction (the direction of horizontal motion at launch);
///  - the <b>perifocal frame</b>: x toward periapsis, y 90 degrees ahead in the
///    direction of motion.
/// </summary>
public sealed class OrbitSolution
{
    private readonly double _eccentricVectorNorm;
    private readonly int _hSign;
    private readonly double _timeOfPeriapsis;
    private readonly double _meanMotion;

    public OrbitSolution(LaunchConditions conditions)
    {
        Conditions = conditions ?? throw new ArgumentNullException(nameof(conditions));

        double r0 = conditions.Radius;
        double mu = conditions.Mu;
        double vr = conditions.RadialSpeed;
        double vt = conditions.TangentialSpeed;

        var position0 = new Vec2(r0, 0.0);
        var velocity0 = new Vec2(vr, vt);

        SpecificEnergy = 0.5 * (vr * vr + vt * vt) - mu / r0;
        SignedAngularMomentum = Vec2.Cross(position0, velocity0);
        double h = Math.Abs(SignedAngularMomentum);
        _hSign = SignedAngularMomentum >= 0.0 ? 1 : -1;
        SpecificAngularMomentum = h;

        // Zero-angular-momentum test, relative to the natural scale R*v0.
        double hScale = Math.Max(1.0, r0 * Math.Max(conditions.Speed, 1e-30));
        HasAngularMomentum = h > 1e-12 * hScale;

        if (!HasAngularMomentum)
        {
            Kind = OrbitKind.RadialFall;
            Eccentricity = 1.0;
            SemiLatusRectum = 0.0;
            SemiMajorAxis = double.NaN;
            Periapsis = 0.0;
            Apoapsis = double.NaN;
            Period = double.NaN;
            PeriapsisSpeed = double.NaN;
            EccentricityVector = new Vec2(-1.0, 0.0);
            PeriapsisDirection = new Vec2(-1.0, 0.0);
            MotionDirection = new Vec2(0.0, -1.0);
            TrueAnomalyAtLaunch = Math.PI;
            _eccentricVectorNorm = 1.0;
            _timeOfPeriapsis = double.NaN;
            _meanMotion = double.NaN;
            LaunchPosition = new Vec2(r0, 0.0);
            LaunchVelocity = velocity0;
            return;
        }

        double p = h * h / mu;
        SemiLatusRectum = p;

        // Eccentricity vector e = (v x h)/mu - r_hat, expressed in the launch frame.
        var eVector = new Vec2(vt * h / mu - 1.0, -vr * h / mu);
        double e = eVector.Length;
        _eccentricVectorNorm = e;
        EccentricityVector = eVector;

        double energyTolerance = 1e-12 * Math.Max(mu / r0, 1.0);
        if (Math.Abs(SpecificEnergy) <= energyTolerance)
        {
            Kind = OrbitKind.Parabola;
            e = 1.0;
        }
        else if (SpecificEnergy < 0.0)
        {
            Kind = e < 1e-9 ? OrbitKind.Circle : OrbitKind.Ellipse;
        }
        else
        {
            Kind = OrbitKind.Hyperbola;
        }

        Eccentricity = e;

        if (Kind is OrbitKind.Ellipse or OrbitKind.Circle)
        {
            SemiMajorAxis = -mu / (2.0 * SpecificEnergy);
            Periapsis = p / (1.0 + e);
            Apoapsis = SemiMajorAxis * (1.0 + e);
            Period = 2.0 * Math.PI * Math.Sqrt(SemiMajorAxis * SemiMajorAxis * SemiMajorAxis / mu);
            _meanMotion = Math.Sqrt(mu / (SemiMajorAxis * SemiMajorAxis * SemiMajorAxis));
        }
        else if (Kind == OrbitKind.Hyperbola)
        {
            SemiMajorAxis = -mu / (2.0 * SpecificEnergy); // negative by convention
            Periapsis = p / (1.0 + e);
            Apoapsis = double.PositiveInfinity;
            Period = double.NaN;
            double aAbs = Math.Abs(SemiMajorAxis);
            _meanMotion = Math.Sqrt(mu / (aAbs * aAbs * aAbs));
        }
        else
        {
            SemiMajorAxis = double.PositiveInfinity;
            Periapsis = p / (1.0 + e);
            Apoapsis = double.PositiveInfinity;
            Period = double.NaN;
            _meanMotion = double.NaN;
        }

        PeriapsisSpeed = h / Periapsis;

        // Perifocal basis vectors, written in launch-frame components. For a
        // (near-)circular orbit the eccentricity vector is numerically noise, so
        // use the launch radius as a stable reference direction.
        Vec2 pHat = e > 1e-7 ? eVector / e : new Vec2(1.0, 0.0);
        Vec2 qHat = _hSign * pHat.Rotate90Ccw();
        PeriapsisDirection = pHat;
        MotionDirection = qHat;

        // True anomaly of the launch point, measured from periapsis.
        TrueAnomalyAtLaunch = Math.Atan2(Vec2.Dot(new Vec2(1.0, 0.0), qHat),
                                         Vec2.Dot(new Vec2(1.0, 0.0), pHat));

        if (Kind is OrbitKind.Ellipse or OrbitKind.Circle)
        {
            _timeOfPeriapsis = TimeSincePeriapsis(TrueAnomalyAtLaunch);
        }
        else if (Kind == OrbitKind.Hyperbola)
        {
            _timeOfPeriapsis = TimeSincePeriapsis(TrueAnomalyAtLaunch);
        }
        else
        {
            _timeOfPeriapsis = TimeSincePeriapsis(TrueAnomalyAtLaunch);
        }

        LaunchPosition = PositionInLaunchFrame(0.0);
        LaunchVelocity = VelocityInLaunchFrame(0.0);

        SuggestedFrameRadius = Math.Max(2.6 * r0, 30.0 * Periapsis);
        AnimationSpan = ComputeOutboundEndTime(SuggestedFrameRadius);
    }

    public LaunchConditions Conditions { get; }

    public OrbitKind Kind { get; }

    public double SpecificEnergy { get; }

    public double SpecificAngularMomentum { get; }

    public double SignedAngularMomentum { get; }

    public double Eccentricity { get; }

    public double SemiMajorAxis { get; }

    public double SemiLatusRectum { get; }

    /// <summary>Periapsis distance from the centre.</summary>
    public double Periapsis { get; }

    /// <summary>Apoapsis distance from the centre; +infinity for unbound orbits.</summary>
    public double Apoapsis { get; }

    /// <summary>Orbital period for bound orbits; NaN otherwise.</summary>
    public double Period { get; }

    /// <summary>Speed at periapsis, h / r_p.</summary>
    public double PeriapsisSpeed { get; }

    public Vec2 EccentricityVector { get; }

    /// <summary>Unit vector from the focus toward periapsis, in launch-frame components.</summary>
    public Vec2 PeriapsisDirection { get; }

    /// <summary>Unit vector 90 degrees ahead of periapsis in the direction of motion.</summary>
    public Vec2 MotionDirection { get; }

    /// <summary>True anomaly of the launch point.</summary>
    public double TrueAnomalyAtLaunch { get; }

    public Vec2 LaunchPosition { get; }

    public Vec2 LaunchVelocity { get; }

    public bool HasAngularMomentum { get; }

    public bool IsBound => Kind is OrbitKind.Ellipse or OrbitKind.Circle;

    public bool CanPropagate => Kind != OrbitKind.RadialFall;

    /// <summary>Radius used to frame unbound trajectories in the global view.</summary>
    public double SuggestedFrameRadius { get; }

    /// <summary>
    /// Simulated time covered by one animation cycle: one full period for bound
    /// orbits, or the outward leg to the frame radius for unbound orbits.
    /// </summary>
    public double AnimationSpan { get; }

    public double SemiMinorAxis
    {
        get
        {
            if (IsBound)
            {
                return Math.Sqrt(SemiMajorAxis * SemiLatusRectum);
            }

            return double.NaN;
        }
    }

    /// <summary>
    /// Position in the perifocal frame (x toward periapsis) at time t since launch.
    /// The position is evaluated from the eccentric/hyperbolic anomaly or from
    /// Barker's parameter, never from p/(1 + e cos theta), because the latter
    /// loses all precision (or overflows) for a bound orbit with e rounded to 1.
    /// </summary>
    public Vec2 PositionPerifocal(double t)
    {
        if (!CanPropagate)
        {
            return new Vec2(double.NaN, double.NaN);
        }

        double e = Eccentricity;
        double p = SemiLatusRectum;

        switch (Kind)
        {
            case OrbitKind.Ellipse:
            case OrbitKind.Circle:
            {
                double meanAnomaly = WrapToPi(_meanMotion * (t + _timeOfPeriapsis));
                double eccentricAnomaly = SolveEllipticKepler(meanAnomaly, e);
                double a = SemiMajorAxis;
                double b = Math.Sqrt(a * p);
                return new Vec2(a * (Math.Cos(eccentricAnomaly) - e), b * Math.Sin(eccentricAnomaly));
            }

            case OrbitKind.Hyperbola:
            {
                double meanAnomaly = _meanMotion * (t + _timeOfPeriapsis);
                double hyperbolicAnomaly = SolveHyperbolicKepler(meanAnomaly, e);
                double aAbs = Math.Abs(SemiMajorAxis);
                return new Vec2(aAbs * (e - Math.Cosh(hyperbolicAnomaly)),
                                aAbs * Math.Sqrt(e * e - 1.0) * Math.Sinh(hyperbolicAnomaly));
            }

            case OrbitKind.Parabola:
            {
                double c = 6.0 * Math.Sqrt(Conditions.Mu / (p * p * p)) * (t + _timeOfPeriapsis);
                double d = SolveBarker(c);
                return new Vec2(p * (1.0 - d * d) / 2.0, p * d);
            }

            default:
                return new Vec2(double.NaN, double.NaN);
        }
    }

    /// <summary>Velocity in the perifocal frame at time t since launch.</summary>
    public Vec2 VelocityPerifocal(double t)
    {
        if (!CanPropagate)
        {
            return new Vec2(double.NaN, double.NaN);
        }

        double theta = TrueAnomalyAtTime(t);
        double mu = Conditions.Mu;
        double h = SpecificAngularMomentum;
        double factor = mu / h;
        return new Vec2(-factor * Math.Sin(theta), factor * (Eccentricity + Math.Cos(theta)));
    }

    /// <summary>Position in the launch frame: x radial, y tangential.</summary>
    public Vec2 PositionInLaunchFrame(double t)
    {
        Vec2 perifocal = PositionPerifocal(t);
        return perifocal.X * PeriapsisDirection + perifocal.Y * MotionDirection;
    }

    /// <summary>Velocity in the launch frame: x radial, y tangential.</summary>
    public Vec2 VelocityInLaunchFrame(double t)
    {
        Vec2 perifocal = VelocityPerifocal(t);
        return perifocal.X * PeriapsisDirection + perifocal.Y * MotionDirection;
    }

    /// <summary>Height above the launch tangent plane, using the exact Keplerian orbit.</summary>
    public double AltitudeAboveTangentPlane(double t)
    {
        return PositionInLaunchFrame(t).X - Conditions.Radius;
    }

    /// <summary>Distance from the launch meridian along the launch tangent, exact orbit.</summary>
    public double TangentOffset(double t)
    {
        return PositionInLaunchFrame(t).Y;
    }

    /// <summary>Orbit radius at a true anomaly, in metres.</summary>
    public double RadiusAtTrueAnomaly(double theta)
    {
        double denominator = 1.0 + Eccentricity * Math.Cos(theta);
        if (denominator <= 1e-14)
        {
            return double.PositiveInfinity;
        }

        return SemiLatusRectum / denominator;
    }

    /// <summary>True anomaly at a given time since launch.</summary>
    public double TrueAnomalyAtTime(double t)
    {
        if (!CanPropagate)
        {
            return double.NaN;
        }

        switch (Kind)
        {
            case OrbitKind.Ellipse:
            case OrbitKind.Circle:
            {
                double meanAnomaly = WrapToPi(_meanMotion * (t + _timeOfPeriapsis));
                double eccentricAnomaly = SolveEllipticKepler(meanAnomaly, Eccentricity);
                double sinE = Math.Sin(eccentricAnomaly);
                double cosE = Math.Cos(eccentricAnomaly);
                return Math.Atan2(Math.Sqrt(Math.Max(0.0, 1.0 - Eccentricity * Eccentricity)) * sinE,
                                  cosE - Eccentricity);
            }

            case OrbitKind.Hyperbola:
            {
                double meanAnomaly = _meanMotion * (t + _timeOfPeriapsis);
                double hyperbolicAnomaly = SolveHyperbolicKepler(meanAnomaly, Eccentricity);
                double sinhH = Math.Sinh(hyperbolicAnomaly);
                double coshH = Math.Cosh(hyperbolicAnomaly);
                return Math.Atan2(Math.Sqrt(Eccentricity * Eccentricity - 1.0) * sinhH,
                                  Eccentricity - coshH);
            }

            case OrbitKind.Parabola:
            {
                double mu = Conditions.Mu;
                double p = SemiLatusRectum;
                // Barker's equation: D^3 + 3D = 6 (t - t_peri) sqrt(mu / p^3).
                double c = 6.0 * Math.Sqrt(mu / (p * p * p)) * (t + _timeOfPeriapsis);
                double d = SolveBarker(c);
                return 2.0 * Math.Atan(d);
            }

            default:
                return double.NaN;
        }
    }

    /// <summary>
    /// Time since periapsis for a true anomaly, in the principal range. For an
    /// ellipse this lies in (-T/2, T/2]; add one period for later revolutions.
    /// </summary>
    public double TimeSincePeriapsis(double theta)
    {
        double e = Eccentricity;
        double mu = Conditions.Mu;

        switch (Kind)
        {
            case OrbitKind.Ellipse:
            case OrbitKind.Circle:
            {
                double eccentricAnomaly = 2.0 * Math.Atan2(Math.Sqrt(Math.Max(0.0, 1.0 - e)) * Math.Sin(theta / 2.0),
                                                           Math.Sqrt(1.0 + e) * Math.Cos(theta / 2.0));
                double meanAnomaly = eccentricAnomaly - e * Math.Sin(eccentricAnomaly);
                return meanAnomaly / _meanMotion;
            }

            case OrbitKind.Hyperbola:
            {
                double eMinus1 = e - 1.0;
                double ePlus1 = e + 1.0;
                double hyperbolicAnomaly = 2.0 * Math.Atanh(Math.Sqrt(eMinus1 / ePlus1) * Math.Tan(theta / 2.0));
                double meanAnomaly = e * Math.Sinh(hyperbolicAnomaly) - hyperbolicAnomaly;
                return meanAnomaly / _meanMotion;
            }

            case OrbitKind.Parabola:
            {
                double p = SemiLatusRectum;
                double d = Math.Tan(theta / 2.0);
                return 0.5 * Math.Sqrt(p * p * p / mu) * (d + d * d * d / 3.0);
            }

            default:
                return double.NaN;
        }
    }

    /// <summary>
    /// Samples the conic for drawing, in perifocal coordinates. Bound orbits are
    /// closed and sampled uniformly in eccentric anomaly. Unbound orbits are
    /// clipped where the radius exceeds <paramref name="radiusLimit"/>.
    /// </summary>
    public IReadOnlyList<Vec2> BuildPathSamples(double? radiusLimit = null)
    {
        var points = new List<Vec2>(1600);
        if (!CanPropagate)
        {
            return points;
        }

        double e = Eccentricity;
        double p = SemiLatusRectum;

        if (Kind is OrbitKind.Ellipse or OrbitKind.Circle)
        {
            double a = SemiMajorAxis;
            double b = Math.Sqrt(a * p);
            const int count = 1440;
            for (int i = 0; i <= count; i++)
            {
                double E = 2.0 * Math.PI * i / count;
                points.Add(new Vec2(a * (Math.Cos(E) - e), b * Math.Sin(E)));
            }

            return points;
        }

        double limit = radiusLimit ?? SuggestedFrameRadius;
        if (!double.IsFinite(limit) || limit <= 0.0)
        {
            limit = SuggestedFrameRadius;
        }

        if (Kind == OrbitKind.Hyperbola)
        {
            double aAbs = Math.Abs(SemiMajorAxis);
            double coshMax = (1.0 + limit / aAbs) / e;
            double hMax = Math.Acosh(Math.Max(1.0, coshMax));
            const int count = 900;
            for (int i = 0; i <= count; i++)
            {
                double H = -hMax + 2.0 * hMax * i / count;
                double x = aAbs * (e - Math.Cosh(H));
                double y = aAbs * Math.Sqrt(e * e - 1.0) * Math.Sinh(H);
                points.Add(new Vec2(x, y));
            }

            return points;
        }

        // Parabola: r = p(1 + D^2)/2 with D = tan(theta/2).
        double dMax = Math.Sqrt(Math.Max(1e-9, 2.0 * limit / p - 1.0));
        const int parabolaCount = 900;
        for (int i = 0; i <= parabolaCount; i++)
        {
            double d = -dMax + 2.0 * dMax * i / parabolaCount;
            double x = p * (1.0 - d * d) / 2.0;
            double y = p * d;
            points.Add(new Vec2(x, y));
        }

        return points;
    }

    /// <summary>
    /// Samples a true-anomaly sector around the point mass, useful for the
    /// equal-scale periapsis view. Points are spaced uniformly in true anomaly
    /// and clipped just beyond <paramref name="radiusLimit"/>.
    /// </summary>
    public IReadOnlyList<Vec2> BuildSectorSamples(double radiusLimit, int count = 4000)
    {
        var points = new List<Vec2>(count + 1);
        if (!CanPropagate || !(radiusLimit > Periapsis))
        {
            return points;
        }

        double denominator = radiusLimit;
        double cosTheta = (SemiLatusRectum / denominator - 1.0) / Eccentricity;
        double thetaMax = Math.Acos(Math.Clamp(cosTheta, -1.0, 1.0));
        thetaMax = Math.Min(thetaMax * 1.02, Math.PI * 0.9995);
        double clip = radiusLimit * 1.25;

        for (int i = 0; i <= count; i++)
        {
            double theta = -thetaMax + 2.0 * thetaMax * i / count;
            double r = RadiusAtTrueAnomaly(theta);
            if (!double.IsFinite(r) || r > clip)
            {
                continue;
            }

            points.Add(new Vec2(r * Math.Cos(theta), r * Math.Sin(theta)));
        }

        return points;
    }

    /// <summary>Time from launch until the outward branch reaches the given radius.</summary>
    public double TimeToReachRadius(double radius)
    {
        if (!CanPropagate)
        {
            return double.NaN;
        }

        radius = Math.Max(radius, Conditions.Radius * 1.000001);
        double theta = Math.Acos(Math.Clamp((SemiLatusRectum / radius - 1.0) / Eccentricity, -1.0, 1.0));

        switch (Kind)
        {
            case OrbitKind.Ellipse:
            case OrbitKind.Circle:
            {
                // Outbound on the apoapsis side of periapsis.
                double time = TimeSincePeriapsis(theta);
                return time - _timeOfPeriapsis;
            }

            case OrbitKind.Hyperbola:
            case OrbitKind.Parabola:
            {
                double time = TimeSincePeriapsis(theta);
                return time - _timeOfPeriapsis;
            }

            default:
                return double.NaN;
        }
    }

    private double ComputeOutboundEndTime(double frameRadius)
    {
        if (IsBound)
        {
            return Period;
        }

        double t = TimeToReachRadius(frameRadius);
        if (!double.IsFinite(t) || t <= 0.0)
        {
            t = 10.0 * Conditions.Radius / Math.Max(1e-9, Conditions.Speed);
        }

        return t;
    }

    private static double WrapToPi(double angle)
    {
        double wrapped = angle - 2.0 * Math.PI * Math.Round(angle / (2.0 * Math.PI));
        if (wrapped <= -Math.PI)
        {
            wrapped += 2.0 * Math.PI;
        }

        return wrapped;
    }

    /// <summary>Solves E - e sin E = M for the eccentric anomaly with a robust bisection.</summary>
    private static double SolveEllipticKepler(double meanAnomaly, double e)
    {
        double lo = -Math.PI;
        double hi = Math.PI;
        for (int i = 0; i < 200; i++)
        {
            double mid = 0.5 * (lo + hi);
            double value = mid - e * Math.Sin(mid) - meanAnomaly;
            if (value > 0.0)
            {
                hi = mid;
            }
            else
            {
                lo = mid;
            }
        }

        return 0.5 * (lo + hi);
    }

    /// <summary>Solves e sinh H - H = M for the hyperbolic anomaly.</summary>
    private static double SolveHyperbolicKepler(double meanAnomaly, double e)
    {
        double h = Math.Asinh(meanAnomaly / e);
        for (int i = 0; i < 100; i++)
        {
            double f = e * Math.Sinh(h) - h - meanAnomaly;
            double fp = e * Math.Cosh(h) - 1.0;
            double step = f / fp;
            h -= step;
            if (Math.Abs(step) < 1e-14)
            {
                break;
            }
        }

        return h;
    }

    /// <summary>Solves D^3 + 3D = c (Barker's equation) with Cardano's formula.</summary>
    private static double SolveBarker(double c)
    {
        double half = c / 2.0;
        double root = Math.Sqrt(half * half + 1.0);
        return Math.Cbrt(half + root) + Math.Cbrt(half - root);
    }
}
