import * as React from "react"
import {
  RiDownload2Line,
  RiFileZipLine,
  RiGamepadLine,
  RiLinkM,
} from "@remixicon/react"

import { ColorPicker } from "@/components/color-picker"
import { FETCH, fmtMb, hexToRgb } from "@/components/island/island-data"
import { useIsland, type ToastInput } from "@/components/island/island-store"
import { Button } from "@/components/ui/button"
import {
  Card,
  CardDescription,
  CardHeader,
  CardTitle,
} from "@/components/ui/card"
import { copyText } from "@/lib/clipboard"
import { CONTAINER, SITE } from "@/lib/site"
import { cn } from "@/lib/utils"

import { SectionHeading } from "./section-heading"

export function Tools() {
  return (
    <section
      aria-labelledby="tools-title"
      id="tools"
      className="border-t py-20 sm:py-28"
    >
      <div className={CONTAINER}>
        <SectionHeading id="tools-title" title="Small tools, a shortcut away">
          New in 0.13: pick a color from anywhere on screen, copy the words out
          of a screenshot, keep an eye on downloads and play games without
          interruptions. Try them here. The island at the top of the page
          answers the way the app does.
        </SectionHeading>

        <div className="mt-12 grid gap-4 sm:grid-cols-2 lg:grid-cols-6">
          <Tool
            span="sm:col-span-2 lg:col-span-4"
            title="Color picker"
            text="Ctrl+Alt+C freezes your screen under a loupe. Click any pixel to copy its hex code, then click the island to copy it as rgb instead."
          >
            <ColorPicker className="h-56 sm:h-64" />
          </Tool>
          <Tool
            span="sm:col-span-2 lg:col-span-2"
            title="Keyboard shortcuts"
            text="Open the island or jump straight to a tab. Change them in Settings › General › Shortcuts."
          >
            <Shortcuts />
          </Tool>
          <Tool
            span="lg:col-span-2"
            title="Text from screenshots"
            text="Take a screenshot with words in it and the card offers Copy text. It's read on your PC, by Windows itself."
          >
            <ScreenshotText />
          </Tool>
          <Tool
            span="lg:col-span-2"
            title="A clipboard that helps"
            text="Copy a link, a color or a sum and the island offers the next step: open it, convert it, or copy the answer."
          >
            <SmartClipboard />
          </Tool>
          <Tool
            span="sm:col-span-2 lg:col-span-2"
            title="Downloads, watched"
            text="While Chrome, Edge or Firefox saves a file, the pill shows its name and size. When it's done, click the card to find it."
          >
            <Downloads />
          </Tool>
          <Tool
            span="sm:col-span-2 lg:col-span-6"
            title="Game mode"
            text="When a game is in front, the island thins to a line and holds notifications back. Quit, and it shows what came in while you played."
            wide
          >
            <GameMode />
          </Tool>
        </div>
      </div>
    </section>
  )
}

function Tool({
  span,
  title,
  text,
  wide,
  children,
}: {
  span: string
  title: string
  text: string
  wide?: boolean
  children: React.ReactNode
}) {
  return (
    <Card
      className={cn(
        "pt-0",
        span,
        wide && "lg:flex-row lg:items-stretch lg:py-0"
      )}
    >
      <div
        className={cn(
          "screen shrink-0",
          wide && "lg:order-last lg:min-h-56 lg:flex-1"
        )}
      >
        {children}
      </div>
      <CardHeader
        className={cn(
          "mt-auto",
          wide && "lg:mt-0 lg:w-96 lg:shrink-0 lg:content-center lg:py-6"
        )}
      >
        <CardTitle className="text-base font-semibold">{title}</CardTitle>
        <CardDescription className="leading-relaxed">{text}</CardDescription>
      </CardHeader>
    </Card>
  )
}

// The app's defaults (HotkeyService.cs)
const KEYS = [
  { code: "KeyI", key: "I", label: "Open or close the island" },
  { code: "KeyP", key: "P", label: "Music" },
  { code: "KeyS", key: "S", label: "Shelf" },
  { code: "KeyF", key: "F", label: "Focus" },
  { code: "KeyN", key: "N", label: "Notifications" },
  { code: "KeyC", key: "C", label: "Pick a color on screen" },
] as const

const Kbd = ({ children }: { children: React.ReactNode }) => (
  <kbd className="inline-grid h-5 min-w-5 place-items-center rounded-md border border-b-2 bg-background px-1 font-sans text-[11px] font-medium text-foreground">
    {children}
  </kbd>
)

/** Press one on the page and the island names it, if Aster doesn't get it first. */
function Shortcuts() {
  const { toast } = useIsland()
  const [hit, setHit] = React.useState<string | null>(null)
  const timer = React.useRef(0)

  const press = React.useCallback(
    (k: (typeof KEYS)[number]) => {
      setHit(k.code)
      window.clearTimeout(timer.current)
      timer.current = window.setTimeout(() => setHit(null), 900)
      toast({ kind: "key", text: k.label, detail: `Ctrl+Alt+${k.key}` })
    },
    [toast]
  )

  React.useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if (!e.ctrlKey || !e.altKey || e.shiftKey || e.metaKey || e.repeat)
        return
      // Leave typing alone (AltGr is Ctrl+Alt on many keyboards)
      const t = e.target
      if (
        t instanceof Element &&
        t.closest("input:not([type=range]), textarea, [contenteditable]")
      )
        return
      const k = KEYS.find((k) => k.code === e.code)
      if (!k) return
      e.preventDefault()
      press(k)
    }
    window.addEventListener("keydown", onKey)
    return () => {
      window.removeEventListener("keydown", onKey)
      window.clearTimeout(timer.current)
    }
  }, [press])

  return (
    <div className="flex h-full flex-col p-2">
      <ul className="flex flex-col">
        {KEYS.map((k) => (
          <li key={k.code}>
            <button
              type="button"
              onClick={() => press(k)}
              className={cn(
                "flex w-full items-center gap-3 rounded-xl px-2.5 py-1.5 text-left text-sm transition-colors outline-none hover:bg-background/70 focus-visible:ring-3 focus-visible:ring-ring/40",
                hit === k.code && "bg-primary/20 hover:bg-primary/20"
              )}
            >
              <span className="flex shrink-0 items-center gap-0.5">
                <Kbd>Ctrl</Kbd>
                <Kbd>Alt</Kbd>
                <Kbd>{k.key}</Kbd>
              </span>
              <span className="truncate">{k.label}</span>
            </button>
          </li>
        ))}
      </ul>
      <p className="mt-auto px-2.5 pt-2 text-xs text-muted-foreground">
        Press one now. If Aster is running, it catches them first.
      </p>
    </div>
  )
}

const SHOT_TEXT =
  "Design review moved to Thursday at 3 pm. Bring the new logo drafts and the Q3 numbers."
const SHOT_WORDS = SHOT_TEXT.split(/\s+/).length

/** A screenshot's card hangs from the top; its Copy text button really copies. */
function ScreenshotText() {
  const { toast } = useIsland()
  const [copied, setCopied] = React.useState(false)
  const timer = React.useRef(0)
  React.useEffect(() => () => window.clearTimeout(timer.current), [])

  const copy = () => {
    copyText(SHOT_TEXT)
    setCopied(true)
    window.clearTimeout(timer.current)
    timer.current = window.setTimeout(() => setCopied(false), 1600)
    toast({ kind: "text", text: `Copied ${SHOT_WORDS} words` })
  }

  return (
    <div className="relative flex h-52 flex-col items-center">
      {/* What's on screen: the window that was captured */}
      <div
        aria-hidden="true"
        className="absolute inset-x-6 top-12 bottom-0 rounded-t-xl border border-b-0 bg-background/80 px-4 pt-9 shadow-sm"
      >
        <p className="text-xs leading-relaxed text-muted-foreground">
          {SHOT_TEXT}
        </p>
      </div>
      <div className="piece relative flex h-16 w-[19.5rem] max-w-[calc(100%-1rem)] items-center gap-2.5 px-2.5 [--pr:24px]">
        <span
          aria-hidden="true"
          className="flex h-9 w-11 shrink-0 flex-col gap-1 rounded-md bg-white/90 p-1.5"
        >
          <i className="h-1 w-6 rounded-full bg-neutral-400" />
          <i className="h-1 w-8 rounded-full bg-neutral-300" />
          <i className="h-1 w-5 rounded-full bg-neutral-300" />
          <i className="h-1 w-7 rounded-full bg-neutral-300" />
        </span>
        <span className="min-w-0 flex-1 leading-tight">
          <span className="block truncate text-[13px] font-semibold">
            Screenshot saved
          </span>
          <span className="block truncate text-[11px] text-white/55">
            Drag to share · Click to open
          </span>
        </span>
        <button
          type="button"
          onClick={copy}
          className="h-7 shrink-0 rounded-full bg-white/12 px-2.5 text-[11px] font-semibold text-white transition-colors outline-none hover:bg-white/20 focus-visible:ring-2 focus-visible:ring-primary"
        >
          {copied ? `Copied ${SHOT_WORDS} words` : "Copy text"}
        </button>
      </div>
    </div>
  )
}

const CLIPS: {
  value: string
  offer: string
  icon: React.ReactNode
  toast: ToastInput
}[] = [
  {
    value: SITE.repo.replace("https://", ""),
    offer: "Open github.com",
    icon: <RiLinkM className="size-4" />,
    toast: {
      kind: "link",
      text: "Open github.com",
      action: { type: "open", url: SITE.repo },
    },
  },
  {
    value: "#F6A6C8",
    offer: "Copy as rgb",
    icon: <i className="size-3.5 rounded-full bg-[#F6A6C8] ring-1 ring-foreground/15" />,
    toast: {
      kind: "color",
      text: "#F6A6C8",
      detail: "Copy as rgb",
      swatch: "#F6A6C8",
      action: {
        type: "copy",
        text: hexToRgb("#F6A6C8"),
        done: `Copied ${hexToRgb("#F6A6C8")}`,
      },
    },
  },
  {
    value: "12*8+5",
    offer: "= 101",
    icon: <span className="text-sm font-semibold">=</span>,
    toast: {
      kind: "math",
      text: "= 101",
      detail: "Copy",
      action: { type: "copy", text: "101", done: "Copied 101" },
    },
  },
]

/** Each row copies for real; the island then offers what the app would. */
function SmartClipboard() {
  const { toast } = useIsland()
  return (
    <div className="flex h-52 flex-col justify-center gap-1.5 p-3">
      {CLIPS.map((c) => (
        <button
          key={c.value}
          type="button"
          onClick={() => {
            copyText(c.value)
            toast(c.toast)
          }}
          className="group flex h-11 items-center gap-3 rounded-xl border bg-background/80 px-3 text-left text-sm shadow-xs transition-colors outline-none hover:border-foreground/25 focus-visible:ring-3 focus-visible:ring-ring/40"
        >
          <span className="grid size-5 shrink-0 place-items-center text-muted-foreground">
            {c.icon}
          </span>
          <span className="min-w-0 flex-1 truncate font-medium">{c.value}</span>
          <span className="shrink-0 text-xs text-muted-foreground group-hover:text-foreground">
            {c.offer}
          </span>
        </button>
      ))}
      <p className="mt-1 px-1 text-xs text-muted-foreground">
        Click one to copy it.
      </p>
    </div>
  )
}

/** A pretend download: nothing is saved, the island just follows along. */
function Downloads() {
  const { state, startFetch } = useIsland()
  const busy = !!state.fetch
  const got = state.fetch
    ? Math.min(FETCH.mb, ((state.now - state.fetch.since) / FETCH.ms) * FETCH.mb)
    : 0
  return (
    <div className="flex h-52 flex-col justify-center gap-4 p-5">
      <div className="flex items-center gap-3 rounded-xl border bg-background/80 p-3 shadow-xs">
        <span className="grid size-10 shrink-0 place-items-center rounded-lg bg-[#4FA3FF]/15 text-[#4FA3FF]">
          <RiFileZipLine className="size-5" />
        </span>
        <span className="min-w-0 flex-1">
          <span className="block truncate text-sm font-medium">
            {FETCH.name}
          </span>
          <span className="mt-1 block h-1 overflow-hidden rounded-full bg-muted">
            <span
              className="block h-full rounded-full bg-[#4FA3FF] transition-[width] duration-300 ease-linear"
              style={{ width: `${(got / FETCH.mb) * 100}%` }}
            />
          </span>
          <span className="mt-1 block text-xs text-muted-foreground tabular-nums">
            {busy ? `${fmtMb(got)} of ${fmtMb(FETCH.mb)}` : fmtMb(FETCH.mb)}
          </span>
        </span>
      </div>
      <Button
        variant="outline"
        className="self-center"
        disabled={busy}
        onClick={startFetch}
      >
        <RiDownload2Line data-icon="inline-start" />
        {busy ? "Downloading…" : "Start a pretend download"}
      </Button>
    </div>
  )
}

/** A made-up game: start it and the island thins; quit and it sums up. */
function GameMode() {
  const { state, toggleGame } = useIsland()
  const playing = !!state.game
  const held = state.game ? state.game.messages + state.game.downloads : 0
  return (
    <div
      className="game-scene relative flex h-56 flex-col items-center justify-center gap-3 overflow-hidden lg:h-full"
      data-running={playing ? "" : undefined}
    >
      <i aria-hidden="true" className="game-dunes" />
      <p className="relative font-heading text-2xl font-bold tracking-tight text-white italic drop-shadow-[0_2px_8px_rgb(60_20_10/0.45)] sm:text-3xl">
        Dune Rally
      </p>
      <Button
        className="relative"
        variant={playing ? "secondary" : "default"}
        onClick={toggleGame}
        aria-pressed={playing}
      >
        <RiGamepadLine data-icon="inline-start" />
        {playing ? "Quit the game" : "Play"}
      </Button>
      {/* The island's own announcements cover screen readers */}
      <p
        aria-hidden="true"
        className={cn(
          "relative min-h-6 rounded-full bg-neutral-950/55 px-3 py-1 text-xs text-white backdrop-blur-sm transition-opacity",
          !playing && "opacity-0"
        )}
      >
        {!playing
          ? ""
          : held === 0
            ? "Game mode on. The island is a thin line up top."
            : `Game mode on. ${held} ${held === 1 ? "notification" : "notifications"} waiting.`}
      </p>
    </div>
  )
}
