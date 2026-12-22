// Real sizes from IslandView.xaml(.cs): [width, height, bottom radius]
export const SIZES = {
  idle: [184, 38, 19],
  timer: [196, 38, 19],
  charge: [236, 38, 19],
  volume: [236, 38, 19],
  peek: [384, 64, 24],
  panel: [500, 252, 26],
  // Game mode and the Minimal notch: the island thins to a line
  line: [160, 12, 6],
  // Page-only states, sized like the app's peek and toasts
  download: [384, 64, 24],
  steps: [384, 116, 26],
  summary: [384, 72, 26],
  activity: [236, 38, 19],
} as const

/** Sized from their text: the music pill, toasts and a download in progress. */
export type Layer = keyof typeof SIZES | "pill" | "toast" | "fetch"

// A made-up album; the lines below were written for this page.
export const TRACKS = [
  {
    title: "Pink Hour",
    sub: "Salt Flats · Long Shadows",
    art: "/art/peak.webp",
    dur: 228,
    lyrics: true,
  },
  {
    title: "Dune Sleeper",
    sub: "Salt Flats · Long Shadows",
    art: "/art/dunes.webp",
    dur: 252,
    lyrics: false,
  },
  {
    title: "High Cloud",
    sub: "Salt Flats · Long Shadows",
    art: "/art/cloud.webp",
    dur: 201,
    lyrics: false,
  },
]

export const LYRICS: (string | null)[] = [
  "Sand keeps the last of the light",
  "Windows down on the long road home",
  "Hum it low, the stars come out",
  "Nobody's counting the miles tonight",
  null,
  "Pink on the hills, then gone",
  "We'll find the morning on our own",
  null,
]

/** Seconds per lyric line. */
export const LINE = 4.3

// Each peek glows in its app's colour, as the island does since 0.13.
// `ink` is the letter on the avatar, picked for contrast with `color`.
export const PEEKS = [
  {
    who: "Maya",
    app: "WhatsApp",
    text: "Train's late. Save me a seat?",
    color: "#25D366",
    ink: "#06210F",
  },
  {
    who: "Arif",
    app: "Discord",
    text: "Pushed the fix. Can you check the build?",
    color: "#7983F5",
    ink: "#FFFFFF",
  },
  {
    who: "Calendar",
    app: "Outlook",
    text: "Design review starts in 10 minutes.",
    color: "#3D9BFF",
    ink: "#FFFFFF",
  },
]

/** The island's own colours for its built-in cards and toasts. */
export const TONES = {
  accent: "#F6A6C8",
  battery: "#32D74B",
  download: "#4FA3FF",
  amber: "#F5B85C",
} as const

export const FOCUS_MS = 25 * 60 * 1000

/** Input-idle time before the mascot nods off (the app waits 30 s; the page is quicker). */
export const DOZE_MS = 14000

/** What the idle mascot wears or sees, from IslandView.Mood.cs. */
export type Mood = "clear" | "rain" | "storm" | "hot" | "night" | "fog"

/** The idle mascot's antics, with their lengths from IslandView.Antics.cs. */
export type Antic = "look" | "fly" | "peek" | "yawn"
export const ANTIC_MS: Record<Antic, number> = {
  look: 1900,
  fly: 2750,
  peek: 2450,
  yawn: 1700,
}

/** The demo game in the Tools section, made up for this page like the album. */
export const GAME = {
  name: "Dune Rally",
  // Started as if you'd been playing a while, so the summary has a story
  playedMs: 80 * 60 * 1000,
}

/** The demo download in the Tools section. */
export const FETCH = {
  name: "holiday-photos.zip",
  mb: 48.2,
  ms: 5200,
}

export const clamp = (v: number, lo: number, hi: number) =>
  Math.min(hi, Math.max(lo, v))

export function fmt(sec: number) {
  const s = Math.max(0, Math.floor(sec))
  return `${Math.floor(s / 60)}:${String(s % 60).padStart(2, "0")}`
}

/** "1h 20m" or "45m", as the app's DescribePlayed and time-to-full write it. */
export function fmtSpan(ms: number) {
  const min = Math.max(1, Math.round(ms / 60000))
  const h = Math.floor(min / 60)
  return h > 0 ? `${h}h ${min % 60}m` : `${min}m`
}

export const fmtMb = (mb: number) => `${mb.toFixed(1)} MB`

export function lyricAt(track: number, pos: number) {
  if (!TRACKS[track].lyrics) return null
  const i = Math.floor(pos / LINE)
  return { text: LYRICS[i % LYRICS.length], i, start: i * LINE }
}

/** What the collapsed pill shows while music plays: the current lyric, or the title. */
export function pillContent(track: number, pos: number) {
  const ly = lyricAt(track, pos)
  if (ly && ly.text)
    return {
      text: ly.text,
      lyric: true,
      key: `${track}:${ly.i}`,
      start: ly.start,
    }
  return {
    text: TRACKS[track].title,
    lyric: false,
    key: `${track}:title`,
    start: 0,
  }
}

/** "#F6A6C8" → "rgb(246, 166, 200)" */
export function hexToRgb(hex: string) {
  const n = parseInt(hex.slice(1), 16)
  return `rgb(${(n >> 16) & 255}, ${(n >> 8) & 255}, ${n & 255})`
}

// A fixed, seeded waveform so it looks the same on every visit.
export const WAVE = (() => {
  let seed = 7
  const rnd = () => {
    seed = (seed * 16807) % 2147483647
    return seed / 2147483647
  }
  return Array.from({ length: 56 }, (_, i) => {
    const env = 0.55 + 0.45 * Math.sin((i / 55) * Math.PI)
    return Math.round(clamp((0.25 + rnd() * 0.75) * env * 20, 4, 20))
  })
})()
