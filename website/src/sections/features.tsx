import type { ReactNode } from "react"
import {
  RiClipboardLine,
  RiDrizzleLine,
  RiFileTextLine,
  RiMoonClearLine,
} from "@remixicon/react"

import {
  Card,
  CardContent,
  CardDescription,
  CardHeader,
  CardTitle,
} from "@/components/ui/card"
import { CONTAINER } from "@/lib/site"
import { cn } from "@/lib/utils"
import { Reveal } from "@/components/reveal"

import { SectionHeading } from "./section-heading"

type Feature = {
  title: string
  text: string
  span: string
  visual: ReactNode
  /** Text beside the visual on wide screens, for a card that spans the grid */
  wide?: boolean
}

const FEATURES: Feature[] = [
  {
    title: "Music with synced lyrics",
    text: "Album art, a waveform you can scrub and controls for Spotify, your browser or any player Windows knows about. Lyrics from LRCLIB fill in line by line, right in the pill.",
    span: "sm:col-span-2 lg:col-span-4",
    visual: <LyricsVisual />,
  },
  {
    title: "Two things at once",
    text: "Music and a timer running together? The timer drips out of the pill into its own bubble.",
    span: "lg:col-span-2",
    visual: <SplitVisual />,
  },
  {
    title: "Notifications that peek",
    text: "Messages from WhatsApp, Discord or your browser turn the pill into a card. Hover to keep it, click to open the app.",
    span: "lg:col-span-2",
    visual: <NotificationVisual />,
  },
  {
    title: "Focus and named timers",
    text: "Pomodoro sessions with a daily count, plus timers you name, like Laundry 40m, running side by side.",
    span: "lg:col-span-2",
    visual: <TimersVisual />,
  },
  {
    title: "Shelf and clipboard",
    text: "Drop files on the island to park them for later. Your last ten copies wait one click away.",
    span: "lg:col-span-2",
    visual: <ShelfVisual />,
  },
  {
    title: "Prayer times and weather",
    text: "The next prayer time is worked out on your PC. Weather comes from Open-Meteo, with a heads-up when rain is likely.",
    span: "lg:col-span-2",
    visual: <PrayerVisual />,
  },
  {
    title: "Volume, per app",
    text: "Scroll on the island to change the system volume, or open the mixer to set Spotify, Discord and games on their own.",
    span: "lg:col-span-2",
    visual: <VolumeVisual />,
  },
  {
    title: "Meeting mode",
    text: "While another app uses your camera or mic, message text stays hidden and the smaller toasts wait their turn.",
    span: "lg:col-span-2",
    visual: <MeetingVisual />,
  },
  {
    title: "Four looks",
    text: "Obsidian, Frosted, Album Wash and Pure OLED, with a real blur of whatever sits behind the island.",
    span: "lg:col-span-6",
    visual: <LooksVisual />,
    wide: true,
  },
]

export function Features() {
  return (
    <section
      aria-labelledby="features-title"
      id="features"
      className="border-t py-20 sm:py-28"
    >
      <div className={CONTAINER}>
        <SectionHeading
          id="features-title"
          eyebrow="Features"
          title="Everything fits in one small shape"
        >
          The island stays small until there's something to show, then grows
          just enough to show it.
        </SectionHeading>
        <div className="mt-12 grid gap-4 sm:grid-cols-2 lg:grid-cols-6">
          {FEATURES.map((f, i) => (
            <Reveal key={f.title} className={f.span} delay={(i % 3) * 70}>
              <Card
                className={cn(
                  "h-full",
                  f.wide && "lg:flex-row lg:items-center"
                )}
              >
                <CardContent className={cn(f.wide && "lg:flex-1 lg:pl-0")}>
                  <Stage>{f.visual}</Stage>
                </CardContent>
                <CardHeader
                  className={cn(f.wide && "lg:order-first lg:w-80 lg:shrink-0")}
                >
                  <CardTitle className="text-base font-semibold">
                    {f.title}
                  </CardTitle>
                  <CardDescription className="leading-relaxed">
                    {f.text}
                  </CardDescription>
                </CardHeader>
              </Card>
            </Reveal>
          ))}
        </div>
      </div>
    </section>
  )
}

/** The same frame on every card, so the titles line up across a row */
function Stage({ children }: { children: ReactNode }) {
  return (
    <div
      className="grid h-32 place-items-center overflow-hidden rounded-xl bg-muted/60 px-4"
      aria-hidden="true"
    >
      {children}
    </div>
  )
}

/** The island's own colours, so the pieces look like the app in both themes */
const PILL =
  "flex h-8 items-center gap-2 rounded-full bg-neutral-950 py-1 pr-3 pl-1.5 text-[13px] font-semibold text-neutral-50 shadow-sm"
const CARD =
  "flex w-full max-w-72 items-center gap-2.5 rounded-[18px] bg-neutral-950 text-neutral-50 shadow-sm"
const AMBER = "oklch(83.5% 0.12 66)"
const SKY = "oklch(78% 0.11 235)"

function Ring({
  progress,
  color,
  className,
}: {
  progress: number
  color: string
  className?: string
}) {
  return (
    <svg viewBox="0 0 30 30" className={cn("shrink-0 -rotate-90", className)}>
      <circle
        cx="15"
        cy="15"
        r="12.5"
        fill="none"
        stroke="oklch(97% 0.004 285 / 0.22)"
        strokeWidth="3"
      />
      <circle
        cx="15"
        cy="15"
        r="12.5"
        fill="none"
        stroke={color}
        strokeWidth="3"
        strokeLinecap="round"
        pathLength={100}
        strokeDasharray="100"
        strokeDashoffset={100 - progress}
      />
    </svg>
  )
}

function LyricsVisual() {
  return (
    <div className="w-full font-medium">
      <p className="truncate text-sm text-muted-foreground/60">
        Windows down on the long road home
      </p>
      <p className="relative my-1.5 truncate pl-3 text-base">
        <span className="absolute inset-y-1 left-0 w-0.5 rounded-full bg-primary" />
        <span className="bg-[linear-gradient(90deg,var(--foreground)_58%,var(--muted-foreground)_58%)] bg-clip-text text-transparent">
          Hum it low, the stars come out
        </span>
      </p>
      <p className="truncate text-sm text-muted-foreground/60">
        Nobody's counting the miles tonight
      </p>
    </div>
  )
}

function SplitVisual() {
  return (
    <div className="flex items-center gap-1.5">
      <div className={PILL}>
        <img
          src="/art/peak.webp"
          alt=""
          className="size-5 rounded-md object-cover"
        />
        Pink Hour
        <span className="flex h-3 items-end gap-0.5">
          {[0.5, 1, 0.7, 0.4].map((h, i) => (
            <i
              key={i}
              className="w-0.5 rounded-full bg-primary"
              style={{ height: `${h * 100}%` }}
            />
          ))}
        </span>
      </div>
      <div className="relative grid size-8 place-items-center rounded-full bg-neutral-950 text-[10px] font-semibold text-[oklch(83.5%_0.12_66)] shadow-sm">
        <Ring progress={68} color={AMBER} className="absolute inset-1 size-6" />
        <span className="relative">17</span>
      </div>
    </div>
  )
}

function NotificationVisual() {
  return (
    <div className={cn(CARD, "p-2.5")}>
      <span className="grid size-8 shrink-0 place-items-center self-start rounded-full bg-[oklch(72%_0.14_155)] text-sm font-semibold text-neutral-950">
        R
      </span>
      <span className="min-w-0 flex-1 leading-tight">
        <span className="flex items-baseline gap-1.5">
          <span className="truncate text-[13px] font-semibold">Rafi</span>
          <span className="shrink-0 text-[11px] text-neutral-50/45">
            WhatsApp · now
          </span>
        </span>
        <span className="mt-0.5 line-clamp-2 text-xs text-neutral-50/75">
          Running 5 min late, save me a seat by the window
        </span>
      </span>
    </div>
  )
}

function TimersVisual() {
  return (
    <div className="flex flex-col items-center gap-2.5">
      <div className="flex flex-wrap justify-center gap-1.5">
        <div className={PILL}>
          <Ring progress={74} color={AMBER} className="size-5" />
          Focus
          <span className="text-neutral-50/55 tabular-nums">18:42</span>
        </div>
        <div className={PILL}>
          <Ring progress={35} color={SKY} className="size-5" />
          Laundry
          <span className="text-neutral-50/55 tabular-nums">40m</span>
        </div>
      </div>
      <div className="flex items-center gap-1.5 text-[11px] font-medium text-muted-foreground">
        {[1, 1, 1, 0].map((done, i) => (
          <i
            key={i}
            className={cn(
              "size-1.5 rounded-full",
              done ? "bg-[oklch(83.5%_0.12_66)]" : "bg-foreground/15"
            )}
          />
        ))}
        <span className="ml-0.5">3 sessions today</span>
      </div>
    </div>
  )
}

function ShelfVisual() {
  return (
    <div className="flex flex-col items-center gap-2">
      <div className="flex items-center gap-1.5 rounded-[18px] bg-neutral-950 p-1.5 shadow-sm">
        <span className="flex w-14 flex-col items-center gap-1 rounded-xl bg-white/8 px-1 pt-1.5 pb-1">
          <img
            src="/art/dunes.webp"
            alt=""
            className="h-5 w-7 rounded-[5px] object-cover"
          />
          <span className="w-full truncate text-center text-[10px] text-neutral-50/70">
            dunes.jpg
          </span>
        </span>
        <span className="flex w-14 flex-col items-center gap-1 rounded-xl bg-white/8 px-1 pt-1.5 pb-1">
          <RiFileTextLine className="size-5 text-[oklch(75%_0.13_20)]" />
          <span className="w-full truncate text-center text-[10px] text-neutral-50/70">
            report.pdf
          </span>
        </span>
        <span className="flex w-14 flex-col items-center gap-1 rounded-xl bg-white/8 px-1 pt-1.5 pb-1">
          <RiFileTextLine className="size-5 text-[oklch(75%_0.11_245)]" />
          <span className="w-full truncate text-center text-[10px] text-neutral-50/70">
            notes.md
          </span>
        </span>
        <span className="px-1.5 text-xs font-semibold text-neutral-50/55">
          +2
        </span>
      </div>
      <div className="flex h-7 max-w-full items-center gap-1.5 rounded-full bg-background px-3 text-xs font-medium shadow-sm ring-1 ring-foreground/10">
        <RiClipboardLine className="size-3.5 shrink-0 text-muted-foreground" />
        <span className="truncate">“See you at 7 by the gate”</span>
      </div>
    </div>
  )
}

function PrayerVisual() {
  return (
    <div className="flex flex-col items-center gap-2">
      <div className={cn(PILL, "pl-2.5")}>
        <RiMoonClearLine className="size-4 text-[oklch(83.5%_0.12_66)]" />
        Maghrib
        <span className="text-neutral-50/55">in 24 min</span>
      </div>
      <div className={cn(PILL, "pl-2.5")}>
        <RiDrizzleLine className="size-4 text-[oklch(78%_0.11_235)]" />
        Rain likely
        <span className="text-neutral-50/55">at 16:00</span>
      </div>
    </div>
  )
}

const MIXER = [
  { name: "Spotify", level: 72 },
  { name: "Discord", level: 45 },
  { name: "Games", level: 90 },
]

function VolumeVisual() {
  return (
    <div className={cn(CARD, "flex-col items-stretch gap-2 px-3.5 py-3")}>
      {MIXER.map((app) => (
        <div
          key={app.name}
          className="flex items-center gap-2.5 text-[11px] font-medium"
        >
          <span className="w-12 truncate text-neutral-50/80">{app.name}</span>
          <span className="h-1.5 flex-1 overflow-hidden rounded-full bg-white/15">
            <span
              className="block h-full rounded-full bg-primary"
              style={{ width: `${app.level}%` }}
            />
          </span>
          <span className="w-6 text-right text-neutral-50/50 tabular-nums">
            {app.level}
          </span>
        </div>
      ))}
    </div>
  )
}

function MeetingVisual() {
  return (
    <div className={cn(CARD, "h-12 px-2.5")}>
      <span className="grid size-8 shrink-0 place-items-center rounded-full bg-primary text-sm font-semibold text-primary-foreground">
        M
      </span>
      <span className="min-w-0 flex-1 leading-tight">
        <span className="block truncate text-[13px] font-semibold">Maya</span>
        <span className="block truncate text-xs text-neutral-50/55">
          Hidden while you're in a call
        </span>
      </span>
      <span className="size-2 shrink-0 rounded-full bg-[oklch(78%_0.15_60)]" />
    </div>
  )
}

const LOOKS = [
  {
    name: "Obsidian",
    className:
      "bg-[linear-gradient(160deg,oklch(30%_0.01_285),oklch(14%_0.01_285))] text-neutral-50",
  },
  {
    name: "Frosted",
    className:
      "bg-[linear-gradient(160deg,oklch(92%_0.01_250),oklch(72%_0.02_250))] text-neutral-900",
  },
  {
    name: "Album Wash",
    className:
      "bg-[linear-gradient(160deg,oklch(81%_0.09_350),oklch(45%_0.12_330))] text-neutral-50",
  },
  { name: "Pure OLED", className: "bg-black text-neutral-50" },
]

/** The island in each look, with the mascot's eyes */
function LooksVisual() {
  return (
    <ul className="grid w-full max-w-xl grid-cols-4 gap-3">
      {LOOKS.map((l) => (
        <li key={l.name} className="flex flex-col items-center gap-2">
          <span
            className={cn(
              "flex h-8 w-full max-w-28 items-center justify-center gap-1.5 rounded-full shadow-sm ring-1 ring-foreground/10",
              l.className
            )}
          >
            <i className="h-3 w-1 rounded-full bg-current" />
            <i className="h-3 w-1 rounded-full bg-current" />
          </span>
          <span className="text-center text-[11px] leading-tight text-muted-foreground">
            {l.name}
          </span>
        </li>
      ))}
    </ul>
  )
}
