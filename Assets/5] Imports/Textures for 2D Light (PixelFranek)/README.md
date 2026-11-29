# Textures for 2D Light (round gradients)

- **Creator:** PixelFranek
- **Source URL:** https://pixelfranek.itch.io/free-textures-of-light
- **License:** Free & commercial project use permitted; modifications allowed; no standalone redistribution or resale
- **In-Game Attribution:** Optional (not required), appreciated: PixelFranek
- **Accessed:** 2026-11-29

## Uni Assignment Reference (APA-style)
PixelFranek. (n.d.). *Textures for 2D Light (round gradients)* [2D game asset pack]. itch.io. Retrieved November 29, 2026, from https://pixelfranek.itch.io/free-textures-of-light

## Pack Contents & Visual/Functional Overview
- **Visual / Aesthetic:** Radial/round 2D light falloff gradients, rings, rays, and glow textures in both **white-on-transparent** (`Light_alpha/`) and **white-on-black** (`Ligt/`, suited for additive blending or URP 2D Light cookies/masks) — ideal for **muzzle flashes, engine/thruster glows, bullet/explosion lighting, pickups, and 2D URP Light cookies**.
- **Animation vs. Static:** **694 static light textures** (`.png`) per variant + **58 animated light textures** (`animation/` subfolders; `.png` sprite sheets in both variants, plus `.gif` previews and `.ase` Aseprite sources in `Ligt/`).
- **Components & Uses:**
  - `FREE Textures Of Light/Light_alpha/`: White & transparent PNGs across 7 resolutions (`32x32`, `64x64`, `128x128`, `160x160`, `256x256`, `288x288`, `512x512`), each with an `animation/` subfolder.
  - `FREE Textures Of Light/Ligt/`: Black & white PNGs across the same 7 resolutions, with `.png`, `.gif`, and `.ase` files in `animation/`.
- **Bloat / Storage Note (~64.6 MB):** Largest pack in Imports due to 7 resolution tiers × 2 variants plus `Ligt/*/animation/` source files (`58` `.ase` ≈ 12.0 MB and `58` `.gif` ≈ 6.4 MB). Deleting unused resolutions, `.ase`/`.gif` files, or whichever color variant (`Light_alpha/` vs `Ligt/`) isn't needed will significantly reduce size.
