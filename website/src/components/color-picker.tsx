import * as React from "react"

import { useIsland } from "@/components/island/island-store"
import { copyText } from "@/lib/clipboard"
import { cn } from "@/lib/utils"

const CELLS = 11
const CELL = 11
const LOUPE = CELLS * CELL
const ART = ["/art/peak.webp", "/art/dunes.webp", "/art/cloud.webp"]
// The island's own colours, so they can be picked exactly
const SWATCHES = ["#F6A6C8", "#32D74B", "#4FA3FF", "#F5B85C", "#7983F5"]

const hex2 = (n: number) => n.toString(16).padStart(2, "0")

/** A made-up desktop to pick from: an evening wallpaper, a few album covers. */
function paint(
  ctx: CanvasRenderingContext2D,
  w: number,
  h: number,
  art: HTMLImageElement[]
) {
  const sky = ctx.createLinearGradient(0, 0, 0, h)
  sky.addColorStop(0, "#2D2A5A")
  sky.addColorStop(0.42, "#7B4B8F")
  sky.addColorStop(0.72, "#E98B9B")
  sky.addColorStop(1, "#FFC48C")
  ctx.fillStyle = sky
  ctx.fillRect(0, 0, w, h)

  const sx = w * 0.22
  const sy = h * 0.72
  const sr = Math.min(w, h) * 0.42
  const sun = ctx.createRadialGradient(sx, sy, 0, sx, sy, sr)
  sun.addColorStop(0, "#FFF3CF")
  sun.addColorStop(0.18, "#FFD98F")
  sun.addColorStop(1, "rgba(255, 196, 140, 0)")
  ctx.fillStyle = sun
  ctx.fillRect(0, 0, w, h)

  ctx.fillStyle = "#5A3263"
  ctx.beginPath()
  ctx.moveTo(0, h * 0.8)
  ctx.quadraticCurveTo(w * 0.25, h * 0.6, w * 0.5, h * 0.79)
  ctx.quadraticCurveTo(w * 0.75, h * 0.96, w, h * 0.74)
  ctx.lineTo(w, h)
  ctx.lineTo(0, h)
  ctx.fill()
  ctx.fillStyle = "#35203F"
  ctx.beginPath()
  ctx.moveTo(0, h * 0.93)
  ctx.quadraticCurveTo(w * 0.35, h * 0.79, w * 0.62, h * 0.92)
  ctx.quadraticCurveTo(w * 0.85, h * 1.02, w, h * 0.88)
  ctx.lineTo(w, h)
  ctx.lineTo(0, h)
  ctx.fill()

  const gap = 12
  const s = Math.max(40, Math.min(92, h * 0.36, (w * 0.58 - gap * 2) / 3))
  const x0 = w - (s * 3 + gap * 2) - Math.max(14, w * 0.05)
  const y0 = h * 0.13
  const round = (x: number, y: number, size: number, r: number) => {
    ctx.beginPath()
    if (ctx.roundRect) ctx.roundRect(x, y, size, size, r)
    else ctx.rect(x, y, size, size)
  }
  art.forEach((img, i) => {
    if (!img.complete || !img.naturalWidth) return
    const x = x0 + i * (s + gap)
    ctx.save()
    ctx.shadowColor = "rgba(20, 10, 30, 0.45)"
    ctx.shadowBlur = 18
    ctx.shadowOffsetY = 8
    round(x, y0, s, 12)
    ctx.fillStyle = "#1c1424"
    ctx.fill()
    ctx.restore()
    ctx.save()
    round(x, y0, s, 12)
    ctx.clip()
    ctx.drawImage(img, x, y0, s, s)
    ctx.restore()
  })

  const r = Math.max(7, Math.min(10, s / 9))
  SWATCHES.forEach((c, i) => {
    ctx.beginPath()
    ctx.arc(x0 + r + i * (r * 2 + 9), y0 + s + 16 + r, r, 0, Math.PI * 2)
    ctx.fillStyle = c
    ctx.fill()
  })
}

/**
 * The 0.13 colour picker, on a pretend desktop: a loupe follows the pointer
 * (or the arrow keys) and a click copies the hex code. The island then offers
 * rgb, like the app's toast.
 */
export function ColorPicker({ className }: { className?: string }) {
  const { toast } = useIsland()
  const wrap = React.useRef<HTMLDivElement>(null)
  const canvas = React.useRef<HTMLCanvasElement>(null)
  const loupe = React.useRef<HTMLCanvasElement>(null)
  const [size, setSize] = React.useState({ w: 0, h: 0 })
  const [loaded, setLoaded] = React.useState(0)
  const [pos, setPos] = React.useState<{ x: number; y: number } | null>(null)
  const [color, setColor] = React.useState({ hex: "#000000", rgb: "" })
  const [focused, setFocused] = React.useState(false)
  const art = React.useMemo(
    () =>
      ART.map((src) => {
        const img = new Image()
        img.src = src
        return img
      }),
    []
  )

  React.useEffect(() => {
    const done = () => setLoaded((n) => n + 1)
    art.forEach((img) => {
      if (img.complete) done()
      else img.addEventListener("load", done, { once: true })
    })
    return () => art.forEach((img) => img.removeEventListener("load", done))
  }, [art])

  React.useEffect(() => {
    const el = wrap.current
    if (!el) return
    const ro = new ResizeObserver(([entry]) => {
      const { width, height } = entry.contentRect
      setSize({ w: Math.round(width), h: Math.round(height) })
    })
    ro.observe(el)
    return () => ro.disconnect()
  }, [])

  const dpr = Math.min(2, window.devicePixelRatio || 1)

  React.useEffect(() => {
    const c = canvas.current
    const ctx = c?.getContext("2d", { willReadFrequently: true })
    if (!c || !ctx || !size.w || !size.h) return
    c.width = Math.round(size.w * dpr)
    c.height = Math.round(size.h * dpr)
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0)
    paint(ctx, size.w, size.h, art)
  }, [size, dpr, art, loaded])

  // Magnify the pixels around the point, and read the one in the middle
  React.useEffect(() => {
    const c = canvas.current
    const l = loupe.current
    const ctx = c?.getContext("2d", { willReadFrequently: true })
    const lctx = l?.getContext("2d")
    if (!pos || !c || !l || !ctx || !lctx || !size.w) return
    const cx = Math.round(pos.x * dpr)
    const cy = Math.round(pos.y * dpr)
    const half = (CELLS - 1) / 2
    const data = ctx.getImageData(cx - half, cy - half, CELLS, CELLS).data
    l.width = LOUPE * dpr
    l.height = LOUPE * dpr
    lctx.setTransform(dpr, 0, 0, dpr, 0, 0)
    lctx.fillStyle = "#111"
    lctx.fillRect(0, 0, LOUPE, LOUPE)
    for (let i = 0; i < CELLS * CELLS; i++) {
      const a = data[i * 4 + 3]
      if (!a) continue
      lctx.fillStyle = `rgb(${data[i * 4]}, ${data[i * 4 + 1]}, ${data[i * 4 + 2]})`
      lctx.fillRect((i % CELLS) * CELL, Math.floor(i / CELLS) * CELL, CELL, CELL)
    }
    lctx.strokeStyle = "rgba(0, 0, 0, 0.14)"
    lctx.lineWidth = 1
    for (let i = 1; i < CELLS; i++) {
      lctx.beginPath()
      lctx.moveTo(i * CELL + 0.5, 0)
      lctx.lineTo(i * CELL + 0.5, LOUPE)
      lctx.moveTo(0, i * CELL + 0.5)
      lctx.lineTo(LOUPE, i * CELL + 0.5)
      lctx.stroke()
    }
    const mid = half * CELL
    lctx.lineWidth = 3
    lctx.strokeStyle = "rgba(0, 0, 0, 0.55)"
    lctx.strokeRect(mid - 0.5, mid - 0.5, CELL + 1, CELL + 1)
    lctx.lineWidth = 1.5
    lctx.strokeStyle = "#fff"
    lctx.strokeRect(mid - 0.5, mid - 0.5, CELL + 1, CELL + 1)

    const k = (half * CELLS + half) * 4
    const [r, g, b] = [data[k], data[k + 1], data[k + 2]]
    setColor({
      hex: `#${hex2(r)}${hex2(g)}${hex2(b)}`.toUpperCase(),
      rgb: `rgb(${r}, ${g}, ${b})`,
    })
  }, [pos, size, dpr, loaded])

  /** Copies the colour under the point, read straight from the canvas. */
  const pick = (at: { x: number; y: number } | null) => {
    const ctx = canvas.current?.getContext("2d", { willReadFrequently: true })
    if (!at || !ctx) return
    const [r, g, b] = ctx.getImageData(
      Math.round(at.x * dpr),
      Math.round(at.y * dpr),
      1,
      1
    ).data
    const hex = `#${hex2(r)}${hex2(g)}${hex2(b)}`.toUpperCase()
    const rgb = `rgb(${r}, ${g}, ${b})`
    copyText(hex)
    if (!window.matchMedia("(prefers-reduced-motion: reduce)").matches)
      loupe.current?.animate([{ scale: 1 }, { scale: 0.9 }, { scale: 1 }], {
        duration: 260,
        easing: "ease-out",
      })
    toast({
      kind: "color",
      text: `${hex} copied`,
      detail: "Copy as rgb",
      swatch: hex,
      action: { type: "copy", text: rgb, done: `Copied ${rgb}` },
    })
  }

  const clampPos = (x: number, y: number) => ({
    x: Math.min(size.w - 1, Math.max(0, x)),
    y: Math.min(size.h - 1, Math.max(0, y)),
  })

  const onKeyDown = (e: React.KeyboardEvent) => {
    const step = e.shiftKey ? 10 : 1
    const at = pos ?? { x: size.w / 2, y: size.h / 2 }
    const move: Record<string, [number, number]> = {
      ArrowLeft: [-step, 0],
      ArrowRight: [step, 0],
      ArrowUp: [0, -step],
      ArrowDown: [0, step],
    }
    if (move[e.key]) {
      e.preventDefault()
      setPos(clampPos(at.x + move[e.key][0], at.y + move[e.key][1]))
    } else if (e.key === "Enter" || e.key === " ") {
      e.preventDefault()
      pick(pos ?? at)
    }
  }

  // The loupe sits up and to the right of the point, flipped near the edges
  const gap = 18
  const loupeH = LOUPE + 30
  const left = pos
    ? pos.x + gap + LOUPE > size.w
      ? pos.x - gap - LOUPE
      : pos.x + gap
    : 0
  const top = pos
    ? pos.y - gap - loupeH < 0
      ? Math.min(size.h - loupeH, pos.y + gap)
      : pos.y - gap - loupeH
    : 0

  return (
    <div
      ref={wrap}
      tabIndex={0}
      role="application"
      aria-roledescription="color picker"
      aria-label="Pick a color from this pretend desktop. Arrow keys move the loupe, Shift moves it faster, Enter copies the color."
      className={cn(
        "relative cursor-crosshair overflow-hidden outline-none focus-visible:ring-3 focus-visible:ring-ring/50 focus-visible:ring-inset",
        className
      )}
      onPointerMove={(e) => {
        const b = e.currentTarget.getBoundingClientRect()
        setPos(clampPos(e.clientX - b.left, e.clientY - b.top))
      }}
      onPointerDown={(e) => {
        const b = e.currentTarget.getBoundingClientRect()
        setPos(clampPos(e.clientX - b.left, e.clientY - b.top))
      }}
      onPointerLeave={(e) => {
        if (e.pointerType === "mouse" && !focused) setPos(null)
      }}
      onClick={(e) => {
        const b = e.currentTarget.getBoundingClientRect()
        const at = clampPos(e.clientX - b.left, e.clientY - b.top)
        setPos(at)
        pick(at)
      }}
      onKeyDown={onKeyDown}
      onFocus={() => {
        setFocused(true)
        setPos((p) => p ?? { x: size.w / 2, y: size.h / 2 })
      }}
      onBlur={() => {
        setFocused(false)
        setPos(null)
      }}
    >
      <canvas
        ref={canvas}
        aria-hidden="true"
        className="block size-full"
        style={{ width: size.w || "100%", height: size.h || "100%" }}
      />
      {pos && (
        <>
          <span
            aria-hidden="true"
            className="pointer-events-none absolute size-3 -translate-x-1/2 -translate-y-1/2 rounded-full ring-[1.5px] ring-white shadow-[0_0_0_2.5px_rgb(0_0_0/0.35)]"
            style={{ left: pos.x, top: pos.y }}
          />
          <span
            aria-hidden="true"
            className="pointer-events-none absolute flex flex-col items-center gap-2"
            style={{ left, top }}
          >
            <canvas
              ref={loupe}
              className="rounded-full shadow-[0_10px_30px_-8px_rgb(0_0_0/0.6)] ring-3 ring-white"
              style={{ width: LOUPE, height: LOUPE }}
            />
            <span className="flex items-center gap-1.5 rounded-full bg-neutral-950/90 px-2.5 py-1 text-xs font-semibold text-white tabular-nums">
              <i
                className="size-2.5 rounded-full ring-1 ring-white/40"
                style={{ background: color.hex }}
              />
              {color.hex}
            </span>
          </span>
        </>
      )}
      {!pos && (
        <span className="pointer-events-none absolute top-3 left-3 rounded-full bg-neutral-950/70 px-2.5 py-1 text-xs text-white/85 backdrop-blur-sm">
          <span className="pointer-coarse:hidden">
            Point anywhere, then click to copy its color
          </span>
          <span className="hidden pointer-coarse:inline">
            Tap anywhere to copy its color
          </span>
        </span>
      )}
    </div>
  )
}
