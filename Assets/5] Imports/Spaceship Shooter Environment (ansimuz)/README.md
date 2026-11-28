# Spaceship Shooter Environment

- **Creator:** ansimuz
- **Source URL:** https://ansimuz.itch.io/spaceship-shooter-environment
- **License:** Creative Commons Zero v1.0 Universal (CC0 1.0)
- **In-Game Attribution:** Optional (CC0), appreciated: ansimuz
- **Accessed:** 2026-11-15

## Uni Assignment Reference (APA-style)
ansimuz. (n.d.). *Spaceship Shooter Environment* [2D game asset pack]. itch.io. Retrieved November 15, 2026, from https://ansimuz.itch.io/spaceship-shooter-environment

## Pack Contents & Visual/Functional Overview
- **Visual / Aesthetic:** Classic 16-bit SNES/Genesis-style vertical shoot-'em-up pixel art with scrolling Desert and River terrain backdrops, parallax clouds, and punchy arcade ship/enemy/explosion sprites — great for **scrolling level backgrounds (Past/Desert/River) or arcade BGM/SFX**.
- **Animation vs. Static:** **Animated sprite sheets** (`spritesheets/`: `ship.png`, `enemy-small.png`, `enemy-medium.png`, `enemy-big.png`, `explosion.png`, `laser-bolts.png`, `power-up.png`) + **static scrolling backgrounds** (`Desert/`, `River/`) + **loopable BGM audio** (`spaceship shooter music/`).
- **Components & Uses:**
  - `Spaceship-shooter-gamekit/Assets/spritesheets/`: Player ship, 3 enemy tiers, laser bolts, explosions, power-ups.
  - `Spaceship-shooter-gamekit/Assets/Desert/` & `River/`: Scrolling vertical terrain + cloud layers (plus `.psd` sources).
  - `spaceship shooter music/`: Arcade shmup music track in `.wav`, `.ogg`, and `.mp3`.
- **Bloat / Storage Note (~13.24 MB):** Most of the size is the uncompressed `.wav` (`~9 MB`), duplicate `.mp3`/`.ogg`, two `.psd` files, and two promo `.pdf`s (`public-license.pdf`, `looking-for-more.pdf`). Keeping just `.ogg` (or `.wav`) and PNGs trims ~80% of the size.
