# Validation notes

Run the console harness:

```bat
dotnet run --project tests\OrbitalCollapse.PhysicsCheck -c Release
```

It prints the computed case and asserts every value below. All checks pass.

## Paper reference case

Inputs: `R = 6.371e6 m`, `μ = 3.986e14 m³/s²`, `v₀ = 20 m/s`, `γ = 45°`.

| Quantity | Paper | Computed |
| --- | --- | --- |
| `g₀ = μ/R²` | 9.82024 m/s² | 9.8202396 m/s² |
| `vᵣ₀`, `vₜ₀` | 14.1421 m/s | 14.1421356 m/s |
| `ε` | −6.25645 × 10⁷ J/kg | −6.25645465 × 10⁷ J/kg |
| `h` | 9.00995 × 10⁷ m²/s | 9.00995461 × 10⁷ m²/s |
| `e` | 0.999996803 | 0.9999968033 |
| `a` | 3.18551 × 10⁶ m | 3.185510 × 10⁶ m |
| `p` | 20.3661 m | 20.3661019 m |
| `rₚ` | 10.1831 m | 10.1830672 m |
| `rₐ` | 6,371,010.1831 m | 6,371,010.183 m |
| `rₐ − R` | 10.1831 m | 10.1830998 m |
| `T` | 1,789.286 s (29.821 min) | 1,789.28581 s |
| `vₚ = h/rₚ` | 8.8480 × 10⁶ m/s | 8.847977 × 10⁶ m/s |
| local apex | 10.18305 m | 10.1830509 m |
| local range | 40.73220 m | 40.7322037 m |
| local apex − exact apoapsis | ≈ 48.8 µm | 48.8287 µm |

Differences are rounding-level only.

## Discrepancy with the task brief

The brief lists `e = 0.99996803`. The PDF gives `e = 0.999996803` in the
abstract, in Section VI.C and in Table II, and the stated formula
`e = sqrt(1 + 2εh²/μ²)` with the paper's own `ε` and `h` gives
**0.9999968033**. The brief therefore drops one `9`; the app uses the paper's
value and the value from its own calculation, which agree.

No equation inconsistency was found. Two points are worth noting:

* The paper's `rₚ = 10.1831 m` is correctly obtained from `p/(1+e)` rather than
  `a(1−e)`, because `1−e` loses precision. The app does the same.
* The paper's summary calls the exact apoapsis rise 10.18310 m and the local
  apex 10.18305 m; their difference is 48.8 µm, consistent with the reported
  figure.

## Additional checks in the harness

* Specific energy and specific angular momentum are conserved along the sampled
  orbit (worst relative error ≈ 5 × 10⁻¹¹).
* The position returns to the launch point after one period (exactly, to double
  precision).
* Time → true anomaly → time round trips to ~10⁻¹² relative for ellipse,
  hyperbola and parabola.
* The circular launch at the circular speed gives `e = 0` and `rₚ = a`.
* The escape-speed launch gives a parabola with `ε = 0`, `e = 1`, no finite
  apoapsis, and `rₚ = p/2`.
* A fast launch gives a hyperbola with `a < 0`, a finite animation span and path
  samples inside the frame radius.
* A vertical launch gives `h = 0`, `RadialFall`, no propagation and no local
  parabola.
* 400 random launches over wide ranges of `R`, `μ`, `v₀` and `γ` run without
  exceptions, and produce finite positions and finite local-arc values. This
  check led to a fix: positions are now evaluated from the eccentric anomaly
  instead of `p/(1+e cos θ)`, because a bound orbit with `e` rounded to 1 would
  otherwise overflow near apoapsis.
