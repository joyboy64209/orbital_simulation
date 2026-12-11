namespace OrbitalCollapse.Core;

/// <summary>Classification of the exact inverse-square orbit.</summary>
public enum OrbitKind
{
    /// <summary>Bound ellipse with 0 &lt; e &lt; 1.</summary>
    Ellipse,

    /// <summary>Bound circle with e = 0.</summary>
    Circle,

    /// <summary>Marginal escape orbit with zero specific energy (e = 1).</summary>
    Parabola,

    /// <summary>Unbound flyby with positive specific energy (e &gt; 1).</summary>
    Hyperbola,

    /// <summary>Zero angular momentum: a radial fall. Propagation stops at the singularity.</summary>
    RadialFall
}
