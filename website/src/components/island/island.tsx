import * as React from "react"

import { SITE } from "@/lib/site"
import { cn } from "@/lib/utils"

import "./island.css"
import {
  LINE,
  PEEKS,
  SIZES,
  TRACKS,
  WAVE,
  clamp,
  fmt,
  pillContent,
} from "./island-data"
import {
  IBolt,
  ICamera,
  IClose,
  IDownload,
  IFolder,
  IMusic,
  INext,
  IPause,
  IPlay,
  IPrev,
  ISpeaker,
  ITimer,
  IWifi,
  Ring,
} from "./island-icons"
import { collapsedLayer, currentLayer, useIsland } from "./island-store"

export type TourTab = "music" | "camera" | "shelf" | "focus"

/** What the docked island shows for the part of the page in view. */
export type Activity = {
  key: string
  icon: React.ReactNode
  label: string
  detail?: string
}

const INSTALLER = `Aster-Setup-${SITE.version}.exe`

let measureCtx: CanvasRenderingContext2D | null = null
function measure(text: string) {
  measureCtx ??= document.createElement("canvas").getContext("2d")
  if (!measureCtx) return text.length * 8
  measureCtx.font =
    '600 15px "Inter Variable", "Segoe UI", system-ui, sans-serif'
  return measureCtx.measureText(text).width
}

const px = (n: number) => `${n}px`
type Vars = React.CSSProperties & Record<`--${string}`, string | number>

const DOCK: {
  tab: Exclude<TourTab, "music">
  label: string
  Icon: typeof ICamera
}[] = [
  { tab: "camera", label: "Camera", Icon: ICamera },
  { tab: "shelf", label: "Shelf", Icon: IFolder },
  { tab: "focus", label: "Focus", Icon: ITimer },
]

/**
 * The live island: one black shape that springs between the app's real sizes.
 * It hangs from the top edge of its positioned parent and scales down to fit it.
 */
export function Island({
  onTour,
  bootDelay = 0,
  docked = false,
  visible = true,
  activity = null,
  sleepy = false,
  onDockedClick,
}: {
  onTour?: (tab: TourTab) => void
  /** Wait this long (ms) before the island drops in from the top edge. */
  bootDelay?: number
  /**
   * The copy that hangs from the top of the window while the page scrolls.
   * It mirrors the demo's state but never opens into the panel.
   */
  docked?: boolean
  /** Docked only: false tucks it into the top edge. */
  visible?: boolean
  /** Docked only: shown instead of the idle mascot, the music or the timer. */
  activity?: Activity | null
  /** Docked only: the mascot sleeps (at the bottom of the page). */
  sleepy?: boolean
  onDockedClick?: () => void
}) {
  const isl = useIsland()
  const {
    state: s,
    setOpen,
    current,
    wake,
    wheel,
    registerBlink,
    pauseHover,
    hoverAllowed,
  } = isl

  const rootRef = React.useRef<HTMLDivElement>(null)
  const zoneRef = React.useRef<HTMLButtonElement>(null)
  const panelRef = React.useRef<HTMLDivElement>(null)
  const playRef = React.useRef<HTMLButtonElement>(null)
  const mascotRef = React.useRef<HTMLDivElement>(null)
  const openTimer = React.useRef(0)
  const closeTimer = React.useRef(0)

  const [fit, setFit] = React.useState({ k: 1, room: 440 })
  const [, setFontGen] = React.useState(0)
  const [booted, setBooted] = React.useState(
    () =>
      bootDelay <= 0 ||
      window.matchMedia("(prefers-reduced-motion: reduce)").matches
  )

  // ── What to show, and how big ──
  const base = docked ? collapsedLayer(s) : currentLayer(s)
  const layer =
    activity && (base === "idle" || base === "pill" || base === "timer")
      ? "activity"
      : base
  // Before it boots the island is a zero-height slit at the top edge; anything
  // the visitor does early brings it in straight away.
  const shown = docked ? visible : booted || layer !== "idle"
  const track = TRACKS[s.track]
  const pill = pillContent(s.track, s.pos)
  const cap = Math.min(pill.lyric ? 440 : 300, fit.room - (s.timer ? 44 : 0))
  const pillW = clamp(
    Math.ceil(measure(pill.text) + 96),
    150,
    Math.max(150, cap)
  )
  // Keep the last activity, so its text stays put while it fades out
  const [act, setAct] = React.useState(activity)
  if (activity && activity.key !== act?.key) setAct(activity)
  const actW = act
    ? clamp(
        Math.ceil(
          measure(act.label) * 0.94 +
            (act.detail ? measure(act.detail) * 0.87 + 10 : 0) +
            66
        ),
        184,
        Math.max(184, fit.room)
      )
    : SIZES.activity[0]
  const [w, h, r] = !shown
    ? [64, 0, 0]
    : layer === "pill"
      ? [pillW, 38, 19]
      : layer === "activity"
        ? [actW, 38, 19]
        : SIZES[layer]

  // Grow and shrink use different springs, so remember which way we went.
  const [geom, setGeom] = React.useState({
    w,
    h,
    dir: "grow" as "grow" | "shrink",
  })
  if (geom.w !== w || geom.h !== h) {
    setGeom({ w, h, dir: w * h >= geom.w * geom.h ? "grow" : "shrink" })
  }

  // The sing-along line fills over what's left of it; a new key restarts it.
  const litKey = `${pill.key}|${s.seekGen}|${s.playing}`
  const [lit, setLit] = React.useState({ key: "", left: 0 })
  if (lit.key !== litKey) {
    setLit({
      key: litKey,
      left: Math.max(0.2, pill.start + LINE * 0.85 - s.pos),
    })
  }

  const happy = s.now < s.happyUntil
  const timerLeft = s.timer ? Math.max(0, s.timer.end - s.now) : 0
  const timerSec = Math.ceil(timerLeft / 1000)
  const peek = PEEKS[(s.peekCount - 1 + PEEKS.length) % PEEKS.length]
  const d = new Date(s.now)
  const date = `${d.toLocaleDateString("en-GB", { weekday: "short" })}, ${d.toLocaleDateString("en-GB", { day: "numeric", month: "short" })}`
  const clock = `${String(d.getHours()).padStart(2, "0")}:${String(d.getMinutes()).padStart(2, "0")}`

  const close = React.useCallback(() => {
    if (panelRef.current?.contains(document.activeElement))
      zoneRef.current?.focus({ preventScroll: true })
    setOpen(false)
  }, [setOpen])

  React.useEffect(() => {
    if (booted) return
    const id = window.setTimeout(() => setBooted(true), bootDelay)
    return () => window.clearTimeout(id)
  }, [booted, bootDelay])

  // ── Fit the stage ──
  React.useEffect(() => {
    const parent = rootRef.current?.parentElement
    if (!parent) return
    const ro = new ResizeObserver(([entry]) => {
      const width = entry.contentRect.width
      const k = Math.min(1, Math.max(0.4, (width - 24) / 500))
      setFit({
        k: Math.round(k * 1000) / 1000,
        room: Math.max(150, (width - 48) / k),
      })
    })
    ro.observe(parent)
    return () => ro.disconnect()
  }, [])

  // Re-measure the pill once Inter has loaded.
  React.useEffect(() => {
    document.fonts
      ?.load('600 15px "Inter Variable"')
      .then(() => setFontGen((g) => g + 1))
  }, [])

  // ── Outside clicks, Escape, and the wheel ──
  React.useEffect(() => {
    const root = rootRef.current
    if (!root) return
    const onDown = (e: PointerEvent) => {
      if (current().open && !root.contains(e.target as Node)) close()
    }
    const onKey = (e: KeyboardEvent) => {
      if (e.key === "Escape" && current().open) {
        close()
        zoneRef.current?.focus({ preventScroll: true })
      }
    }
    // Scroll over the island to change the volume, as in the app.
    const onWheel = (e: WheelEvent) => {
      const st = current()
      if (docked || st.open || st.peek || st.download) return
      e.preventDefault()
      wheel(e.deltaY < 0)
    }
    document.addEventListener("pointerdown", onDown)
    document.addEventListener("keydown", onKey)
    root.addEventListener("wheel", onWheel, { passive: false })
    return () => {
      document.removeEventListener("pointerdown", onDown)
      document.removeEventListener("keydown", onKey)
      root.removeEventListener("wheel", onWheel)
      window.clearTimeout(openTimer.current)
      window.clearTimeout(closeTimer.current)
    }
  }, [close, current, docked, wheel])

  // ── The mascot: looks at the cursor, blinks, dozes off, wakes up ──
  React.useEffect(() => {
    const reduce = window.matchMedia("(prefers-reduced-motion: reduce)")
    let frame = 0
    let x = 0
    let y = 0
    const look = () => {
      frame = 0
      const m = mascotRef.current
      if (!m) return
      const b = m.getBoundingClientRect()
      const dx = x - (b.left + b.width / 2)
      const dy = y - (b.top + b.height / 2)
      const dist = Math.hypot(dx, dy) || 1
      const k = Math.min(1, dist / 360)
      m.style.setProperty("--lx", `${((dx / dist) * 3.2 * k).toFixed(2)}px`)
      m.style.setProperty("--ly", `${((dy / dist) * 2.2 * k).toFixed(2)}px`)
    }
    const onMove = (e: PointerEvent) => {
      x = e.clientX
      y = e.clientY
      wake()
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
      const m = mascotRef.current
      if (!m || reduce.matches || current().asleep) return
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

    schedule()
    later(() => blink(true), bootDelay + 800)
    const unregister = registerBlink(() => blink(true))
    window.addEventListener("pointermove", onMove, { passive: true })
    for (const type of ["keydown", "scroll", "touchstart"])
      window.addEventListener(type, wake, { passive: true })
    return () => {
      cancelAnimationFrame(frame)
      timers.forEach((id) => window.clearTimeout(id))
      unregister()
      window.removeEventListener("pointermove", onMove)
      for (const type of ["keydown", "scroll", "touchstart"])
        window.removeEventListener(type, wake)
    }
  }, [bootDelay, current, registerBlink, wake])

  // ── Pointer and keyboard ──
  const onPointerEnter = (e: React.PointerEvent) => {
    if (e.pointerType === "touch") return
    window.clearTimeout(closeTimer.current)
    if (s.download) return isl.holdDownload(true)
    if (s.peek) return isl.holdPeek(true)
    if (docked || s.open || !hoverAllowed()) return
    openTimer.current = window.setTimeout(() => setOpen(true, "pointer"), 110)
  }
  const onPointerLeave = (e: React.PointerEvent) => {
    if (e.pointerType === "touch") return
    window.clearTimeout(openTimer.current)
    if (s.download) return isl.holdDownload(false)
    if (s.peek) return isl.holdPeek(false)
    if (s.open && s.openedBy !== "key")
      closeTimer.current = window.setTimeout(close, 380)
  }
  const onZoneClick = (e: React.MouseEvent) => {
    const byKey = e.detail === 0
    if (s.download) return isl.dismissDownload()
    if (s.peek) return isl.dismissPeek()
    if (docked) return onDockedClick?.()
    if (!s.open) {
      setOpen(true, byKey ? "key" : "pointer")
      if (byKey)
        window.setTimeout(
          () => playRef.current?.focus({ preventScroll: true }),
          80
        )
    } else if (byKey) {
      close()
    }
  }
  const onBlur = (e: React.FocusEvent) => {
    if (
      s.open &&
      s.openedBy === "key" &&
      !rootRef.current?.contains(e.relatedTarget as Node | null)
    )
      close()
  }
  const goTour = (tab: TourTab) => {
    pauseHover(1500)
    close()
    onTour?.(tab)
  }

  const on = (name: typeof layer) => shown && name === layer
  const layerProps = (
    name: typeof layer,
    lw: number,
    lh: number,
    extra?: string
  ) => ({
    className: cn("ai-layer", `ai-layer--${name}`, on(name) && "is-on", extra),
    inert: !on(name),
    style: { "--lw": px(lw), "--lh": px(lh) } as Vars,
  })

  const rootStyle: Vars = {
    "--w": px(w),
    "--h": px(h),
    "--r": px(r),
    "--k": fit.k,
    "--vol": s.vol / 100,
    "--batt": s.battery.level / 100,
    "--prog": (s.pos / track.dur).toFixed(4),
    "--tpct": s.timer ? ((timerLeft / s.timer.total) * 100).toFixed(2) : 100,
  }

  return (
    <>
      <div
        ref={rootRef}
        className={cn(
          "ai",
          s.open && !docked && "is-open",
          docked && "is-docked",
          s.playing && "is-playing",
          s.plugged && "is-charging",
          !s.open && layer === "pill" && s.timer && "is-split"
        )}
        data-dir={geom.dir}
        style={rootStyle}
        role="region"
        aria-label={
          docked ? "Aster island, following the page" : "Aster island demo"
        }
        onPointerEnter={onPointerEnter}
        onPointerLeave={onPointerLeave}
        onBlur={onBlur}
      >
        <div className="ai-bubble" aria-hidden="true">
          <Ring className="ai-ring" r={12.5} />
          <span className="ai-bubble-min">
            {Math.max(1, Math.ceil(timerSec / 60))}
          </span>
        </div>
        <div className="ai-shape" aria-hidden="true" />
        <button
          ref={zoneRef}
          className="ai-zone"
          type="button"
          aria-expanded={docked ? undefined : s.open}
          aria-controls={docked ? undefined : "ai-panel"}
          aria-label={
            docked
              ? "Back to the island demo"
              : s.open
                ? "Close the island"
                : "Open the island"
          }
          onClick={onZoneClick}
        />

        <div {...layerProps("idle", 184, 38)}>
          <div
            ref={mascotRef}
            className={cn(
              "ai-mascot",
              happy && "is-happy",
              (s.asleep || sleepy) && !happy && "is-asleep"
            )}
          >
            <i className="ai-eye ai-eye--l" />
            <i className="ai-eye ai-eye--r" />
            <svg className="ai-lids" viewBox="0 0 62 24" aria-hidden="true">
              <path d="M15.5 12.5q4.5 4 9 0M37.5 12.5q4.5 4 9 0" />
            </svg>
            <svg className="ai-smile" viewBox="0 0 62 24" aria-hidden="true">
              <path d="M16 14.5l4-5 4 5M38 14.5l4-5 4 5" />
            </svg>
            <i className="ai-blush ai-blush--l" />
            <i className="ai-blush ai-blush--r" />
            <span className="ai-z" aria-hidden="true">
              z
            </span>
          </div>
        </div>

        <div
          {...layerProps(
            "pill",
            layer === "pill" ? w : pillW,
            38,
            pill.lyric ? "is-lyric" : undefined
          )}
        >
          <img
            className="ai-pill-art"
            src={track.art}
            alt=""
            width={24}
            height={24}
          />
          <span className="ai-pill-text">
            <span className="ai-pill-base">{pill.text}</span>
            <span
              key={lit.key}
              className="ai-pill-lit"
              aria-hidden="true"
              style={{
                animation:
                  pill.lyric && s.playing
                    ? `ai-lit ${lit.left.toFixed(2)}s linear forwards`
                    : "none",
              }}
            >
              {pill.lyric ? pill.text : ""}
            </span>
          </span>
          <span className="ai-eq" aria-hidden="true">
            <i />
            <i />
            <i />
            <i />
          </span>
        </div>

        <div {...layerProps("timer", 196, 38)}>
          <Ring className="ai-ring ai-ring--sm" r={11.5} />
          <span className="ai-timer-label">Focus</span>
          <span className="ai-timer-time">{fmt(timerSec)}</span>
        </div>

        <div {...layerProps("charge", 236, 38)}>
          <span className="ai-batt ai-batt--big" aria-hidden="true">
            <i className="ai-batt-fill" />
            <IBolt className="ai-batt-bolt" />
          </span>
          <span className="ai-charge-label">Charging</span>
          <span className="ai-charge-pct">{s.battery.level}%</span>
        </div>

        <div {...layerProps("volume", 236, 38)}>
          <ISpeaker className="ai-vol-ico" />
          <span className="ai-vol">
            <i className="ai-vol-fill" />
          </span>
          <span className="ai-vol-num">{s.vol}</span>
        </div>

        <div {...layerProps("peek", 384, 64)}>
          <span className="ai-peek-avatar" aria-hidden="true">
            {peek.who[0]}
          </span>
          <span className="ai-peek-title">{peek.who}</span>
          <span className="ai-peek-when">now</span>
          <span className="ai-peek-body">{peek.text}</span>
          <button
            className="ai-peek-close ai-tap"
            type="button"
            aria-label="Dismiss notification"
            onClick={isl.dismissPeek}
          >
            <IClose />
          </button>
        </div>

        <div {...layerProps("download", 384, 64)}>
          <span className="ai-dl-icon" aria-hidden="true">
            <svg viewBox="0 0 44 44" className="ai-dl-ring">
              <circle cx="22" cy="22" r="20" pathLength={100} />
            </svg>
            <IDownload />
          </span>
          <span className="ai-peek-title">{INSTALLER}</span>
          <span className="ai-peek-when">{SITE.installerSize}</span>
          <span className="ai-peek-body">Download started</span>
          <button
            className="ai-peek-close ai-tap"
            type="button"
            aria-label="Dismiss"
            onClick={isl.dismissDownload}
          >
            <IClose />
          </button>
        </div>

        <div {...layerProps("steps", 384, 116)}>
          <p className="ai-steps-title">Next, install it</p>
          <ol className="ai-steps">
            <li>
              Open <b>{INSTALLER}</b> from Downloads
            </li>
            <li>
              SmartScreen? <b>More info</b> → <b>Run anyway</b>
            </li>
            <li>Then hover the top of your screen</li>
          </ol>
          <button
            className="ai-peek-close ai-steps-close ai-tap"
            type="button"
            aria-label="Dismiss the install steps"
            onClick={isl.dismissDownload}
          >
            <IClose />
          </button>
        </div>

        <div {...layerProps("activity", layer === "activity" ? w : actW, 38)}>
          <span className="ai-act-ico" aria-hidden="true">
            {act?.icon}
          </span>
          <span className="ai-act-label">{act?.label}</span>
          {act?.detail && <span className="ai-act-detail">{act.detail}</span>}
        </div>

        {!docked && (
          <div ref={panelRef} id="ai-panel" {...layerProps("panel", 500, 252)}>
            <div className="ai-status">
              <span>{date}</span>
              <span className="ai-status-time">{clock}</span>
              <i className="ai-lens" aria-hidden="true" />
              <span className="ai-status-end">
                <span
                  className="ai-water"
                  role="img"
                  aria-label="Water, 5 of 8 glasses"
                >
                  {Array.from({ length: 8 }, (_, i) => (
                    <i key={i} />
                  ))}
                </span>
                <span className="ai-water-num" aria-hidden="true">
                  5/8
                </span>
                <ISpeaker className="ai-ico" />
                <IWifi className="ai-ico" />
                <span className="ai-batt" aria-hidden="true">
                  <i className="ai-batt-fill" />
                  <IBolt className="ai-batt-bolt" />
                </span>
                <span className="ai-status-pct">{s.battery.level}%</span>
              </span>
            </div>

            <div className="ai-music">
              <div className="ai-art">
                <i className="ai-vinyl" aria-hidden="true" />
                <img src={track.art} alt="" width={96} height={96} />
              </div>
              <p className="ai-title">{track.title}</p>
              <p className="ai-sub">{track.sub}</p>
              <div className="ai-wave">
                <span className="ai-bars" aria-hidden="true">
                  {WAVE.map((hh, i) => (
                    <i key={i} style={{ height: hh }} />
                  ))}
                </span>
                <span className="ai-bars ai-bars--lit" aria-hidden="true">
                  {WAVE.map((hh, i) => (
                    <i key={i} style={{ height: hh }} />
                  ))}
                </span>
                <input
                  className="ai-seek ai-tap"
                  type="range"
                  min={0}
                  max={track.dur}
                  step={1}
                  value={Math.floor(s.pos)}
                  aria-label="Seek"
                  aria-valuetext={`${fmt(s.pos)} of ${fmt(track.dur)}`}
                  onChange={(e) => isl.seek(Number(e.currentTarget.value))}
                />
              </div>
              <div className="ai-ctrl">
                <button
                  className="ai-btn ai-tap"
                  type="button"
                  aria-label="Previous track"
                  onClick={isl.prev}
                >
                  <IPrev />
                </button>
                <button
                  ref={playRef}
                  className="ai-btn ai-btn--play ai-tap"
                  type="button"
                  aria-label={s.playing ? "Pause" : "Play"}
                  onClick={isl.togglePlay}
                >
                  {s.playing ? <IPause /> : <IPlay />}
                </button>
                <button
                  className="ai-btn ai-tap"
                  type="button"
                  aria-label="Next track"
                  onClick={isl.next}
                >
                  <INext />
                </button>
              </div>
            </div>

            <div className="ai-foot">
              <span className="ai-time">
                {fmt(s.pos)} / {fmt(track.dur)}
              </span>
              <nav className="ai-dock" aria-label="Island tabs">
                <button
                  className="ai-tab is-active ai-tap"
                  type="button"
                  aria-current="true"
                >
                  <IMusic />
                  Music
                </button>
                {DOCK.map(({ tab, label, Icon }) => (
                  <button
                    key={tab}
                    className="ai-tab ai-tap"
                    type="button"
                    aria-label={`${label}, see it in the tour`}
                    onClick={() => goTour(tab)}
                  >
                    <Icon />
                    {label}
                  </button>
                ))}
              </nav>
            </div>
          </div>
        )}
      </div>
      {!docked && (
        <p className="sr-only" aria-live="polite">
          <span key={s.msgId}>{s.msg}</span>
        </p>
      )}
    </>
  )
}
