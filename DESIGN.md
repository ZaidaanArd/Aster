# Aster (Glassmorphism) — Design Spec

> **Style: Glassmorphism.** The island is frosted glass floating 10px below the top edge of the screen, over a colorful wallpaper. Sections 1–6 below describe the layout and behavior; **the Glass section overrides the color/surface values in the tokens.**

## Glass (overrides)
- **Island surface:**
  - `background: linear-gradient(160deg, rgba(255,255,255,.16) 0%, rgba(255,255,255,.05) 45%, rgba(20,16,32,.25) 100%)`
  - `backdrop-filter: blur(40px) saturate(180%)`
  - `border: 1px solid rgba(255,255,255,.20)`
  - `box-shadow: inset 0 1px 0 rgba(255,255,255,.35), inset 0 -1px 0 rgba(255,255,255,.06), inset 0 0 40px rgba(255,255,255,.04), 0 30px 70px -20px rgba(10,0,30,.55)`
- **Radius:** floating, so all corners are rounded — expanded 36px, compact 19px (full pill). Position: `top: 10px`.
- **Specular highlight:** a soft white radial-gradient ellipse (`rgba(255,255,255,.18)`) in the top-left corner, rotated -8deg, opacity .6.
- **Inner cards (lyrics, files, mirror):** `bg white/8%` + `ring 1px white/18%` + `inset 0 1px 0 white/25%` + `backdrop-blur(24px)`.
- **Dock segmented control:** container `white/8%` + ring `white/15%`; active indicator `white/25%` + `inset 0 1px 0 white/40%` + small drop shadow.
- **Text contrast (raised for the glass):** secondary text white/75%, muted white/65–70%, inactive lyrics 45% (previous) / 62% (upcoming), unplayed waveform bars white/30%.
- **Hover:** `white/10–14%`.
- **Wallpaper (required so the glass is visible):** background `#140C2A` + 5 blurred blobs (`blur 90px`, opacity .8): pink `#FF5FA2`, violet `#7B5CFF`, cyan `#2FC8FF`, orange `#FFB04A`, magenta `#FF7AD9`, sized 380–520px, slowly floating (18s ease-in-out, staggered delays). Add a 48px white grid on top at opacity .06.
- The camera dot becomes `black/60%` with a `white/20%` ring.

Desktop "Aster" for a laptop, anchored to the top-center of the screen (directly under the notch/camera). Dark, minimal, with a soft glow taken from the album-art color. Two states: **compact** (pill) and **expanded** (panel).

---

## 1. Design Tokens

### Colors
| Token | Value | Usage |
|---|---|---|
| `bg-island` | `#000000` | Island background |
| `bg-surface` | `rgba(255,255,255,0.035)` | Cards (lyrics, files) |
| `border-subtle` | `rgba(255,255,255,0.06–0.07)` | 1px ring around island & cards |
| `text-primary` | `#FFFFFF` | Title, active lyric |
| `text-secondary` | `rgba(255,255,255,0.50)` | Artist |
| `text-muted` | `rgba(255,255,255,0.40)` | Labels, time, inactive icons |
| `accent` | `#F6A6C8` (pink, sampled from album art — make dynamic if possible) | Play button, waveform, equalizer, lyric dot, like |
| `water` | `#7CC4FF` | Water tracker |
| `battery` | `#5CE08A` | Battery fill, Spotify dot |
| `focus` | `#FFB86B` | Timer ring & button |

### Typography
- **Sans (UI):** Geist 300–700
- **Mono (data/labels):** Geist Mono 400/500 — date, time, battery, counters, section labels (UPPERCASE, `letter-spacing: 0.18–0.2em`, 10–11px)
- **Serif (display):** Instrument Serif *italic* — song title (38px, line-height 1), panel titles (30px)

### Radius
- Island expanded: `0 0 36px 36px` (flat top, attached to the screen edge)
- Island compact: `0 0 20px 20px`
- Cards: `22px` · Album art: `18px` · Buttons/pills: `9999px`

### Shadow
- Island: `0 30px 80px -20px rgba(0,0,0,0.9)` + 1px ring `rgba(255,255,255,0.07)`
- Album art: `0 10px 30px -8px rgba(accent, 0.5)`
- Play button: `0 0 24px -4px accent`

---

## 2. States & Motion

### Compact (300 × 38px)
- Left: 22px album art (radius 7px) + song title, 12px medium.
- Right: 5-bar equalizer (3px wide, accent color, `scaleY 0.3 → 1`, staggered durations 0.6–1.1s). Bars freeze at 0.3 when paused.

### Expanded (700 × 318px)
- Click the compact pill to expand. **Esc** or click outside to collapse. **Space** = play/pause.
- Size transition: `width/height 600ms cubic-bezier(.32,1.25,.4,1)` (slight springy overshoot).
- Content fades in with a 150ms delay: `opacity 0→1`, `blur(8px)→0`, `scale(.96)→1`.
- Compact content fades back in with a 250ms delay when collapsing.

### Ambient Glow
- Absolutely positioned 40px outside the island, `blur(64px)`.
- `radial-gradient(60% 70% at 25% 55%, accent/33%, transparent)` + a faint violet `#8B7CF6` gradient on the right.
- Opacity: playing = 1 with a 6s "breathe" (opacity .55↔.85, scale 1↔1.06) · paused = 0.4 · compact = 0.

---

## 3. Expanded Layout

```
┌──────────────────────────────────────────────────────────────┐
│ SAT 31 OCT · 21:47          •(cam)      ▮▮▮▯▯▯▯▯ 3/8  wifi ▭ 99% │  Status bar 48px
│                                                              │
│ [ART]◐  ● SPOTIFY                     ┌ LYRICS • SYNCED  03/09┐ │
│ [104] ◐  telepatía (serif italic)     │  previous line (dim)  │ │
│         Kali Uchis · Sin Miedo        │  ACTIVE LINE (karaoke)│ │  Main 218px
│ ▂▅▇▃▆▂▇▅▃▆▂▅▇▃▆▂▅▇▃▆▂ (waveform)        │  next line            │ │  grid: 1fr | 272px
│ 1:43                        -0:57     │                       │ │  gap 20px
│ ⤨        ⏮   ( ❚❚ )   ⏭          ♡    └───────────────────────┘ │
│                                                              │
│ ⌃      [ ♫ Music | ◎ Mirror | ▭ Shelf | ◷ Focus ]          ⚙ │  Dock 52px
└──────────────────────────────────────────────────────────────┘
```
Horizontal padding: 24px.

### Status Bar (48px, Geist Mono 11px, muted)
- Left: `SAT 31 OCT · 21:47`
- Center: 6px camera dot `#1A1D2A` (represents the laptop camera)
- Right:
  - **Water tracker:** 8 vertical bars (3×10px, gap 2px) — filled `#7CC4FF`, empty `white/12%` + text `3/8`. Click = +1 glass (resets after 8).
  - Wifi icon (14px)
  - Battery: 22×11px outline (radius 3.5px) filled `#5CE08A` + `99%`

### Music — Left Column
1. **Art + Vinyl:** 104px album art. Behind it sits a 92px vinyl (`repeating-radial-gradient` grooves, accent-colored label in the center). When playing, the vinyl slides out 26px to the right and spins (4s linear infinite); when paused, it slides back and stops.
2. **Meta:** small `● SPOTIFY` label (mono 10px, green) → title (Instrument Serif italic 38px) → artist · album (13px, white/50).
3. **Waveform scrubber:** 64 rounded bars, height 28px, gap 2px. Played portion = accent (opacity ramps up toward the playhead), unplayed = white/14%. The bar at the playhead grows by 15%. Click to seek. Below it: `1:43` on the left, remaining time `-0:57` on the right (mono 10.5px).
4. **Controls:** Shuffle (left) · Prev / **Play** / Next (center) · Like (right).
   - Icon buttons are 36px, white/70, hover bg white/6%, `active: scale(.9)`.
   - Play: 44px circle, accent background, black icon, glow.
   - Like: when active, the heart fills with the accent color.

### Music — Lyrics Card (272px)
- Card: `bg white/3.5%`, radius 22px, ring white/6%.
- Header: `LYRICS • SYNCED` (accent dot) on the left, `03/09` counter on the right — mono 10px uppercase.
- Each line is 52px tall. The list slides vertically (`translateY`, 700ms `cubic-bezier(.2,.8,.2,1)`) so the active line stays in the middle.
- Top/bottom fade: `mask-image: linear-gradient(transparent, #000 30%, #000 70%, transparent)`.
- **Active line:** 16px semibold, karaoke fill — `background: linear-gradient(90deg, #fff P%, white/35% P%)` + `background-clip: text`, where P is the progress within that line.
- Previous lines: white/22% · upcoming lines: white/38% · lines further from the active one get a 0.6–1.2px blur.
- Click a line to seek to its timestamp.

### Dock (52px)
- Left: collapse button (chevron up, 28px).
- Center: segmented control — container `bg white/4%` + ring, padding 4px; tabs 84×28px with icon (14px) + label (11.5px). The active indicator `bg white/10%` slides with `translateX` (300ms ease-out).
- Right: settings button (28px).

---

## 4. Other Tabs

- **Focus (Timer):** 170px SVG ring (r=70, stroke 6, `#FFB86B`, round cap, `stroke-dashoffset` animated with a 1s linear transition). Center shows `25:00` (mono 34px) + `DEEP WORK` label. Right side: serif title "Focus session", description, `Start/Pause` button (orange pill) and `Reset` button (outline pill).
- **Shelf (Files):** 2 columns — left: dashed drop zone (radius 22px, `border-dashed white/15`) with "Drop files to shelve"; right: list of file chips (colored file icon, name 13px, size in mono 10.5px, `bg white/4%`, radius 16px).
- **Mirror (Camera):** full card showing a mirrored camera preview (`scaleX(-1)`). Before it's on: serif title "Mirror" + a white `Turn on` button (`getUserMedia`).

---

## 5. Interaction Summary
| Action | Result |
|---|---|
| Click compact pill | Expand |
| Esc / click outside / chevron | Collapse |
| Space | Play / pause |
| Click waveform | Seek |
| Click lyric line | Seek to that line |
| Click water bars | +1 glass |
| Click tab | Switch content, indicator slides |

## 6. Implementation Notes
- Ideally, derive `accent` from the album art (e.g. node-vibrant / ColorThief) so the glow, waveform, and play button change with each song.
- Use `transform`/`opacity` for animations to keep them smooth. Avoid animating layout properties other than the island's width/height.
- Icons: thin line style (stroke 1.8, round caps), 14–18px.
