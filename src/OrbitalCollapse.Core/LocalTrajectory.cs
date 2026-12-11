using System;
using System.Collections.Generic;

namespace OrbitalCollapse.Core;

/// <summary>
/// Short-range, constant-gravity launch approximation and its comparison with
/// the exact Keplerian trajectory near the launch point.
///
/// The local frame has x along the launch tangent (horizontal) and y along the
/// launch radius (up). The approximation is
///     y(x) = x tan(gamma) - g0 x^2 / (2 v0^2 cos^2(gamma)),
/// which is a Cartesian parabola. It is <b>not</b> the global orbit and not a
/// zero-energy Keplerian parabola.
/// </summary>
public sealed class LocalTrajectory
{
    private LocalTrajectory()
    {
    }

    public double Gravity { get; private init; }

    public double ApexParabola { get; private init; }

    public double RangeParabola { get; private init; }

    public double TimeToApex { get; private init; }

    public double FlightTime { get; private init; }

    /// <summary>Rise from launch radius to the exact apoapsis (NaN if unbound).</summary>
    public double ExactApexRise { get; private init; }

    /// <summary>Maximum sampled height of the exact trajectory inside the local window.</summary>
    public double ExactMaxHeight { get; private init; }

    /// <summary>Parabola minus exact height at the exact apex, in metres.</summary>
    public double ApexDifference { get; private init; }

    public double XMax { get; private init; }

    public IReadOnlyList<Vec2> ParabolaPoints { get; private init; } = Array.Empty<Vec2>();

    public IReadOnlyList<Vec2> ExactPoints { get; private init; } = Array.Empty<Vec2>();

    public double MaxAbsoluteDifference { get; private init; }

    public static LocalTrajectory? Create(OrbitSolution solution)
    {
        if (solution is null || !solution.CanPropagate || !solution.HasAngularMomentum)
        {
            return null;
        }

        LaunchConditions c = solution.Conditions;
        double g0 = c.SurfaceGravity;
        double vr = c.RadialSpeed;
        double vt = c.TangentialSpeed;
        double v0 = c.Speed;
        double gamma = c.AngleRad;
        double cos = Math.Cos(gamma);

        if (g0 <= 0.0 || v0 <= 0.0 || cos < 1e-12 || vt <= 0.0)
        {
            return null;
        }

        double apex = vr * vr / (2.0 * g0);
        double range = 2.0 * vr * vt / g0;
        double timeToApex = vr / g0;

        double xMax = Math.Max(Math.Max(1.05 * range, 6.0 * apex), 1.0);
        double exactApex = solution.IsBound ? solution.Apoapsis - c.Radius : double.NaN;
        double apexDifference = solution.IsBound ? exactApex - apex : double.NaN;

        const int sampleCount = 181;
        var parabola = new List<Vec2>(sampleCount);
        var exact = new List<Vec2>(sampleCount);
        double maxAbsDifference = 0.0;
        double exactMaxHeight = double.NegativeInfinity;

        double tangentSpeed = Math.Max(vt, 1e-9);
        double tGuess = xMax / tangentSpeed;
        double tLimit = Math.Max(1e-6, tGuess);
        int expansions = 0;
        while (solution.TangentOffset(tLimit) < xMax && expansions < 40)
        {
            tLimit *= 1.25;
            expansions++;
        }

        double tLow = 0.0;
        double tHigh = tLimit;

        for (int i = 0; i < sampleCount; i++)
        {
            double x = xMax * i / (sampleCount - 1);
            double yParabola = x * Math.Tan(gamma) - g0 * x * x / (2.0 * v0 * v0 * cos * cos);
            parabola.Add(new Vec2(x, yParabola));

            double targetX = x;
            double lo = tLow;
            double hi = tHigh;
            double yExact = double.NaN;

            if (targetX <= 1e-12)
            {
                yExact = 0.0;
            }
            else
            {
                // tangent offset grows monotonically over the short local flight
                for (int iteration = 0; iteration < 80; iteration++)
                {
                    double mid = 0.5 * (lo + hi);
                    if (solution.TangentOffset(mid) < targetX)
                    {
                        lo = mid;
                    }
                    else
                    {
                        hi = mid;
                    }
                }

                double tX = 0.5 * (lo + hi);
                yExact = solution.AltitudeAboveTangentPlane(tX);
                tLow = lo;
            }

            exact.Add(new Vec2(x, yExact));
            exactMaxHeight = Math.Max(exactMaxHeight, yExact);
            maxAbsDifference = Math.Max(maxAbsDifference, Math.Abs(yExact - yParabola));
        }

        return new LocalTrajectory
        {
            Gravity = g0,
            ApexParabola = apex,
            RangeParabola = range,
            TimeToApex = timeToApex,
            FlightTime = 2.0 * timeToApex,
            ExactApexRise = exactApex,
            ExactMaxHeight = exactMaxHeight,
            ApexDifference = apexDifference,
            XMax = xMax,
            ParabolaPoints = parabola,
            ExactPoints = exact,
            MaxAbsoluteDifference = maxAbsDifference
        };
    }
}
