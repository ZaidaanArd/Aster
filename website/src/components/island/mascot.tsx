import * as React from "react"

import { cn } from "@/lib/utils"

import "./island.css"
import type { Antic, Mood } from "./island-data"

/**
 * The mascot that lives in the idle island: two capsule eyes on a 62 × 24
 * canvas, the same coordinates as the app's EyesCanvas. Everything it does is
 * CSS (island.css), switched on by these props; the eyes' direction comes
 * from `--lx` / `--ly`, which useMascotEyes sets.
 */
export function MascotFace({
  ref,
  asleep = false,
  happy = false,
  surprised = false,
  hungry = false,
  gulp = false,
  antic = null,
  mood = "clear",
  className,
}: {
  ref?: React.Ref<HTMLDivElement>
  asleep?: boolean
  happy?: boolean
  /** Eyes pop wide and glance down: a notification is about to land. */
  surprised?: boolean
  /** A file is being dragged over: the mouth opens for it. */
  hungry?: boolean
  /** The file was dropped: the mouth snaps shut and the face squashes. */
  gulp?: boolean
  antic?: Antic | null
  mood?: Mood
  className?: string
}) {
  const weather = mood !== "clear"
  return (
    <div
      ref={ref}
      className={cn(
        "ai-mascot",
        happy && "is-happy",
        asleep && !happy && "is-asleep",
        surprised && "is-surprised",
        hungry && "is-hungry",
        gulp && "is-gulp",
        className
      )}
      data-antic={antic ?? undefined}
      data-mood={weather ? mood : undefined}
      aria-hidden="true"
    >
      {weather && (
        <span className="ai-weather">
          {(mood === "rain" || mood === "storm") &&
            [0, 1, 2, 3, 4].map((i) => <i key={i} className="ai-drop" />)}
          {mood === "storm" && (
            <svg className="ai-bolt" viewBox="0 0 7.5 12">
              <path d="M4.5 0 0 6.5h3L1.5 12l6-7.5h-3L6.5 0z" />
            </svg>
          )}
          {mood === "night" && (
            <>
              <svg className="ai-star ai-star--big" viewBox="0 0 7 7">
                <path d="M3.5 0Q3.9 3.1 7 3.5 3.9 3.9 3.5 7 3.1 3.9 0 3.5 3.1 3.1 3.5 0z" />
              </svg>
              <svg className="ai-star ai-star--small" viewBox="0 0 5 5">
                <path d="M2.5 0Q2.8 2.2 5 2.5 2.8 2.8 2.5 5 2.2 2.8 0 2.5 2.2 2.2 2.5 0z" />
              </svg>
            </>
          )}
          {mood === "fog" && (
            <>
              <i className="ai-fog ai-fog--low" />
              <i className="ai-fog ai-fog--high" />
            </>
          )}
        </span>
      )}
      <span className="ai-eyes">
        <i className="ai-eye ai-eye--l" />
        <i className="ai-eye ai-eye--r" />
      </span>
      {mood === "hot" && (
        <span className="ai-shades">
          <svg viewBox="0 0 62 24" className="ai-shades-frame">
            <path d="M12.5 9.5 8 8m41.5 1.5L54 8" strokeWidth="1.4" />
            <path d="M28.5 10.5q2.5-2 5 0" strokeWidth="1.6" />
          </svg>
          <i className="ai-glass ai-glass--l" />
          <i className="ai-glass ai-glass--r" />
          <svg viewBox="0 0 62 24" className="ai-glint">
            <path d="m15.5 14.5 3-4.5M36 14.5l3-4.5" />
          </svg>
        </span>
      )}
      <svg className="ai-lids" viewBox="0 0 62 24">
        <path d="M15.5 12.5q4.5 4 9 0M37.5 12.5q4.5 4 9 0" />
      </svg>
      <svg className="ai-smile" viewBox="0 0 62 24">
        <path d="M16 14.5l4-5 4 5M38 14.5l4-5 4 5" />
      </svg>
      <i className="ai-blush ai-blush--l" />
      <i className="ai-blush ai-blush--r" />
      <i className="ai-mouth" />
      <span className="ai-fly">
        <i className="ai-fly-buzz">
          <i className="ai-fly-wings" />
          <i className="ai-fly-body" />
        </i>
      </span>
      <span className="ai-z">z</span>
    </div>
  )
}

/**
 * Points the eyes at the cursor (or at a file being dragged), and blinks now
 * and then: every 2.6–6 s, sometimes twice. Returns a `blink` to call on cue.
 */
export function useMascotEyes(
  ref: React.RefObject<HTMLElement | null>,
  {
    firstBlink = 800,
    canBlink,
  }: {
    /** Delay (ms) of the double blink that says hello. */
    firstBlink?: number
    /** Asleep, or busy: no blinking. */
    canBlink?: () => boolean
  } = {}
) {
  const gate = React.useRef(canBlink)
  React.useEffect(() => {
    gate.current = canBlink
  })
  const blinkRef = React.useRef<(twice: boolean) => void>(() => {})

  React.useEffect(() => {
    const reduce = window.matchMedia("(prefers-reduced-motion: reduce)")
    let frame = 0
    let x = 0
    let y = 0
    const look = () => {
      frame = 0
      const m = ref.current
      if (!m) return
      const b = m.getBoundingClientRect()
      // The rect is scaled with the island; work in the mascot's own pixels
      const k = b.width / 62 || 1
      const dx = (x - (b.left + b.width / 2)) / k
      const dy = (y - (b.top + b.height / 2)) / k
      const dist = Math.hypot(dx, dy) || 1
      const pull = Math.min(1, dist / 360)
      m.style.setProperty("--lx", `${((dx / dist) * 3.2 * pull).toFixed(2)}px`)
      m.style.setProperty("--ly", `${((dy / dist) * 2.2 * pull).toFixed(2)}px`)
    }
    const onMove = (e: PointerEvent | DragEvent) => {
      x = e.clientX
      y = e.clientY
      if (!frame && !reduce.matches) frame = requestAnimationFrame(look)
    }

    const timers = new Set<number>()
    const later = (fn: () => void, ms: number) => {
      const id = window.setTimeout(() => {
        timers.delete(id)
        fn()
      }, ms)
      timers.add(id)
    }
    const blink = (twice: boolean) => {
      const m = ref.current
      if (!m || reduce.matches || gate.current?.() === false) return
      m.dataset.blink = ""
      later(() => {
        delete m.dataset.blink
        if (twice) later(() => blink(false), 150)
      }, 110)
    }
    const schedule = () =>
      later(
        () => {
          if (!document.hidden) blink(Math.random() < 0.22)
          schedule()
        },
        2600 + Math.random() * 3400
      )
    blinkRef.current = blink

    schedule()
    later(() => blink(true), firstBlink)
    window.addEventListener("pointermove", onMove, { passive: true })
    window.addEventListener("dragover", onMove, { passive: true })
    return () => {
      cancelAnimationFrame(frame)
      timers.forEach((id) => window.clearTimeout(id))
      window.removeEventListener("pointermove", onMove)
      window.removeEventListener("dragover", onMove)
    }
  }, [ref, firstBlink])

  return React.useCallback((twice: boolean) => blinkRef.current(twice), [])
}
