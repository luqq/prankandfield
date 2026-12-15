# Prank & Field

A vector-graphics tribute to Konami's **Track & Field** (*Hyper Olympic*, 1983): the six events, the
mustachioed athletes, the red-framed scoreboard, the packed grandstand, independently scrolling lanes,
the QUALIFY standards, the three-slot WORLD RECORD board with initials, the bird and the mole easter eggs,
and short original chiptune jingles **sung by a robotic voice**. The title screen also offers a
**Hyper Spoofs** mode (a tribute to the 1984 sequel, *Hyper Sports*): swimming, skeet shooting, long horse, archery, triple jump and
weightlifting, played with the same engine, athletes, scoreboard and record board.

Everything is .NET 10. The game logic, the vector engine and the audio definitions are separate
projects; the same Razor component runs in a browser (Blazor WebAssembly) and in a desktop window
(Blazor Hybrid on the native WebView via Photino).

## Solution layout (`PrankAndField.slnx`)

| Project | Role |
|---|---|
| `src/PrankAndField.Core` | Game logic only: events, running/ballistics model, rules and qualifying table, scoring, world records (JSON persistence), the credit state machine and the localizer. No rendering, no audio playback. |
| `src/PrankAndField.Engine` | Vector rendering engine: a retained `DrawList` encoded as a flat `double[]` (rects, polygons, circles, ellipses, lines, polylines, text, clips), a 5x7 pixel-style vector font (Latin + Spanish/Valencian accents, Japanese falls back to backend text), the athlete sprite (poses, run cycle, mustache), the animated stadium, HUD, all screens and the visual-only particle effects (`Fx`). Flat 1983 colours only: no gradients, glows or translucent shadows. Backend-agnostic. |
| `src/PrankAndField.Audio` | Songs (notes + syllables), sound ids, voice lines and the cue mapping. Serialized to the JavaScript synthesizer. |
| `src/PrankAndField.Net` | Online play: deterministic lockstep session (input delay, checksum exchange), wire messages and the transport abstraction, plus an in-memory link for local play and tests. |
| `src/PrankAndField.Net.Client` | SignalR client of the relay: creates or joins a room and exposes the match as an `IGameTransport`. |
| `src/PrankAndField.Server` | Relay server (ASP.NET Core + SignalR): private rooms by code, forwards inputs and checksums. Docker image for amd64/arm64; see its README. |
| `src/PrankAndField.UI` | Shared Razor Class Library: the `GameCanvas` component, `GameHost` (composes the three layers) and `prankandfield.js` (canvas backend, Web Audio synth with formant "robot singing", speech announcer, keyboard/gamepad/touch input, persistence). |
| `src/PrankAndField.Web` | Blazor WebAssembly host (uses `[JSExport]` for a JSON-free frame bridge). |
| `src/PrankAndField.Desktop` | Desktop host (PhotinoX.Blazor, Blazor Hybrid). |
| `tests/*` | xUnit suites for Core (physics, every event, full-game runs with a scripted bot, localization completeness), Engine (draw list encoding, font coverage, every screen of a whole game in every language), Audio (songs, cue map, catalog JSON, host frame), Net (two bots playing a credit over a laggy link, input delay, stalls, desync detection) and Server (rooms, CORS, two peers in lockstep through the real hub). |

Dependency direction: `Core ← Engine`, `Core ← Audio`, `Core ← Net ← Net.Client`, `Server` (standalone), `Core/Engine/Audio ← UI ← Web/Desktop`. Core never references the others.

## Running

Requires the .NET 10 SDK (pinned by `global.json`). The `wasm-tools` workload is recommended for the web host.

```bash
dotnet run --project src/PrankAndField.Web
```

Then open <http://localhost:5173>.

```bash
dotnet run --project src/PrankAndField.Desktop
```

Tests:

```bash
dotnet test PrankAndField.slnx
```

## Publishing to GitHub Pages

`.github/workflows/pages.yml` runs the tests, publishes the WebAssembly host and deploys it to GitHub Pages on
every push to `main` (or manually from the Actions tab). Enable it once in the repository settings:
*Settings → Pages → Build and deployment → Source: GitHub Actions*. The workflow rewrites `<base href>` to the
repository path, adds `.nojekyll` so the `_framework` folder is served, and copies `index.html` to `404.html`.

## Online play

The **ONLINE** button in the toolbar opens a room on the relay server (`src/PrankAndField.Server`) and shows a
five-letter code and an invite link (`?sala=CODE`); the other player types the code or opens the link. Whoever
creates the room picks the game, **Prank & Field** or **Hyper Spoofs** (the panel proposes the one highlighted on
the title menu), and the guest plays that one. Each browser is one player (both local control sets move your
athlete) and both run the same simulation in lockstep. Online matches use their own record board and never
touch the local one.

The button only appears when the web host knows the relay: set `RelayUrl` in
`src/PrankAndField.Web/wwwroot/appsettings.json` (for example `https://paf.example.com/hub`), or add
`?relay=<hub url>` to the page URL. To try it locally:

```bash
dotnet run --project src/PrankAndField.Server --urls http://localhost:5000
dotnet run --project src/PrankAndField.Web
# open http://localhost:5173/?relay=http://localhost:5000/hub in two browsers
```

## Controls

| Action | Player 1 | Player 2 | Gamepad |
|---|---|---|---|
| RUN 1 / RUN 2 (alternate them!) | `Z` / `X` | `←` / `→` (or `N` / `M`) | A / B |
| JUMP / THROW | `Space` | `↑` (or right Shift) | X / Y |
| START | `Enter` or `1` | `2` | Start |
| Menu up / down | `↑` / `↓` | | D-pad |

Touch buttons appear on coarse-pointer devices: START and JUMP / THROW on the left, and the two RUN buttons side by
side on the right so one thumb can alternate them. On the title screen `↑`/`↓` (or the run buttons) walk the four
entries of the menu: **Prank & Field** or **Hyper Spoofs**, each for 1 or 2 players. START (or player 2's START,
which always picks 2 players) begins the credit in the highlighted mode; the record ticker at the bottom shows
the records of that mode.

The **CRT** button in the toolbar adds scanlines over the canvas; the choice is remembered in
the browser (`localStorage` key `paf.crt`). It is purely cosmetic and costs nothing in the simulation.

### Events (round-1 standards match the arcade)

| Event | Technique | Qualify |
|---|---|---|
| 100 m dash | Alternate RUN after the gun. Pressing before it is a flying start; the third one loses the heat. | 16.00 s |
| Long jump | Run, press JUMP before the board, hold to raise the angle (about 42-45 degrees is best). Past the board = FOUL. Take off within 3 cm of the board and a mole pays 1000. | 6.00 m |
| Javelin | Run, press THROW before the line and keep it held: the thrower plants his feet and a dial climbs from 20 to 70 degrees at 75 degrees per second (45 comes a third of a second after the plant). Let go at 45 for the longest throw: five degrees off still gives 96 % of it, ten degrees 86 %, and either end of the dial about a third. If the dial reaches 70 the javelin leaves by itself, so holding too long costs distance but never the try. The run-up weighs a lot: a steady 7.5-8 taps a second clears 60 m when released near 45, and every later round needs about one more tap a second. The mark is measured from the line and fixed at the release. Past the line = FOUL. A fast run-up held to the top hits the bird. | 60.00 m |
| 110 m hurdles | Run and press JUMP just before each hurdle. RUN does nothing while you are in the air and a jump costs a little speed (300 cm/s at take-off, 200 back on landing, as in the arcade), so build the pace on the ground between hurdles, where every press is worth more than in the dash. Clipping a hurdle (jumping a touch too early or too late) costs 300 cm/s; running into one drops you to 200 and a stumble. | 14.50 s |
| Hammer | As in the 1983 arcade ("press RUN and release, press THROW at proper position, hold to determine angle of throw"). Press RUN once: the spin accelerates by itself and every turn adds distance (five turns reach the first standard, seven the last; ten make you dizzy). Press THROW while the ball is red, pointing into the sector: that press fixes the direction. Keep it held and the angle climbs from 0 at 90 degrees per second; let go at 45 for the longest throw (ten degrees off still gives 94 %, a bare tap throws flat and short, and at 80 the hammer leaves by itself). The hammer flies where it was pointing: outside the sector lines it lands FOUL, and a press with the ball behind you is a foul on the spot. | 73.00 m |
| High jump | As in the 1983 arcade ("push RUN and release, hit JUMP at proper position, change angle of jump by using JUMP button as often as you like"). Press RUN once and the athlete runs up by himself at a fixed speed. JUMP takes him off straight up with the angle meter at 90; while JUMP is held, at any moment of the flight, the meter counts down a degree per frame (to 20 at most) and the jump goes forwards instead of upwards. Tapping RUN in the air adds speed, and with it height (up to eight presses). The simple way: press JUMP inside the zone painted before the bar and keep it held. The expert way: take off nearer the bar and spend less angle, which goes higher, but too near and you come down on it. The bar rises 4 cm after every clearance and stays after a miss; running into the uprights is a miss too. Clear only on the third try after two misses for the mole. | 2.30 m |

### Hyper Spoofs events (same engine, one round = the seven in this order)

| Event | Technique | Qualify |
|---|---|---|
| 100 m freestyle | Alternate RUN to stroke (the computer swims the other lane). Every few seconds **BREATHE!** pops up over your swimmer: press JUMP while it shows for a boost. Miss it and you swallow water and lose your rhythm; breathing with no prompt wastes a stroke. | 32.00 s |
| Skeet shooting | 20 clays fly out of the two houses and cross the two fixed sights. RUN 1 fires the left gun, RUN 2 the right one (JUMP fires whichever sight has a clay in it). Doubles from the 11th clay; every 7th clay is golden (1000) and every 5 hits in a row pay 500. The mark is the number of hits. | 14 hits |
| Long horse | Press RUN once and the vaulter runs by himself at a fixed speed, as in the 1984 arcade (tapping adds nothing). Press JUMP just before the springboard (the board is 2.2 m long and its far half is best; past it is a foul), press again while you are in the handstand on the horse to push off, alternate RUN in the air for twists (half a twist per press, up to four; a half twist left over is a messy landing) and press JUMP just before touching down to stick it. Judges score out of 10. | 8.50 pts |
| Archery | The target bobs up and down 10 m away. Hold THROW to raise the bow (the angle box counts up), release to shoot; the wind (top left) lifts or drops the arrow. Six arrows, 10 points for the gold; three golds in a row pay a bonus. Three rounds of six arrows; the best round is your mark. | 30 pts |
| Triple jump | Run and press JUMP before the board for the hop; hold to set the angle like the long jump. Each time your feet touch down, **PRESS!** shows for a moment: press again (and hold for the angle) for the step and the jump. A late press is a flat, slow bounce. As in the arcade the phases want rising angles (the hop is longest near 35°, the step near 41°, the jump at 45°), and there is a hidden 3000-point visitor. The mark is measured from the board; past the board or short of the pit is a FOUL. | 12.00 m |
| Weightlifting | First choose the weight: every RUN press loads 5 kg more (no way back) and JUMP confirms. Alternate RUN to clean the bar to your chest within five seconds, press JUMP when the lifter flashes and **PRESS!** shows, then keep hammering RUN: the bar goes overhead and must stay there until the three judges' lights have come on one by one. Ease off and it drops. A good lift adds 5 kg for your next try; heavier bars need faster hands. There is a hidden 1000-point bonus when the bar lands. | 150 kg |
| Pole vault | Press RUN once and the vaulter runs by himself at a fixed speed, carrying the pole (tapping adds nothing). Near the silver box before the uprights press and **hold** JUMP: the tip comes down while you hold it, and where it meets the ground decides the power (the centre of the box is best; outside the box, or running past it, is a FOUL). Keep holding while the pole bends and stands up, and let go when the angle box reads 90 degrees: earlier or later loses height, far too late you come back down with the pole. While still rising, tap RUN for a few extra centimetres. Three tries; the bar rises 5 cm after every clearance and stays after a miss. A tip dead in the centre of the box and a clean vault bring the mole: 1000, doubling for every perfect vault in a row. | 5.65 m |

Later rounds raise the standards (`Rules.cs`). Every 100,000 points earns an extra chance. World records are
credited to the three-letter name you enter at the start of the credit; the game never asks for initials again.
The record board has one row per event of both modes; boards saved before Hyper Spoofs existed load fine and
keep the Hyper Spoofs defaults.

## Project notes

Architecture of the online mode, deployment (Pages, relay image, server VM), decisions and open items are
documented in Spanish under [`docs/`](docs/README.md). Agents start at [`AGENTS.md`](AGENTS.md).

## Localization

English is the reference; Spanish (es-ES), Valencian (ca-ES-valencia) and Japanese (ja) are included as
embedded JSON in `src/PrankAndField.Core/Localization/Resources`. A test fails if any culture misses a key.
The announcer uses the browser speech voice of the selected language; the sung lyrics stay in English (they are
nonsense syllables for the formant synth anyway).

## Audio

No samples are shipped. `prankandfield.js` synthesizes everything with Web Audio: square/triangle chip voices,
a sawtooth lead run through three formant band-pass filters (one vowel per syllable) for the robotic singing,
procedural effects (gun, crowd, hurdle, bar, bird, mole...), a flight tone whose pitch rises and falls with the
height of the athlete or implement, and `speechSynthesis` for the announcer (a female voice of the selected
language when the system has one; marks and times are read aloud after every attempt). The melodies are
original compositions written for this tribute, not transcriptions of the arcade music.

## Hidden practice menu

Enter the Konami code on the title screen (up, up, down, down, left, right, left, right, B, A; B is RUN 2 and
A is RUN 1 or JUMP): pick any event with up/down, the round with left/right (the standards update live), and
start it with JUMP. `Esc` (or Back) goes back. The menu lists the events of the mode highlighted on the title
(Prank & Field or Hyper Spoofs) and keeps its player count. Handy to test a single event without playing the
whole round. Using it locks online play until the page is reloaded.

## Hidden developer menu

Not shown anywhere in the interface, and reachable on a phone: **tap the yellow `PRANK & FIELD` name in the
top bar seven times within three seconds** (clicks work too). The same gesture, or CLOSE, hides it again. It offers:

- **Jump to any event** of both games, at the chosen round (1-4) and for 1 or 2 players, without the keyboard
  the Konami code needs. Like the practice menu, it locks online play until the page is reloaded, and it is
  disabled during an online match.
- **LIVE STATE**: keeps the `paf.state()` snapshot on screen, in the top-left corner of the game, while playing.
- **RESET RECORDS**: puts the local record board back to its defaults.
- A diagnostics line: build id, frame rate, bridge kind, Web Audio state, number of speech voices the browser
  reports (0 means the announcer cannot speak) and viewport size.

## Debug / practice helpers

From the browser console:

```js
await paf.state()                 // simulation snapshot
paf.jumpTo("hammer", 2)           // practice an event at a given round
paf.jumpTo("archery", 1, 2)       // Hyper Spoofs events: swimming, skeet, longhorse, archery, triplejump, weightlifting, polevault
paf.setLanguage("ca-ES-valencia")
```

## Fidelity notes and sources

Layout, palette, standards and tricks were taken from the arcade attract screens and from:
[Wikipedia](https://en.wikipedia.org/wiki/Track_%26_Field_(video_game)),
[StrategyWiki](https://strategywiki.org/wiki/Track_%26_Field),
[Museum of the Game](https://arcade-museum.com/Videogame/track-field) and the
[TASVideos submission](https://tasvideos.org/5673S) (speed in cm/s, 1442 cm/s human maximum, hurdle penalties).
Default world records are the real 1983 records, with the EEE/FFF/GGG placeholder initials of the original.
The Hyper Spoofs events follow the 1984 sequel, *Hyper Sports* ([Wikipedia](https://en.wikipedia.org/wiki/Hyper_Sports)): two
fixed sights in the skeet, the breathing prompt in the pool, the push and the twists on the long horse, the
bobbing archery target with wind, and the PRESS! prompt of the clean and jerk; their standards and records
were tuned for this engine rather than copied from the arcade.
