import * as React from "react"

import { SIZES } from "@/components/island/island-data"
import { CONTAINER } from "@/lib/site"
import { cn } from "@/lib/utils"

import { SectionHeading } from "./section-heading"

type Shape = "line" | "idle" | "timer" | "charge" | "peek" | "panel"

const SHAPES: { id: Shape; label: string }[] = [
  { id: "line", label: "Game mode" },
  { id: "idle", label: "Idle" },
  { id: "timer", label: "Focus" },
  { id: "charge", label: "Charging" },
  { id: "peek", label: "Notification" },
  { id: "panel", label: "Open" },
]

// Numbers from the app and its README. Pointing at a row springs the island
// to the shape that feature lives in.
const SPECS: { name: string; value: string; note: string; shape: Shape }[] = [
  {
    name: "Notifications",
    value: "~1 s",
    note: "after Windows logs them",
    shape: "peek",
  },
  {
    name: "Focus",
    value: "25 min",
    note: "sessions, counted per day",
    shape: "timer",
  },
  {
    name: "Battery",
    value: "20% · 10%",
    note: "a toast at each, and when you plug in",
    shape: "charge",
  },
  {
    name: "Camera",
    value: "640 × 360",
    note: "preview at ~15 fps; photos at full size",
    shape: "panel",
  },
  {
    name: "Shelf",
    value: "8 files",
    note: "and the last 10 clips, in memory only",
    shape: "panel",
  },
  {
    name: "Lyrics",
    value: "30 days",
    note: "cached on your PC after one lookup",
    shape: "panel",
  },
  {
    name: "Game mode",
    value: "10 s",
    note: "of a game in front, then a thin line",
    shape: "line",
  },
]

/** How much the island is scaled down to fit the drawing, from its width. */
function useFit(ref: React.RefObject<HTMLElement | null>) {
  const [k, setK] = React.useState(1)
  React.useEffect(() => {
    const el = ref.current
    if (!el) return
    const ro = new ResizeObserver(([entry]) => {
      const fit = (entry.contentRect.width - 112) / SIZES.panel[0]
      setK(Math.round(Math.min(1, Math.max(0.4, fit)) * 100) / 100)
    })
    ro.observe(el)
    return () => ro.disconnect()
  }, [ref])
  return k
}

export function Anatomy() {
  const [shape, setShape] = React.useState<Shape>("idle")
  const [w, h, r] = SIZES[shape]

  // Grow and shrink use the app's two springs, as on the island itself
  const [geom, setGeom] = React.useState({ w, h, dir: "grow" })
  if (geom.w !== w || geom.h !== h)
    setGeom({ w, h, dir: w * h >= geom.w * geom.h ? "grow" : "shrink" })

  const drawing = React.useRef<HTMLDivElement>(null)
  const k = useFit(drawing)
  const vars = {
    "--w": `${w * k}px`,
    "--h": `${h * k}px`,
    "--r": `${r * k}px`,
    height: `${SIZES.panel[1] * k + 112}px`,
  } as React.CSSProperties

  return (
    <section
      aria-labelledby="anatomy-title"
      id="anatomy"
      className="border-t py-20 sm:py-28"
    >
      <div className={CONTAINER}>
        <SectionHeading id="anatomy-title" title="Every size is the app's own">
          Measured from the app's layout, in pixels at 100% scaling. Pick a
          state and the island springs to it on the same curve it uses on your
          desktop.
        </SectionHeading>

        <div className="mt-10 grid gap-8 lg:grid-cols-[minmax(0,1fr)_20rem] lg:gap-12">
          <figure className="min-w-0">
            {/* Above the drawing, so the open island never covers them */}
            <div
              aria-hidden="true"
              className="mb-2 flex justify-between px-4 font-mono text-[11px] text-muted-foreground"
            >
              <span>top of screen ↓</span>
              <span className="tabular-nums">
                {k === 1 ? "1:1" : `${Math.round(k * 100)}%`}
              </span>
            </div>
            <div
              ref={drawing}
              data-dir={geom.dir}
              style={vars}
              className="spec ai-springs relative overflow-hidden rounded-[min(var(--radius-4xl),24px)] border"
            >
              {/* The top edge of the screen */}
              <span
                aria-hidden="true"
                className="absolute inset-x-0 top-0 h-px bg-foreground/25"
              />

              <div className="spec-box absolute top-0 left-1/2 -translate-x-1/2">
                <div className="spec-shape absolute inset-0" aria-hidden="true">
                  <span
                    className={cn("spec-eyes", shape === "idle" && "is-on")}
                    style={{ scale: k }}
                  >
                    <i />
                    <i />
                  </span>
                </div>
                {/* Width, under the shape */}
                <span className="spec-dim spec-dim--w" aria-hidden="true">
                  <span className="spec-num">{w}</span>
                </span>
                {/* Height, to its right */}
                <span className="spec-dim spec-dim--h" aria-hidden="true">
                  <span className="spec-num">{h}</span>
                </span>
                <span className="spec-r" aria-hidden="true">
                  r {r}
                </span>
              </div>

              <p className="absolute inset-x-4 bottom-4 text-center font-mono text-[11px] text-muted-foreground">
                {geom.dir === "grow"
                  ? "grow · spring, 687 ms · stiffness 240, damping 21"
                  : "shrink · critically damped, 466 ms after a 70 ms pause"}
              </p>
            </div>
            <figcaption className="sr-only">
              {SHAPES.find((s) => s.id === shape)?.label}: {w} by {h} pixels,
              corner radius {r}.
            </figcaption>

            <div
              role="group"
              aria-label="Island state"
              className="mt-4 flex flex-wrap justify-center gap-1.5"
            >
              {SHAPES.map((s) => (
                <button
                  key={s.id}
                  type="button"
                  aria-pressed={shape === s.id}
                  onClick={() => setShape(s.id)}
                  className="inline-flex h-8 items-center rounded-full border px-3 text-sm text-muted-foreground transition-colors outline-none hover:bg-muted hover:text-foreground focus-visible:ring-3 focus-visible:ring-ring/40 aria-pressed:border-foreground aria-pressed:bg-foreground aria-pressed:text-background"
                >
                  {s.label}
                </button>
              ))}
            </div>
          </figure>

          <dl className="divide-y border-y lg:mt-6">
            {SPECS.map((s) => (
              <div
                key={s.name}
                tabIndex={0}
                onPointerEnter={() => setShape(s.shape)}
                onFocus={() => setShape(s.shape)}
                className={cn(
                  "grid grid-cols-[1fr_auto] gap-x-4 gap-y-0.5 px-1 py-3 outline-none focus-visible:bg-muted/60",
                  shape === s.shape && "bg-muted/40"
                )}
              >
                <dt className="text-sm font-medium">{s.name}</dt>
                <dd className="text-right font-mono text-sm tabular-nums">
                  {s.value}
                </dd>
                <dd className="col-span-2 text-sm text-muted-foreground">
                  {s.note}
                </dd>
              </div>
            ))}
          </dl>
        </div>
      </div>
    </section>
  )
}
