using System;

namespace OrbitalCollapse.Core;

/// <summary>
/// Initial conditions for a projectile launched from the surface of a spherical
/// Earth that has collapsed instantaneously to a point mass. All values are SI.
/// </summary>
public sealed class LaunchConditions
{
    public const double GravitationalConstant = 6.67430e-11;

    public LaunchConditions(double radius, double mu, double speed, double angleDeg)
    {
        if (!(radius > 0.0) || double.IsInfinity(radius) || double.IsNaN(radius))
            throw new ArgumentOutOfRangeException(nameof(radius), "Launch radius must be a positive finite number.");
        if (!(mu > 0.0) || double.IsInfinity(mu) || double.IsNaN(mu))
            throw new ArgumentOutOfRangeException(nameof(mu), "Gravitational parameter must be a positive finite number.");
        if (!(speed >= 0.0) || double.IsInfinity(speed) || double.IsNaN(speed))
            throw new ArgumentOutOfRangeException(nameof(speed), "Launch speed must be zero or positive.");
        if (double.IsNaN(angleDeg) || angleDeg < 0.0 || angleDeg > 90.0)
            throw new ArgumentOutOfRangeException(nameof(angleDeg), "Launch angle must be between 0 and 90 degrees.");

        Radius = radius;
        Mu = mu;
        Speed = speed;
        AngleDeg = angleDeg;
    }

    /// <summary>Launch radius R, measured from the centre.</summary>
    public double Radius { get; }

    /// <summary>Gravitational parameter mu = G M.</summary>
    public double Mu { get; }

    /// <summary>Launch speed v0.</summary>
    public double Speed { get; }

    /// <summary>Launch angle above the local horizontal, in degrees.</summary>
    public double AngleDeg { get; }

    public double AngleRad => AngleDeg * Math.PI / 180.0;

    /// <summary>Local surface gravity g0 = mu / R^2.</summary>
    public double SurfaceGravity => Mu / (Radius * Radius);

    /// <summary>Initial outward radial speed.</summary>
    public double RadialSpeed => Speed * Math.Sin(AngleRad);

    /// <summary>Initial tangential speed.</summary>
    public double TangentialSpeed => Speed * Math.Cos(AngleRad);

    /// <summary>Circular speed at the launch radius.</summary>
    public double CircularSpeed => Math.Sqrt(Mu / Radius);

    /// <summary>Escape speed at the launch radius.</summary>
    public double EscapeSpeed => Math.Sqrt(2.0 * Mu / Radius);

    /// <summary>Earth mass implied by the gravitational parameter.</summary>
    public double Mass => Mu / GravitationalConstant;

    /// <summary>The paper's reference case: R = 6371 km, mu = 3.986e14, v0 = 20 m/s, gamma = 45 deg.</summary>
    public static LaunchConditions PaperReference => new(6.371e6, 3.986e14, 20.0, 45.0);
}
