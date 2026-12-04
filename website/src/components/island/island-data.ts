// Real sizes from IslandView.xaml(.cs): [width, height, bottom radius]
export const SIZES = {
  idle: [184, 38, 19],
  timer: [196, 38, 19],
  charge: [236, 38, 19],
  volume: [236, 38, 19],
  peek: [384, 64, 24],
  panel: [500, 252, 26],
  // Page-only states, sized like the app's peek and toasts
  download: [384, 64, 24],
  steps: [384, 116, 26],
  activity: [236, 38, 19],
} as const

export type Layer = keyof typeof SIZES | "pill"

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

export const PEEKS = [
  { who: "Maya", text: "Train's late. Save me a seat?" },
  { who: "Arif", text: "Pushed the fix. Can you check the build?" },
  { who: "Calendar", text: "Design review starts in 10 minutes." },
]

export const FOCUS_MS = 25 * 60 * 1000

export const clamp = (v: number, lo: number, hi: number) =>
  Math.min(hi, Math.max(lo, v))

export function fmt(sec: number) {
  const s = Math.max(0, Math.floor(sec))
  return `${Math.floor(s / 60)}:${String(s % 60).padStart(2, "0")}`
}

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
