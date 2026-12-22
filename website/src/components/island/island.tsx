import * as React from "react"

import { SITE } from "@/lib/site"
import { cn } from "@/lib/utils"

import "./island.css"
import {
  FETCH,
  LINE,
  PEEKS,
  SIZES,
  TONES,
  TRACKS,
  WAVE,
  clamp,
  fmt,
  fmtMb,
  pillContent,
} from "./island-data"
import {
  IArrowDown,
  IBolt,
  ICamera,
  IClose,
  IDownload,
  IEquals,
  IFile,
  IFolder,
  IKeys,
  ILink,
  IMusic,
  INext,
  IPause,
  IPlay,
  IPrev,
  ISpeaker,
  IText,
  ITimer,
  IWifi,
  Ring,
} from "./island-icons"
import {
  collapsedLayer,
  currentLayer,
  useIsland,
  type ToastKind,
} from "./island-store"
import { MascotFace, useMascotEyes } from "./mascot"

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
function measure(text: string, size = 15) {
  measureCtx ??= document.createElement("canvas").getContext("2d")
  if (!measureCtx) return text.length * size * 0.53
  measureCtx.font = `600 ${size}px "Inter Variable", "Segoe UI", system-ui, sans-serif`
  return measureCtx.measureText(text).width
}

const px = (n: number) => `${n}px`
type Vars = React.CSSProperties & Record<`--${string}`, string | number>

const TOAST_ICON: Record<ToastKind, React.ReactNode> = {
  color: null,
  text: <IText />,
  link: <ILink />,
  math: <IEquals />,
  key: <IKeys />,
}

/** The last non-null value, so a state's content stays put while it fades out. */
function useLast<T>(value: T | null, id: (v: T) => unknown = (v) => v) {
  const [last, setLast] = React.useState(value)
  if (value != null && (last == null || id(value) !== id(last)))
    setLast(value)
  return value ?? last
}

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
    activity && !s.game && (base === "idle" || base === "pill" || base === "timer")
      ? "activity"
      : base
  // Before it boots the island is a zero-height slit at the top edge; anything
  // the visitor does early brings it in straight away.
  const shown = docked ? visible : booted || layer !== "idle"
  const track = TRACKS[s.track]
  const pill = pillContent(s.track, s.pos)
  const split = !s.open && layer === "pill" && !!(s.timer || s.fetch)
  const cap = Math.min(pill.lyric ? 440 : 300, fit.room - (split ? 44 : 0))
  const pillW = clamp(
    Math.ceil(measure(pill.text) + 96),
    150,
    Math.max(150, cap)
  )
  // Keep the last of each, so its text stays put while it fades out
  const act = useLast(activity, (a) => a.key)
  const toast = useLast(s.toast, (t) => t.id)
  const peek = useLast(s.peek?.kind === "summary" ? null : s.peek)
  const summary = useLast(s.peek?.kind === "summary" ? s.peek : null)
  const sized = (w: number, min: number) =>
    clamp(Math.ceil(w), min, Math.max(min, fit.room))
  const actW = act
    ? sized(
        measure(act.label) * 0.94 +
          (act.detail ? measure(act.detail) * 0.87 + 10 : 0) +
          66,
        184
      )
    : SIZES.activity[0]
  const toastW = toast
    ? sized(
        measure(toast.text, 14) +
          (toast.detail ? measure(toast.detail, 13) + 10 : 0) +
          62,
        176
      )
    : 212
  const fetchW = sized(
    measure(FETCH.name, 14) + measure(fmtMb(FETCH.mb), 13) + 74,
    210
  )
  const [w, h, r] = !shown
    ? [64, 0, 0]
    : layer === "pill"
      ? [pillW, 38, 19]
      : layer === "activity"
        ? [actW, 38, 19]
        : layer === "toast"
          ? [toastW, 38, 19]
          : layer === "fetch"
            ? [fetchW, 38, 19]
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
  const message = PEEKS[peek?.kind === "message" ? peek.idx : 0]
  const fetched = s.fetch
    ? Math.min(FETCH.mb, ((s.now - s.fetch.since) / FETCH.ms) * FETCH.mb)
    : FETCH.mb
  const showFull = !!s.fullIn && s.now - s.chargeFrom > 1350
  const d = new Date(s.now)
  const date = `${d.toLocaleDateString("en-GB", { weekday: "short" })}, ${d.toLocaleDateString("en-GB", { day: "numeric", month: "short" })}`
  const clock = `${String(d.getHours()).padStart(2, "0")}:${String(d.getMinutes()).padStart(2, "0")}`

  // Since 0.13 a notification lands with a glow in its app's colour
  const glow =
    shown && layer === "peek" && s.peek
      ? s.peek.kind === "message"
        ? PEEKS[s.peek.idx].color
        : TONES.download
      : shown && layer === "summary"
        ? TONES.accent
        : null
  const glowKey =
    s.peek?.kind === "message" ? `m${s.peekCount}` : (s.peek?.kind ?? "")

  // Skips slide the new title in from the side they came from
  const slide = (n: number) => ({ "--from": px(n * s.dir) }) as Vars
  const slid = s.skipGen > 0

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
      if (docked || st.open || st.peek || st.download || st.toast) return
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
  const blink = useMascotEyes(mascotRef, {
    firstBlink: bootDelay + 800,
    canBlink: () => !current().asleep,
  })
  React.useEffect(() => registerBlink(() => blink(true)), [registerBlink, blink])
  React.useEffect(() => {
    const types = ["pointermove", "keydown", "scroll", "touchstart"]
    for (const type of types)
      window.addEventListener(type, wake, { passive: true })
    return () => {
      for (const type of types) window.removeEventListener(type, wake)
    }
  }, [wake])
  // After chasing a fly or a yawn it blinks, as in the app
  const antic = s.antic?.kind ?? null
  const lastAntic = React.useRef(antic)
  React.useEffect(() => {
    const was = lastAntic.current
    lastAntic.current = antic
    if (!antic && (was === "fly" || was === "yawn")) blink(false)
  }, [antic, blink])

  // ── Pointer and keyboard ──
  const onPointerEnter = (e: React.PointerEvent) => {
    if (e.pointerType === "touch") return
    window.clearTimeout(closeTimer.current)
    if (s.download) return isl.holdDownload(true)
    if (s.peek) return isl.holdPeek(true)
    if (docked || s.open || s.toast || !hoverAllowed()) return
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
    if (s.toast) return isl.runToastAction()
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

  const zoneLabel = s.download
    ? "Dismiss the download note"
    : s.peek
      ? "Dismiss the notification"
      : s.toast
        ? s.toast.action
          ? (s.toast.detail ?? s.toast.text)
          : "Dismiss"
        : docked
          ? "Back to the island demo"
          : s.open
            ? "Close the island"
            : "Open the island"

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
          split && "is-split"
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
        {glow && (
          <i
            key={glowKey}
            className="ai-glow"
            style={{ "--glow": glow } as Vars}
            aria-hidden="true"
          />
        )}
        <div className="ai-bubble" aria-hidden="true">
          {s.timer ? (
            <>
              <Ring className="ai-ring" r={12.5} />
              <span className="ai-bubble-min">
                {Math.max(1, Math.ceil(timerSec / 60))}
              </span>
            </>
          ) : (
            <svg viewBox="0 0 30 30" className="ai-spin">
              <circle cx="15" cy="15" r="11" pathLength={100} />
            </svg>
          )}
        </div>
        <div className="ai-shape" aria-hidden="true" />
        <button
          ref={zoneRef}
          className="ai-zone"
          type="button"
          aria-expanded={docked ? undefined : s.open}
          aria-controls={docked ? undefined : "ai-panel"}
          aria-label={zoneLabel}
          onClick={onZoneClick}
        />

        <div {...layerProps("idle", 184, 38)}>
          <MascotFace
            ref={mascotRef}
            happy={happy}
            asleep={s.asleep || sleepy}
            surprised={s.now < s.surpriseUntil}
            antic={sleepy ? null : antic}
            mood={s.mood}
          />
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
          <span
            key={`p${s.skipGen}`}
            className={cn("ai-pill-text", slid && "ai-slide ai-slide--keep")}
            style={slide(14)}
          >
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

        {/* Since 0.13: a ring fills to the battery level, the bolt pulses,
            then the label says when it'll be full */}
        <div {...layerProps("charge", 236, 38)}>
          <span className="ai-charge-ring" aria-hidden="true">
            <svg key={s.chargeFrom} viewBox="0 0 22 22">
              <circle className="ai-charge-track" cx="11" cy="11" r="9.3" />
              <circle
                className="ai-charge-bar"
                cx="11"
                cy="11"
                r="9.3"
                pathLength={100}
                style={{ "--pct": s.battery.level } as Vars}
              />
            </svg>
            <IBolt key={`b${s.chargeFrom}`} className="ai-charge-bolt" />
          </span>
          <span className={cn("ai-charge-label", showFull && "is-out")}>
            Charging · {s.battery.level}%
          </span>
          {s.fullIn && (
            <span
              className={cn("ai-charge-label ai-charge-full", showFull && "is-in")}
            >
              {s.fullIn}
            </span>
          )}
        </div>

        <div {...layerProps("volume", 236, 38)}>
          <ISpeaker className="ai-vol-ico" />
          <span className="ai-vol">
            <i className="ai-vol-fill" />
          </span>
          <span className="ai-vol-num">{s.vol}</span>
        </div>

        <div {...layerProps("line", 160, 12)} />

        <div {...layerProps("fetch", layer === "fetch" ? w : fetchW, 38)}>
          <span className="ai-fetch-ico" aria-hidden="true">
            <svg viewBox="0 0 30 30" className="ai-spin">
              <circle cx="15" cy="15" r="12" pathLength={100} />
            </svg>
            <IArrowDown />
          </span>
          <span className="ai-fetch-name">{FETCH.name}</span>
          <span className="ai-fetch-size">{fmtMb(fetched)}</span>
        </div>

        <div {...layerProps("toast", layer === "toast" ? w : toastW, 38)}>
          {toast && (
            <span key={toast.id} className="ai-toast-row">
              {toast.swatch ? (
                <i
                  className="ai-toast-swatch"
                  style={{ background: toast.swatch }}
                  aria-hidden="true"
                />
              ) : (
                <span className="ai-toast-ico" aria-hidden="true">
                  {TOAST_ICON[toast.kind]}
                </span>
              )}
              <span className="ai-toast-text">{toast.text}</span>
              {toast.detail && (
                <span className="ai-toast-detail">{toast.detail}</span>
              )}
            </span>
          )}
        </div>

        <div {...layerProps("peek", 384, 64)}>
          {peek?.kind === "file" ? (
            <>
              <span className="ai-file-icon" aria-hidden="true">
                <IFile />
              </span>
              <span className="ai-peek-title ai-file-text">{FETCH.name}</span>
              <span className="ai-peek-body ai-file-text">
                {fmtMb(FETCH.mb)} · Click to show in folder
              </span>
            </>
          ) : (
            <>
              <span
                className="ai-peek-avatar"
                style={{ background: message.color, color: message.ink }}
                aria-hidden="true"
              >
                {message.who[0]}
              </span>
              <span className="ai-peek-title">{message.who}</span>
              <span className="ai-peek-when">{message.app} · now</span>
              <span className="ai-peek-body">{message.text}</span>
            </>
          )}
          <button
            className="ai-peek-close ai-tap"
            type="button"
            aria-label="Dismiss notification"
            onClick={isl.dismissPeek}
          >
            <IClose />
          </button>
        </div>

        <div {...layerProps("summary", 384, 72)}>
          <span className="ai-sum-face" aria-hidden="true">
            <svg viewBox="0 0 62 24">
              <path d="M16 14.5l4-5 4 5M38 14.5l4-5 4 5" />
            </svg>
          </span>
          <span className="ai-sum-caption">{summary?.kind === "summary" && summary.caption}</span>
          <span className="ai-sum-title">{summary?.kind === "summary" && summary.title}</span>
          <span className="ai-sum-body">{summary?.kind === "summary" && summary.body}</span>
          <button
            className="ai-peek-close ai-tap"
            type="button"
            aria-label="Dismiss the summary"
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
                <img
                  key={`a${s.skipGen}`}
                  className={cn(slid && "ai-art-slide")}
                  style={slide(12)}
                  src={track.art}
                  alt=""
                  width={96}
                  height={96}
                />
              </div>
              <p
                key={`t${s.skipGen}`}
                className={cn("ai-title", slid && "ai-slide")}
                style={slide(18)}
              >
                {track.title}
              </p>
              <p
                key={`s${s.skipGen}`}
                className={cn("ai-sub", slid && "ai-slide ai-slide--late")}
                style={slide(18)}
              >
                {track.sub}
              </p>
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
