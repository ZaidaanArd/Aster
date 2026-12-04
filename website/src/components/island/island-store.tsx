import * as React from "react"

import { FOCUS_MS, PEEKS, TRACKS, clamp, type Layer } from "./island-data"

// All of the demo's state lives here. Every action carries `now` (ms) so the
// reducer stays pure; one 250 ms tick moves time forward.

export type IslandState = {
  now: number
  open: boolean
  openedBy: "pointer" | "key"
  playing: boolean
  track: number
  pos: number
  /** Bumped when the position jumps, so the sing-along line restarts. */
  seekGen: number
  timer: { end: number; total: number } | null
  peek: { idx: number; until: number; hold: boolean } | null
  peekCount: number
  plugged: boolean
  chargeUntil: number
  happyUntil: number
  vol: number
  volUntil: number
  asleep: boolean
  msg: string
  msgId: number
}

type Action =
  | { type: "tick"; now: number; idleFor: number }
  | { type: "wake"; now: number }
  | { type: "setOpen"; now: number; open: boolean; by?: "pointer" | "key" }
  | { type: "togglePlay"; now: number }
  | { type: "prev"; now: number }
  | { type: "next"; now: number }
  | { type: "seek"; now: number; pos: number }
  | { type: "toggleFocus"; now: number }
  | { type: "showPeek"; now: number }
  | { type: "dismissPeek"; now: number }
  | { type: "holdPeek"; now: number; hold: boolean }
  | { type: "togglePlug"; now: number }
  | { type: "wheel"; now: number; up: boolean }

export function collapsedLayer(s: IslandState): Layer {
  if (s.peek) return "peek"
  if (s.now < s.chargeUntil) return "charge"
  if (s.now < s.volUntil) return "volume"
  if (s.playing) return "pill"
  if (s.timer) return "timer"
  return "idle"
}

export const currentLayer = (s: IslandState): Layer =>
  s.open ? "panel" : collapsedLayer(s)

function say(s: IslandState, msg: string): IslandState {
  return { ...s, msg, msgId: s.msgId + 1 }
}

function reducer(state: IslandState, a: Action): IslandState {
  const s = { ...state, now: a.now }
  switch (a.type) {
    case "tick": {
      const dt = Math.min(1, Math.max(0, (a.now - state.now) / 1000))
      let next = s
      if (s.playing) {
        let { track, pos, seekGen } = s
        pos += dt
        if (pos >= TRACKS[track].dur) {
          track = (track + 1) % TRACKS.length
          pos = 0
          seekGen++
        }
        next = { ...next, track, pos, seekGen }
      }
      if (next.peek && !next.peek.hold && a.now > next.peek.until)
        next = { ...next, peek: null }
      if (next.timer && a.now >= next.timer.end) {
        next = say(
          { ...next, timer: null, happyUntil: a.now + 2600 },
          "Focus session complete."
        )
      }
      if (!next.asleep && currentLayer(next) === "idle" && a.idleFor > 14000)
        next = { ...next, asleep: true }
      return next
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
      const track =
        s.pos <= 3 ? (s.track - 1 + TRACKS.length) % TRACKS.length : s.track
      return { ...s, track, pos: 0, seekGen: s.seekGen + 1 }
    }
    case "next":
      return {
        ...s,
        track: (s.track + 1) % TRACKS.length,
        pos: 0,
        seekGen: s.seekGen + 1,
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
    case "showPeek": {
      const p = PEEKS[s.peekCount % PEEKS.length]
      return say(
        {
          ...s,
          peek: {
            idx: s.peekCount % PEEKS.length,
            until: a.now + 5000,
            hold: false,
          },
          peekCount: s.peekCount + 1,
          open: false,
          asleep: false,
        },
        `Notification from ${p.who}: ${p.text}`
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
      return say(
        {
          ...s,
          plugged: true,
          chargeUntil: a.now + 3200,
          happyUntil: a.now + 3200 + 2600,
          open: false,
          asleep: false,
        },
        "Charger connected, 64 percent."
      )
    case "wheel":
      return {
        ...s,
        vol: clamp(s.vol + (a.up ? 4 : -4), 0, 100),
        volUntil: a.now + 1400,
        asleep: false,
      }
  }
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
    timer: null,
    peek: null,
    peekCount: 0,
    plugged: false,
    chargeUntil: 0,
    happyUntil: 0,
    vol: 62,
    volUntil: 0,
    asleep: false,
    msg: "",
    msgId: 0,
  }
}

/**
 * The island's actions. Built once, outside of render, so they can read the
 * clock and keep a little mutable bookkeeping of their own.
 */
function createIslandApi(dispatch: React.Dispatch<Action>) {
  const live = {
    state: init(),
    lastInput: Date.now(),
    noHoverUntil: 0,
    blink: null as (() => void) | null,
    peekTimer: 0,
  }
  const send = (make: (now: number) => Action) => dispatch(make(Date.now()))
  const wake = () => {
    live.lastInput = Date.now()
    if (live.state.asleep) {
      send((now) => ({ type: "wake", now }))
      window.setTimeout(() => live.blink?.(), 200)
    }
  }
  const act = (make: (now: number) => Action) => () => {
    wake()
    send(make)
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
        dispatch({ type: "tick", now, idleFor: now - live.lastInput })
      }, 250)
      return () => window.clearInterval(id)
    },
    /** The island hands over its blink so waking up can blink twice. */
    registerBlink: (fn: (() => void) | null) => {
      live.blink = fn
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
      if (live.state.peek) {
        // Let the old one fold away before the next one pops.
        send((now) => ({ type: "dismissPeek", now }))
        live.peekTimer = window.setTimeout(
          () => send((now) => ({ type: "showPeek", now })),
          280
        )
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
