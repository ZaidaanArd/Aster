import * as React from "react"
import { RiRestaurantLine } from "@remixicon/react"

import {
  ANTIC_MS,
  type Antic,
  type Mood,
} from "@/components/island/island-data"
import { useIsland } from "@/components/island/island-store"
import { MascotFace, useMascotEyes } from "@/components/island/mascot"
import { Button } from "@/components/ui/button"
import { CONTAINER } from "@/lib/site"
import { cn } from "@/lib/utils"

import { SectionHeading } from "./section-heading"

// What the weather does to the mascot, as IslandView.Mood.cs has it
const MOODS: { id: Mood; label: string; note: string }[] = [
  { id: "clear", label: "Clear", note: "Clear skies: just the eyes." },
  {
    id: "rain",
    label: "Rain",
    note: "Rain: drops fall past its eyes every couple of seconds.",
  },
  {
    id: "storm",
    label: "Storm",
    note: "A storm: heavier rain, and now and then a bolt makes it jump.",
  },
  { id: "hot", label: "Hot day", note: "32 °C or warmer: shades on." },
  {
    id: "night",
    label: "Clear night",
    note: "A clear night: two stars twinkle beside it.",
  },
  { id: "fog", label: "Fog", note: "Fog: wisps drift past." },
]

const ANTICS: { id: Antic; label: string }[] = [
  { id: "look", label: "Look around" },
  { id: "fly", label: "Chase a fly" },
  { id: "peek", label: "Peek" },
  { id: "yawn", label: "Yawn" },
]

const chip =
  "inline-flex h-8 items-center rounded-full border px-3 text-sm text-muted-foreground transition-colors outline-none hover:bg-muted hover:text-foreground focus-visible:ring-3 focus-visible:ring-ring/40 aria-pressed:border-foreground aria-pressed:bg-foreground aria-pressed:text-background"

const hasFiles = (types: readonly string[] | undefined) =>
  !!types && Array.from(types).includes("Files")

/**
 * The mascot on its own, drawn big over the weather outside. Pick the weather,
 * set off its antics, or drag a real file onto it: it only ever reads the
 * file's name, to say where it would have gone.
 */
export function Mascot() {
  const { state, setMood, wake } = useIsland()
  const mood = state.mood
  const [antic, setAntic] = React.useState<{ kind: Antic; id: number } | null>(
    null
  )
  const [hungry, setHungry] = React.useState(false)
  const [gulp, setGulp] = React.useState(false)
  const [happy, setHappy] = React.useState(false)
  const [fed, setFed] = React.useState<string | null>(null)

  const face = React.useRef<HTMLDivElement>(null)
  const stage = React.useRef<HTMLDivElement>(null)
  const depth = React.useRef(0)
  const seq = React.useRef(0)
  const timers = React.useRef<number[]>([])
  const later = (ms: number, fn: () => void) =>
    timers.current.push(window.setTimeout(fn, ms))
  React.useEffect(() => {
    const list = timers.current
    return () => list.forEach((id) => window.clearTimeout(id))
  }, [])

  const busy = !!antic || hungry || gulp
  const blink = useMascotEyes(face, { canBlink: () => !busy && !state.asleep })

  const play = (kind: Antic) => {
    wake()
    const id = ++seq.current
    // Clear first, so pressing the same one again starts it over
    setAntic(null)
    requestAnimationFrame(() =>
      requestAnimationFrame(() => setAntic({ kind, id }))
    )
    later(ANTIC_MS[kind] + 60, () => {
      setAntic((a) => (a?.id === id ? null : a))
      if (kind === "fly" || kind === "yawn") blink(false)
    })
  }

  const feed = (name: string, more: number) => {
    wake()
    depth.current = 0
    setAntic(null)
    setHungry(false)
    setGulp(true)
    setFed(
      more > 0
        ? `Gulp. In Aster, ${name} and ${more} more would be on your Shelf now.`
        : `Gulp. In Aster, ${name} would be on your Shelf now.`
    )
    later(420, () => {
      setGulp(false)
      setHappy(true)
    })
    later(3000, () => setHappy(false))
    later(5200, () => setFed(null))
  }

  // Dropped files land on the island or nowhere: the browser never opens one
  React.useEffect(() => {
    const stop = (e: DragEvent) => {
      if (!hasFiles(e.dataTransfer?.types)) return
      if (stage.current?.contains(e.target as Node)) return
      e.preventDefault()
      if (e.type === "dragover" && e.dataTransfer)
        e.dataTransfer.dropEffect = "none"
    }
    window.addEventListener("dragover", stop)
    window.addEventListener("drop", stop)
    return () => {
      window.removeEventListener("dragover", stop)
      window.removeEventListener("drop", stop)
    }
  }, [])

  const onDragEnter = (e: React.DragEvent) => {
    if (!hasFiles(e.dataTransfer.types)) return
    e.preventDefault()
    depth.current++
    if (!hungry) {
      wake()
      setAntic(null)
      setHungry(true)
    }
  }
  const onDragOver = (e: React.DragEvent) => {
    if (!hasFiles(e.dataTransfer.types)) return
    e.preventDefault()
    e.dataTransfer.dropEffect = "copy"
  }
  const onDragLeave = (e: React.DragEvent) => {
    if (!hasFiles(e.dataTransfer.types)) return
    depth.current = Math.max(0, depth.current - 1)
    if (depth.current === 0) setHungry(false)
  }
  const onDrop = (e: React.DragEvent) => {
    if (!hasFiles(e.dataTransfer.types)) return
    e.preventDefault()
    const files = e.dataTransfer.files
    if (files.length) feed(files[0].name, files.length - 1)
    else {
      depth.current = 0
      setHungry(false)
    }
  }
  const feedSample = () => {
    wake()
    setAntic(null)
    setHungry(true)
    later(900, () => feed("dunes.jpg", 0))
  }

  const note = MOODS.find((m) => m.id === mood)?.note ?? ""
  const caption = hungry ? "Let go to feed it." : (fed ?? note)

  return (
    <section
      aria-labelledby="mascot-title"
      id="mascot"
      className="border-t py-20 sm:py-28"
    >
      <div className={CONTAINER}>
        <SectionHeading
          id="mascot-title"
          title="A small face for the quiet moments"
        >
          When there's nothing to show, the island has two eyes that follow
          your cursor. They dress for the weather outside, get up to things
          when you leave them alone and doze off when you're away. Drag a file
          onto them and they'll eat it.
        </SectionHeading>

        <div className="mt-12 overflow-hidden rounded-[min(var(--radius-4xl),24px)] border bg-card shadow-sm">
          {/* data-island-stage: the docked island steps aside while this is on screen */}
          <div
            ref={stage}
            data-island-stage=""
            className="relative h-64 overflow-hidden sm:h-80"
            onDragEnter={onDragEnter}
            onDragOver={onDragOver}
            onDragLeave={onDragLeave}
            onDrop={onDrop}
          >
            <Sky mood={mood} />
            <div className="absolute top-0 left-1/2 -ml-[92px] origin-top scale-[1.6] sm:scale-[2.4]">
              <div className="ai-solo">
                <MascotFace
                  ref={face}
                  mood={mood}
                  antic={antic?.kind ?? null}
                  hungry={hungry}
                  gulp={gulp}
                  happy={happy}
                  asleep={state.asleep && !busy && !happy}
                />
              </div>
            </div>
            <p className="absolute inset-x-0 bottom-4 flex justify-center px-4">
              <span
                aria-live="polite"
                className="rounded-full bg-background/75 px-3 py-1 text-center text-xs text-foreground/80 backdrop-blur-sm"
              >
                {caption}
              </span>
            </p>
          </div>

          <div className="flex flex-col gap-3 border-t bg-background/60 p-3 lg:flex-row lg:items-center lg:justify-between">
            <div
              role="group"
              aria-label="Weather"
              className="flex flex-wrap items-center gap-1.5"
            >
              <span className="mr-1 text-xs font-medium text-muted-foreground">
                Weather
              </span>
              {MOODS.map((m) => (
                <button
                  key={m.id}
                  type="button"
                  aria-pressed={mood === m.id}
                  onClick={() => {
                    wake()
                    setMood(m.id)
                  }}
                  className={chip}
                >
                  {m.label}
                </button>
              ))}
            </div>
            <div
              role="group"
              aria-label="Things it does"
              className="flex flex-wrap items-center gap-1.5"
            >
              {ANTICS.map((a) => (
                <Button
                  key={a.id}
                  variant="outline"
                  size="sm"
                  onClick={() => play(a.id)}
                >
                  {a.label}
                </Button>
              ))}
              <Button
                variant="outline"
                size="sm"
                onClick={feedSample}
                disabled={busy}
              >
                <RiRestaurantLine data-icon="inline-start" />
                Feed it a file
              </Button>
            </div>
          </div>
        </div>
      </div>
    </section>
  )
}

/** The weather outside, one layer per kind, crossfading. Clear is the desk. */
function Sky({ mood }: { mood: Mood }) {
  const on = (m: Mood) => cn("sky", `sky--${m}`, mood === m && "is-on")
  return (
    <div aria-hidden="true" className="absolute inset-0">
      <div className={cn("desk sky is-on")} />
      <div className={on("rain")}>
        <i className="sky-drops" />
        <i className="sky-drops" />
      </div>
      <div className={on("storm")}>
        <i className="sky-drops" />
        <i className="sky-drops" />
        <i className="sky-flash" />
      </div>
      <div className={on("hot")} />
      <div className={on("night")} />
      <div className={on("fog")}>
        <i className="sky-bank top-[18%]" />
        <i className="sky-bank" />
      </div>
    </div>
  )
}
