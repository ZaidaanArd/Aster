import * as React from "react"

import { copyText } from "@/lib/clipboard"

import {
  ANTIC_MS,
  DOZE_MS,
  FETCH,
  FOCUS_MS,
  GAME,
  PEEKS,
  TRACKS,
  clamp,
  fmtSpan,
  type Antic,
  type Layer,
  type Mood,
} from "./island-data"

// All of the demo's state lives here. Every action carries `now` (ms) and any
// randomness it needs, so the reducer stays pure; one 250 ms tick moves time
// forward.

export type Peek =
  | { kind: "message"; idx: number; until: number; hold: boolean }
  | { kind: "file"; until: number; hold: boolean }
  | {
      kind: "summary"
      caption: string
      title: string
      body: string
      until: number
      hold: boolean
    }

/** What clicking a toast does: copy another form of the value, or open a link. */
export type ToastAction =
  | { type: "copy"; text: string; done: string }
  | { type: "open"; url: string }

export type ToastKind = "color" | "text" | "link" | "math" | "key"

/** Short feedback for something done on the page, the way the app's toasts work. */
export type Toast = {
  id: number
  kind: ToastKind
  text: string
  /** Muted text after the main one, e.g. "Copy as rgb" */
  detail?: string
  /** A colour swatch in place of the icon */
  swatch?: string
  action?: ToastAction
  until: number
}

export type ToastInput = Omit<Toast, "id" | "until">

export type IslandState = {
  now: number
  open: boolean
  openedBy: "pointer" | "key"
  playing: boolean
  track: number
  pos: number
  /** Bumped when the position jumps, so the sing-along line restarts. */
  seekGen: number
  /** Which way the last skip went: the new title slides in from that side. */
  dir: 1 | -1
  /** Bumped on every skip, so the titles replay their slide. */
  skipGen: number
  timer: { end: number; total: number } | null
  peek: Peek | null
  peekCount: number
  /** The eyes pop wide and glance down just before a notification lands. */
  surpriseUntil: number
  plugged: boolean
  chargeFrom: number
  chargeUntil: number
  /** "Full in ~40m", once the ring has filled; null when it isn't known. */
  fullIn: string | null
  happyUntil: number
  vol: number
  volUntil: number
  asleep: boolean
  /** The idle mascot's antic now playing, if any. */
  antic: { kind: Antic; id: number; until: number } | null
  anticId: number
  lastAntic: Antic | null
  nextAnticAt: number
  /** When the island last settled into the idle mascot; 0 while busy. */
  idleSince: number
  yawned: boolean
  /** The weather the mascot dresses for, picked in the Mascot section. */
  mood: Mood
  /** The visitor's own battery, when the browser shares it (Chromium). */
  battery: { level: number; real: boolean }
  /** After a Download click: "start" for a moment, then the install steps. */
  download: { step: "start" | "steps"; until: number; hold: boolean } | null
  /** The Tools section's pretend download, in progress. */
  fetch: { since: number } | null
  /** Game mode: a thin line, and notifications wait until it ends. */
  game: { since: number; messages: number; downloads: number } | null
  /** The game's summary, shown a moment after the game ends. */
  pendingPeek: { at: number; peek: Peek } | null
  toast: Toast | null
  toastId: number
  msg: string
  msgId: number
}

type Action =
  | {
      type: "tick"
      now: number
      idleFor: number
      rand: number
      rand2: number
      calm: boolean
    }
  | { type: "wake"; now: number }
  | { type: "setOpen"; now: number; open: boolean; by?: "pointer" | "key" }
  | { type: "togglePlay"; now: number }
  | { type: "prev"; now: number }
  | { type: "next"; now: number }
  | { type: "seek"; now: number; pos: number }
  | { type: "toggleFocus"; now: number }
  | { type: "surprise"; now: number }
  | { type: "showPeek"; now: number }
  | { type: "dismissPeek"; now: number }
  | { type: "holdPeek"; now: number; hold: boolean }
  | { type: "togglePlug"; now: number }
  | { type: "wheel"; now: number; up: boolean }
  | {
      type: "battery"
      now: number
      level: number
      charging: boolean
      announce: boolean
      fullIn: string | null
    }
  | { type: "startDownload"; now: number }
  | { type: "dismissDownload"; now: number }
  | { type: "holdDownload"; now: number; hold: boolean }
  | { type: "toast"; now: number; toast: ToastInput; ms: number }
  | { type: "dismissToast"; now: number }
  | { type: "startFetch"; now: number }
  | { type: "startGame"; now: number }
  | { type: "stopGame"; now: number }
  | { type: "setMood"; now: number; mood: Mood }

export function collapsedLayer(s: IslandState): Layer {
  if (s.download) return s.download.step === "start" ? "download" : "steps"
  if (s.peek) return s.peek.kind === "summary" ? "summary" : "peek"
  if (s.toast) return "toast"
  if (s.now < s.chargeUntil) return "charge"
  if (s.now < s.volUntil) return "volume"
  if (s.game) return "line"
  if (s.playing) return "pill"
  if (s.fetch) return "fetch"
  if (s.timer) return "timer"
  return "idle"
}

export const currentLayer = (s: IslandState): Layer =>
  s.open ? "panel" : collapsedLayer(s)

function say(s: IslandState, msg: string): IslandState {
  return { ...s, msg, msgId: s.msgId + 1 }
}

/** A demo charge rate, for when the page has no real battery to ask. */
const demoFullIn = (level: number) =>
  level < 100 ? `Full in ~${fmtSpan((100 - level) * 66000)}` : null

const plural = (n: number, one: string) => `${n} ${one}${n === 1 ? "" : "s"}`

function charge(s: IslandState, now: number): IslandState {
  return say(
    {
      ...s,
      plugged: true,
      chargeFrom: now,
      chargeUntil: now + 3600,
      happyUntil: now + 3600 + 2600,
      open: false,
      asleep: false,
    },
    `Charger connected, ${s.battery.level} percent.`
  )
}

function reducer(state: IslandState, a: Action): IslandState {
  const s = { ...state, now: a.now }
  switch (a.type) {
    case "tick": {
      const dt = Math.min(1, Math.max(0, (a.now - state.now) / 1000))
      let next = s
      if (s.playing) {
        let { track, pos, seekGen, skipGen, dir } = s
        pos += dt
        if (pos >= TRACKS[track].dur) {
          track = (track + 1) % TRACKS.length
          pos = 0
          seekGen++
          skipGen++
          dir = 1
        }
        next = { ...next, track, pos, seekGen, skipGen, dir }
      }
      if (next.peek && !next.peek.hold && a.now > next.peek.until)
        next = { ...next, peek: null }
      const pending = next.pendingPeek
      if (pending && a.now >= pending.at) {
        const peek = { ...pending.peek, until: a.now + 6500 }
        next = say(
          { ...next, peek, pendingPeek: null, happyUntil: a.now + 9100 },
          peek.kind === "summary" ? `${peek.title}. ${peek.body}.` : ""
        )
      }
      if (next.toast && a.now > next.toast.until)
        next = { ...next, toast: null }
      const dl = next.download
      if (dl && a.now > dl.until) {
        if (dl.step === "start")
          next = {
            ...next,
            download: { step: "steps", until: a.now + 12000, hold: dl.hold },
          }
        else if (!dl.hold) next = { ...next, download: null }
      }
      if (next.fetch && a.now >= next.fetch.since + FETCH.ms) {
        next = { ...next, fetch: null }
        next = next.game
          ? { ...next, game: { ...next.game, downloads: next.game.downloads + 1 } }
          : say(
              {
                ...next,
                peek: { kind: "file", until: a.now + 5200, hold: false },
              },
              `Download finished: ${FETCH.name}.`
            )
      }
      if (next.timer && a.now >= next.timer.end) {
        next = say(
          { ...next, timer: null, happyUntil: a.now + 2600 },
          "Focus session complete."
        )
      }
      if (!next.asleep && currentLayer(next) === "idle" && a.idleFor > DOZE_MS)
        next = { ...next, asleep: true }
      return antics(next, a)
    }
    case "wake":
      return s.asleep ? { ...s, asleep: false } : s
    case "setOpen":
      if (s.open === a.open) return s
      return { ...s, open: a.open, openedBy: a.by ?? "pointer", asleep: false }
    case "togglePlay": {
      const playing = !s.playing
      return say(
        { ...s, playing, seekGen: s.seekGen + 1, asleep: false },
        playing ? `Playing ${TRACKS[s.track].title}` : "Paused"
      )
    }
    case "prev": {
      const back = s.pos <= 3
      const track = back ? (s.track - 1 + TRACKS.length) % TRACKS.length : s.track
      return {
        ...s,
        track,
        pos: 0,
        seekGen: s.seekGen + 1,
        // Restarting the same song doesn't slide anything
        skipGen: back ? s.skipGen + 1 : s.skipGen,
        dir: -1,
      }
    }
    case "next":
      return {
        ...s,
        track: (s.track + 1) % TRACKS.length,
        pos: 0,
        seekGen: s.seekGen + 1,
        skipGen: s.skipGen + 1,
        dir: 1,
      }
    case "seek":
      return {
        ...s,
        pos: clamp(a.pos, 0, TRACKS[s.track].dur),
        seekGen: s.seekGen + 1,
      }
    case "toggleFocus":
      if (s.timer)
        return say({ ...s, timer: null, asleep: false }, "Focus timer stopped.")
      return say(
        {
          ...s,
          timer: { end: a.now + FOCUS_MS, total: FOCUS_MS },
          asleep: false,
        },
        "Focus timer started, 25 minutes."
      )
    case "surprise":
      return { ...s, surpriseUntil: a.now + 420, antic: null, asleep: false }
    case "showPeek": {
      const idx = s.peekCount % PEEKS.length
      const p = PEEKS[idx]
      // In a game the message waits for the summary instead of popping up
      if (s.game)
        return {
          ...s,
          peekCount: s.peekCount + 1,
          game: { ...s.game, messages: s.game.messages + 1 },
        }
      return say(
        {
          ...s,
          peek: { kind: "message", idx, until: a.now + 5000, hold: false },
          peekCount: s.peekCount + 1,
          open: false,
          asleep: false,
          antic: null,
        },
        `Notification from ${p.who} on ${p.app}: ${p.text}`
      )
    }
    case "dismissPeek":
      return s.peek ? { ...s, peek: null } : s
    case "holdPeek":
      if (!s.peek) return s
      return {
        ...s,
        peek: {
          ...s.peek,
          hold: a.hold,
          until: a.hold ? s.peek.until : Math.max(s.peek.until, a.now + 1500),
        },
      }
    case "togglePlug":
      if (s.plugged)
        return say(
          { ...s, plugged: false, chargeUntil: 0, asleep: false },
          "Charger disconnected."
        )
      return charge({ ...s, fullIn: demoFullIn(s.battery.level) }, a.now)
    case "wheel":
      return {
        ...s,
        vol: clamp(s.vol + (a.up ? 4 : -4), 0, 100),
        volUntil: a.now + 1400,
        asleep: false,
      }
    case "battery": {
      const level = Math.round(clamp(a.level, 0, 100))
      const base = { ...s, battery: { level, real: true }, fullIn: a.fullIn }
      // Quietly take the starting state; only a change gets a toast
      if (!a.announce || a.charging === s.plugged)
        return {
          ...base,
          plugged: a.charging,
          chargeUntil: a.charging ? s.chargeUntil : 0,
        }
      if (!a.charging)
        return say(
          { ...base, plugged: false, chargeUntil: 0, asleep: false },
          "Charger disconnected."
        )
      return charge(base, a.now)
    }
    case "startDownload":
      return say(
        {
          ...s,
          download: { step: "start", until: a.now + 2600, hold: false },
          open: false,
          asleep: false,
        },
        "Download started. Open the installer from your Downloads folder."
      )
    case "dismissDownload":
      return s.download ? { ...s, download: null } : s
    case "holdDownload":
      if (!s.download) return s
      return {
        ...s,
        download: {
          ...s.download,
          hold: a.hold,
          until: a.hold
            ? s.download.until
            : Math.max(s.download.until, a.now + 1500),
        },
      }
    case "toast": {
      const id = s.toastId + 1
      return say(
        {
          ...s,
          toast: { ...a.toast, id, until: a.now + a.ms },
          toastId: id,
          asleep: false,
          antic: null,
        },
        [a.toast.text, a.toast.detail].filter(Boolean).join(". ")
      )
    }
    case "dismissToast":
      return s.toast ? { ...s, toast: null } : s
    case "startFetch":
      if (s.fetch) return s
      return say(
        { ...s, fetch: { since: a.now }, asleep: false, antic: null },
        `Downloading ${FETCH.name}.`
      )
    case "startGame":
      if (s.game) return s
      return say(
        {
          ...s,
          game: { since: a.now - GAME.playedMs, messages: 0, downloads: 0 },
          peek: null,
          toast: null,
          open: false,
          asleep: false,
          antic: null,
        },
        `Game mode on while ${GAME.name} is in front. Notifications will wait.`
      )
    case "stopGame": {
      const g = s.game
      if (!g) return s
      const played = fmtSpan(a.now - g.since)
      const parts = [
        g.messages && plural(g.messages, "message"),
        g.downloads && plural(g.downloads, "download"),
      ].filter(Boolean) as string[]
      const peek: Peek = {
        kind: "summary",
        caption: `PLAYED ${played.toUpperCase()} · ${GAME.name.toUpperCase()}`,
        title: parts.length ? "Here's what came in" : "GG!",
        body: parts.length
          ? parts.join(" · ")
          : `Played ${GAME.name} for ${played}`,
        until: 0,
        hold: false,
      }
      // The island comes back at once; the summary follows 700 ms later
      return say(
        { ...s, game: null, pendingPeek: { at: a.now + 700, peek } },
        "Game mode off."
      )
    }
    case "setMood":
      return { ...s, mood: a.mood }
  }
}

/**
 * The idle mascot's antics, on the app's schedule: the first a few seconds
 * after it settles, then one every 10–19 s, and a yawn just before it nods off.
 */
function antics(
  s: IslandState,
  a: { now: number; idleFor: number; rand: number; rand2: number; calm: boolean }
): IslandState {
  let next = s
  if (next.antic && a.now >= next.antic.until) next = { ...next, antic: null }
  if (a.idleFor < 9000 && next.yawned) next = { ...next, yawned: false }

  const idle =
    collapsedLayer(next) === "idle" &&
    !next.open &&
    !next.asleep &&
    a.now >= next.happyUntil &&
    a.now >= next.surpriseUntil
  if (!idle || a.calm) {
    return next.idleSince || next.antic
      ? { ...next, idleSince: 0, antic: null, nextAnticAt: 0 }
      : next
  }
  if (!next.idleSince)
    return {
      ...next,
      idleSince: a.now,
      nextAnticAt: a.now + 3000 + a.rand * 4000,
    }
  if (next.antic) return next

  const play = (kind: Antic, extra: Partial<IslandState> = {}) => ({
    ...next,
    ...extra,
    antic: { kind, id: next.anticId + 1, until: a.now + ANTIC_MS[kind] + 40 },
    anticId: next.anticId + 1,
  })
  if (!next.yawned && a.idleFor > DOZE_MS - 3500)
    return play("yawn", { yawned: true })
  if (a.now >= next.nextAnticAt && a.idleFor < DOZE_MS - 4500) {
    const pool = (["look", "fly", "peek"] as const).filter(
      (k) => k !== next.lastAntic
    )
    const kind = pool[Math.floor(a.rand * pool.length)]
    return play(kind, {
      lastAntic: kind,
      nextAnticAt: a.now + 10000 + a.rand2 * 9000,
    })
  }
  return next
}

function init(): IslandState {
  return {
    now: Date.now(),
    open: false,
    openedBy: "pointer",
    playing: false,
    track: 0,
    pos: 101,
    seekGen: 0,
    dir: 1,
    skipGen: 0,
    timer: null,
    peek: null,
    peekCount: 0,
    surpriseUntil: 0,
    plugged: false,
    chargeFrom: 0,
    chargeUntil: 0,
    fullIn: null,
    happyUntil: 0,
    vol: 62,
    volUntil: 0,
    asleep: false,
    antic: null,
    anticId: 0,
    lastAntic: null,
    nextAnticAt: 0,
    idleSince: 0,
    yawned: false,
    mood: "clear",
    battery: { level: 64, real: false },
    download: null,
    fetch: null,
    game: null,
    pendingPeek: null,
    toast: null,
    toastId: 0,
    msg: "",
    msgId: 0,
  }
}

const reduceMotion = () =>
  window.matchMedia("(prefers-reduced-motion: reduce)").matches

/**
 * The island's actions. Built once, outside of render, so they can read the
 * clock and keep a little mutable bookkeeping of their own.
 */
function createIslandApi(dispatch: React.Dispatch<Action>) {
  const live = {
    state: init(),
    lastInput: Date.now(),
    noHoverUntil: 0,
    // One per island on the page (the hero's and the one docked at the top)
    blinks: new Set<() => void>(),
    peekTimer: 0,
    gameTimers: [] as number[],
  }
  const send = (make: (now: number) => Action) => dispatch(make(Date.now()))
  const wake = () => {
    live.lastInput = Date.now()
    if (live.state.asleep) {
      send((now) => ({ type: "wake", now }))
      window.setTimeout(() => live.blinks.forEach((blink) => blink()), 200)
    }
  }
  const act = (make: (now: number) => Action) => () => {
    wake()
    send(make)
  }
  const toast = (t: ToastInput, ms = t.action ? 4600 : 3200) => {
    wake()
    send((now) => ({ type: "toast", now, toast: t, ms }))
  }

  return {
    /** Latest state, for listeners and timers that outlive a render. */
    current: () => live.state,
    sync: (state: IslandState) => {
      live.state = state
    },
    /** One heartbeat drives everything time-based. */
    start: () => {
      live.lastInput = Date.now()
      const id = window.setInterval(() => {
        const now = Date.now()
        dispatch({
          type: "tick",
          now,
          idleFor: now - live.lastInput,
          rand: Math.random(),
          rand2: Math.random(),
          calm: reduceMotion(),
        })
      }, 250)
      return () => {
        window.clearInterval(id)
        window.clearTimeout(live.peekTimer)
        live.gameTimers.forEach((t) => window.clearTimeout(t))
      }
    },
    /** Each island hands over its blink so waking up can blink twice. */
    registerBlink: (fn: () => void) => {
      live.blinks.add(fn)
      return () => {
        live.blinks.delete(fn)
      }
    },
    /** After jumping to the tour, don't reopen just because the cursor is still there. */
    pauseHover: (ms: number) => {
      live.noHoverUntil = Date.now() + ms
    },
    hoverAllowed: () => Date.now() >= live.noHoverUntil,
    wake,
    setOpen: (open: boolean, by?: "pointer" | "key") => {
      wake()
      send((now) => ({ type: "setOpen", now, open, by }))
    },
    togglePlay: act((now) => ({ type: "togglePlay", now })),
    prev: act((now) => ({ type: "prev", now })),
    next: act((now) => ({ type: "next", now })),
    seek: (pos: number) => send((now) => ({ type: "seek", now, pos })),
    toggleFocus: act((now) => ({ type: "toggleFocus", now })),
    showPeek: () => {
      wake()
      window.clearTimeout(live.peekTimer)
      const st = live.state
      const later = (ms: number) => {
        live.peekTimer = window.setTimeout(
          () => send((now) => ({ type: "showPeek", now })),
          ms
        )
      }
      if (st.game) {
        // Held for the summary: nothing to animate
        send((now) => ({ type: "showPeek", now }))
      } else if (st.peek) {
        // Let the old one fold away before the next one pops.
        send((now) => ({ type: "dismissPeek", now }))
        later(280)
      } else if (
        collapsedLayer(st) === "idle" &&
        !st.open &&
        !reduceMotion()
      ) {
        // The mascot notices first: eyes wide, a glance down, then the card
        send((now) => ({ type: "surprise", now }))
        later(170)
      } else {
        send((now) => ({ type: "showPeek", now }))
      }
    },
    dismissPeek: () => send((now) => ({ type: "dismissPeek", now })),
    holdPeek: (hold: boolean) =>
      send((now) => ({ type: "holdPeek", now, hold })),
    togglePlug: act((now) => ({ type: "togglePlug", now })),
    wheel: (up: boolean) => {
      wake()
      send((now) => ({ type: "wheel", now, up }))
    },
    /** From the Battery API: `announce` is false for the first reading. */
    setBattery: (
      level: number,
      charging: boolean,
      announce: boolean,
      fullIn: string | null
    ) => {
      if (announce) wake()
      send((now) => ({
        type: "battery",
        now,
        level,
        charging,
        announce,
        fullIn,
      }))
    },
    startDownload: act((now) => ({ type: "startDownload", now })),
    dismissDownload: () => send((now) => ({ type: "dismissDownload", now })),
    holdDownload: (hold: boolean) =>
      send((now) => ({ type: "holdDownload", now, hold })),
    /** Feedback for something done on the page, shown in the island. */
    toast,
    dismissToast: () => send((now) => ({ type: "dismissToast", now })),
    /** Clicking a toast does what it offers, as the app's toasts do. */
    runToastAction: () => {
      const t = live.state.toast
      if (!t?.action) {
        send((now) => ({ type: "dismissToast", now }))
        return
      }
      if (t.action.type === "open") {
        window.open(t.action.url, "_blank", "noopener,noreferrer")
        send((now) => ({ type: "dismissToast", now }))
        return
      }
      copyText(t.action.text)
      toast({ kind: t.kind, text: t.action.done, swatch: t.swatch })
    },
    startFetch: act((now) => ({ type: "startFetch", now })),
    setMood: (mood: Mood) => send((now) => ({ type: "setMood", now, mood })),
    /** Starts the demo game, or ends it; the summary follows 700 ms later. */
    toggleGame: () => {
      wake()
      live.gameTimers.forEach((t) => window.clearTimeout(t))
      live.gameTimers = []
      const later = (ms: number, fn: () => void) =>
        live.gameTimers.push(window.setTimeout(fn, ms))
      if (live.state.game) {
        send((now) => ({ type: "stopGame", now }))
        return
      }
      send((now) => ({ type: "startGame", now }))
      // A couple of messages arrive mid-game; they wait for the summary
      later(1800, () => send((now) => ({ type: "showPeek", now })))
      later(4200, () => send((now) => ({ type: "showPeek", now })))
    },
  }
}

type IslandApi = ReturnType<typeof createIslandApi> & { state: IslandState }

const IslandContext = React.createContext<IslandApi | null>(null)

export function IslandProvider({ children }: { children: React.ReactNode }) {
  const [state, dispatch] = React.useReducer(reducer, undefined, init)
  const [api] = React.useState(() => createIslandApi(dispatch))

  React.useLayoutEffect(() => {
    api.sync(state)
  }, [api, state])

  React.useEffect(() => api.start(), [api])

  const value = React.useMemo(() => ({ ...api, state }), [api, state])
  return (
    <IslandContext.Provider value={value}>{children}</IslandContext.Provider>
  )
}

export function useIsland() {
  const ctx = React.useContext(IslandContext)
  if (!ctx) throw new Error("useIsland must be used inside <IslandProvider>")
  return ctx
}
