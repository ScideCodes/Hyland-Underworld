# Hyland Underworld — UI style guide

Mood: night-time crime noir. Case files, evidence boards, police tape, sodium streetlights. Gritty, not cartoonish.

## Palette
| Role | Hex |
|---|---|
| Background (near-black charcoal) | #0E0F11 |
| Panel (dark slate, 92% opacity) | #16181C |
| Panel edge / dividers | #2A2D33 |
| Primary accent (blood red) | #B3261E |
| Accent hover (brighter red) | #D93A2F |
| Secondary accent (police-tape amber) | #E8B923 |
| Text primary (paper off-white) | #E9E4D8 |
| Text muted | #8C8A84 |
| Good / money | #6FAF5A |

## Type
- Titles: the heaviest/most condensed TMP font the game ships (grep loaded TMP_FontAsset names at runtime and log them; prefer a bold condensed or stencil-like one). All caps, wide letter spacing (+8–12).
- Body: game's default TMP font, sentence case.
- Never more than 2 fonts.

## Components
- Buttons: flat, no rounded corners. Idle: transparent with muted text + 2px left bar in #2A2D33. Hover: text #E9E4D8, left bar #B3261E, background #B3261E at 12% opacity. Pressed: background #B3261E 30%.
- Panels: #16181C at 92%, 1px border #2A2D33, a 3px top stripe in #B3261E. Panel titles in caps with a small amber "CASE FILE"-style tag on the left.
- Dividers: 1px #2A2D33.
- Overlays: subtle vignette (black, 60% at edges) and optional film grain.

## Main menu layout (full redesign)
- Left column (~32% width): dark gradient panel from #0E0F11 (opaque, left) to transparent (right) over the 3D scene.
  - Top: "HYLAND UNDERWORLD" big title, under it small "a Schedule I story" in muted text, then a thin red rule.
  - Menu list: Continue, New Game, Story, Settings, Credits, Quit — all original actions kept, restyled as described.
  - Bottom: version line "Schedule I v0.4.7f12 · Hyland Underworld 0.x" muted, small.
- Right: keep the game's 3D scene but colour-grade it: darker, cold blue shadows, red rim light if a Light can be added cheaply; strong vignette.
- Story panel: styled as a police case file: amber tag "CASE FILE #<save slot>", subject name, Act + title, Case File meter (bar 0–100, red fill), choices list.
- Original sub-panels (Continue save list, New Game, Settings, Credits, quit confirm) restyled with the same panel/button rules.

## In-game UI (later phases)
1. Pause menu + quit/confirm dialogs — same as main menu style.
2. Loading screen — dark background, title, rotating "intel" tip lines from the story.
3. Phone theme — dark wallpaper, red accent; Vince's conversation styled the same as others.
4. HUD accents — quest tracker title colour → amber, our quest icons.
Each phase must keep every original function working.
