# Gravitational Collapse — Projectile Orbit Explorer

A native Windows desktop app (C# / .NET 8 / WPF) that simulates the idealized
Newtonian thought experiment from *Newtonian Orbital Dynamics Following an
Idealized Spherically Symmetric Collapse of the Earth* (D. Meki, 2026):

> A projectile is launched from Earth's surface at the instant the Earth's mass
> collapses, instantaneously and spherically, into a point mass at the centre.
> The projectile's position and velocity are continuous through the collapse.
> Afterward it moves under the exact inverse-square field of a fixed point mass.

The app keeps two **different models** visibly separate:

1. **The exact global Keplerian orbit** — inverse-square gravity, conic sections,
   energy and angular momentum, periapsis and apoapsis, period.
2. **The local short-range projectile parabola** — constant gravity `g₀` in the
   launch tangent plane, valid only over a few tens of metres.

The local parabola is **not** a zero-energy Keplerian parabola. The app labels
both models and never presents one as the other.

---

## Requirements

* Windows 10 or 11 (the app uses WPF).
* [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) to build.
* .NET 8 Desktop Runtime to run a framework-dependent build.

## Build and run

From the repository root (PowerShell or Command Prompt):

```bat
dotnet build OrbitalCollapse.sln -c Release
dotnet run --project src\OrbitalCollapse.App\OrbitalCollapse.App.csproj -c Release
```

Self-contained single-folder build (no .NET install needed on the target PC):

```bat
dotnet publish src\OrbitalCollapse.App\OrbitalCollapse.App.csproj -c Release -r win-x64 --self-contained true -o publish
publish\GravityCollapseSimulator.exe
```

The app opens with the paper's reference scenario already loaded and running.

A framework-dependent Windows build is also included in `publish/`:

```bat
publish\GravityCollapseSimulator.exe
```

It needs the .NET 8 Desktop Runtime on the PC. If the runtime is missing, use
one of the build commands above.

## Using the app

| Control | Effect |
| --- | --- |
| `R`, `μ`, `v₀`, `γ` | Editable launch conditions in SI units. `R` is measured from the centre. Values update the whole model when the field is valid. |
| **Reset to paper scenario** | Restores `R = 6.371e6 m`, `μ = 3.986e14 m³/s²`, `v₀ = 20 m/s`, `γ = 45°`. |
| **Pause / Resume** | Freezes or continues the animation. Space also toggles it. |
| **Reset** | Sets the simulation time back to the launch instant. `R` also does this. |
| **Simulation speed** | 0.25× to 10×; 1× plays one full orbit (or one escape pass) in 60 s of real time. |
| **Periapsis zoom** | Logarithmic zoom from 20 m to 3,000 km around the point mass, at equal horizontal and vertical scale. |
| Global / local plots | The global orbit is a schematic when the ellipse is very thin: the vertical (tangential) axis is stretched and the factor is printed on the plot. The local view uses true metres on both axes. |

### Reading the plots

* **Global orbit** — the exact conic. Marked: the point mass, launch point,
  periapsis, apoapsis, direction-of-motion arrows and the live projectile with a
  velocity arrow. For the paper's orbit the ellipse is about 12.7 Mm long and
  only 16 km wide, so the minor axis is exaggerated (×142 by default) — this is
  stated on the figure and it is *not* a to-scale drawing. The live HUD gives
  `t`, `r` and `|v|`.
* **Periapsis zoom** — the same exact orbit near the point mass, drawn with equal
  scales, so the small periapsis is seen without distortion.
* **Local launch view** — the exact path and the constant-gravity parabola in the
  launch tangent-plane frame. At plot scale the two curves coincide; a magenta
  trace magnifies their vertical difference by a labelled factor, and the true
  maximum separation is printed in micrometres.
* **Orbit report** — classification (circle / ellipse / parabola / hyperbola /
  radial fall), ε, h, e, a, p, periapsis and apoapsis radii **from the centre**,
  their altitudes **above the launch radius**, period, `g₀`, velocity components,
  escape speed, periapsis speed, and the local parabola's apex, range and time to
  apex.

## Numerical method

* All calculations use `double` precision.
* The exact path is generated from the orbital elements, not integrated. The
  animator evaluates the conic at the requested time:
  * ellipse/circle: Kepler's equation `E − e sin E = M`, solved by bisection;
  * hyperbola: `e sinh H − H = M`, solved by Newton iteration;
  * parabola: Barker's equation, solved in closed form.
  Positions and velocities therefore stay on the exact orbit for every frame.
* The local exact curve is obtained by solving the exact Keplerian time for each
  horizontal sample; the parabola comes from the closed-form constant-gravity
  expression.
* **Adaptive time step:** the animator subdivides a frame's time step so the
  projectile never jumps more than 0.6 % of the launch radius or 0.05 rad per
  drawn frame. Near periapsis this produces an automatic slow-motion; the live
  panel reports it. The simulated clock and position stay consistent.
* **Zero angular momentum:** if `h = 0` (purely radial launch), the model has no
  finite periapsis and no valid propagation through the point singularity. The
  app says so, draws the radial fall schematically, and stops the animation
  instead of producing invalid numbers.
* Unbound orbits (parabola, hyperbola) are drawn out to a finite view radius, and
  the animation stops when the projectile leaves that region. Circular and
  highly eccentric bound orbits, zero speed, and invalid input are all handled
  without exceptions.

## Reference case and validation

The default preset matches the paper. A console harness checks the values:

```bat
dotnet run --project tests\OrbitalCollapse.PhysicsCheck -c Release
```

It prints the computed quantities and runs assertions for the paper's numbers,
energy/angular-momentum conservation along the animated orbit, period closure,
time/anomaly round trips, and the circle, parabola, hyperbola and radial cases.
All checks pass, including 400 random launches with no exceptions or invalid
values. See [docs/validation.md](docs/validation.md) for the table and for one
discrepancy between the task brief and the PDF.

## Scientific scope and limitations

* The collapse is an **idealized thought experiment**: instantaneous, perfectly
  spherical, mass-conserving, with no rotation, atmosphere, drag, Moon, Sun, mass
  ejection or other perturbation.
* Outside the original Earth radius the shell theorem makes the field identical
  before and after the collapse, so the projectile follows
  `a = −μ r/|r|³`.
* The default Newtonian result has a periapsis of about 10.18 m and a periapsis
  speed of about 8.85 × 10⁶ m/s (≈ 2.95 % of `c`). This is a property of the
  point-mass idealization, not a realistic prediction of an Earth collapse.
  Relativistic corrections and tidal disruption are outside this model; the app
  notes this in the interface.
* WPF is Windows-only. The solution can be *compiled* on Linux with
  `-p:EnableWindowsTargeting=true` (already set in the project), but the app must
  be launched on Windows.

## Repository layout

```
OrbitalCollapse.sln
src/OrbitalCollapse.Core/        pure C# physics: conics, Kepler propagation, local parabola
src/OrbitalCollapse.App/         WPF application (custom-drawn plots, no chart library)
tests/OrbitalCollapse.PhysicsCheck/  console validation harness
docs/validation.md               numbers and notes
```
