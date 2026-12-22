import * as React from "react"
import {
  RiClipboardLine,
  RiCloudLine,
  RiDrizzleLine,
  RiFileTextLine,
  RiMoonClearLine,
} from "@remixicon/react"

import { PEEKS, TONES, WAVE } from "@/components/island/island-data"
import {
  INext,
  IPause,
  IPrev,
  ISpeaker,
  IWifi,
} from "@/components/island/island-icons"
import { Card, CardDescription, CardHeader, CardTitle } from "@/components/ui/card"
import { CONTAINER } from "@/lib/site"
import { cn } from "@/lib/utils"

import { SectionHeading } from "./section-heading"

type Feature = {
  title: string
  text: string
  span: string
  visual: React.ReactNode
  /** The visual has controls of its own, so it isn't hidden from screen readers */
  live?: boolean
  /** Text beside the visual on wide screens, for the card that spans the grid */
  wide?: boolean
}

const FEATURES: Feature[] = [
  {
    title: "Music with synced lyrics",
    text: "Album art, a waveform you can scrub and controls for Spotify, your browser or any player Windows knows about. Lyrics from LRCLIB fill in line by line, right in the pill, and a skipped song slides in from the side you skipped to.",
    span: "sm:col-span-2 lg:col-span-4",
    visual: <MusicPiece />,
  },
  {
    title: "Two things at once",
    text: "Music and a timer running together? The timer drips out of the pill into its own bubble.",
    span: "lg:col-span-2",
    visual: <SplitPiece />,
  },
  {
    title: "Notifications in their app's color",
    text: "Messages from WhatsApp, Discord or your browser turn the pill into a card that glows in the app's own color. Hover to keep it, click to open the app.",
    span: "lg:col-span-2",
    visual: <NotifyPiece />,
  },
  {
    title: "An inbox for what you missed",
    text: "Notifications that came and went wait inside the island, sorted into messages, screenshots and reminders. Ctrl+Alt+N opens it.",
    span: "lg:col-span-2",
    visual: <InboxPiece />,
  },
  {
    title: "Welcome back",
    text: "Lock your PC, come back later, and the island sums up what came in while you were away, and whether it's raining now.",
    span: "lg:col-span-2",
    visual: <WelcomePiece />,
  },
  {
    title: "Focus and named timers",
    text: "Pomodoro sessions with a daily count, plus timers you name, like Laundry 40m, running side by side.",
    span: "lg:col-span-2",
    visual: <TimersPiece />,
  },
  {
    title: "Shelf and clipboard",
    text: "Drop files on the island to park them for later. Your last ten copies wait one click away.",
    span: "lg:col-span-2",
    visual: <ShelfPiece />,
  },
  {
    title: "Prayer times and weather",
    text: "The next prayer time is worked out on your PC. Weather comes from Open-Meteo, with a heads-up when rain is likely.",
    span: "lg:col-span-2",
    visual: <PrayerPiece />,
  },
  {
    title: "Volume, per app",
    text: "Scroll on the island to change the system volume, or open the mixer to set Spotify, Discord and games on their own.",
    span: "lg:col-span-2",
    visual: <VolumePiece />,
  },
  {
    title: "Meeting mode",
    text: "While another app uses your camera or mic, message text stays hidden and the smaller toasts wait their turn.",
    span: "lg:col-span-2",
    visual: <MeetingPiece />,
  },
  {
    title: "A header you arrange",
    text: "Pick what sits along the top of the open island: the date, prayer time, water, weather, Wi-Fi and battery. Try the switches.",
    span: "lg:col-span-2",
    visual: <HeaderPiece />,
    live: true,
  },
  {
    title: "Four looks",
    text: "Obsidian, Frosted, Album Wash and Pure OLED, with a real blur of whatever sits behind the island.",
    span: "sm:col-span-2 lg:col-span-6",
    visual: <LooksPiece />,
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
          title="Everything fits in one small shape"
        >
          The island stays small until there's something to show, then grows
          just enough to show it.
        </SectionHeading>
        <div className="mt-12 grid gap-4 sm:grid-cols-2 lg:grid-cols-6">
          {FEATURES.map((f) => (
            <Card
              key={f.title}
              className={cn(
                "pt-0",
                f.span,
                f.wide && "lg:flex-row lg:items-stretch lg:py-0"
              )}
            >
              <div
                aria-hidden={f.live ? undefined : true}
                className={cn(
                  "screen flex h-40 shrink-0 items-start justify-center",
                  f.wide && "lg:order-last lg:h-auto lg:min-h-44 lg:flex-1"
                )}
              >
                {f.visual}
              </div>
              <CardHeader
                className={cn(
                  f.wide && "lg:w-96 lg:shrink-0 lg:content-center lg:py-6"
                )}
              >
                <CardTitle className="text-base font-semibold">
                  {f.title}
                </CardTitle>
                <CardDescription className="leading-relaxed">
                  {f.text}
                </CardDescription>
              </CardHeader>
            </Card>
          ))}
        </div>
      </div>
    </section>
  )
}

const MUTED = "text-white/55"
const FAINT = "text-white/40"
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
        stroke="oklch(97% 0.004 285 / 0.2)"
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

/** The mascot's two eyes, on the app's 62 × 24 canvas. */
function Eyes({ className }: { className?: string }) {
  return (
    <svg viewBox="0 0 62 24" className={className}>
      <rect x="15" y="4" width="10" height="16" rx="5" fill="currentColor" />
      <rect x="37" y="4" width="10" height="16" rx="5" fill="currentColor" />
    </svg>
  )
}

function MusicPiece() {
  return (
    <div className="piece flex w-[26rem] max-w-[calc(100%-2rem)] gap-3.5 p-3.5 pb-4 [--pr:26px]">
      <img
        src="/art/peak.webp"
        alt=""
        width={84}
        height={84}
        className="size-[84px] shrink-0 rounded-[14px] object-cover"
      />
      <div className="flex min-w-0 flex-1 flex-col">
        <p className="truncate text-[15px] font-semibold">Pink Hour</p>
        <p className={cn("truncate text-xs", MUTED)}>
          Salt Flats · Long Shadows
        </p>
        <span className="relative mt-3 flex h-5 items-center justify-between">
          {WAVE.filter((_, i) => i % 2 === 0).map((h, i, all) => (
            <i
              key={i}
              className={cn(
                "w-[3px] rounded-full",
                i / all.length < 0.44 ? "bg-primary" : "bg-white/20"
              )}
              style={{ height: h }}
            />
          ))}
        </span>
        <span className="mt-auto flex items-center pt-2 text-[11px]">
          <span className={FAINT}>1:41 / 3:48</span>
          <span className="ml-auto flex items-center gap-3">
            <IPrev className="size-4" />
            <span className="grid size-7 place-items-center rounded-full bg-white text-neutral-950">
              <IPause className="size-3.5" />
            </span>
            <INext className="size-4" />
          </span>
        </span>
      </div>
    </div>
  )
}

function SplitPiece() {
  return (
    <div className="flex items-start gap-1.5">
      <div className="piece flex h-[38px] items-center gap-2 pr-3.5 pl-2 text-[13px] font-semibold">
        <img
          src="/art/peak.webp"
          alt=""
          width={22}
          height={22}
          className="size-[22px] rounded-md object-cover"
        />
        <span className="bg-[linear-gradient(90deg,var(--primary)_58%,oklch(97%_0.004_285/0.55)_58%)] bg-clip-text text-transparent">
          Hum it low
        </span>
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
      <div className="piece relative grid size-[38px] place-items-center rounded-full! text-[11px] font-semibold text-[oklch(83.5%_0.12_66)]">
        <Ring progress={68} color={AMBER} className="absolute inset-1 size-[30px]" />
        <span className="relative">17</span>
      </div>
    </div>
  )
}

function NotifyPiece() {
  const maya = PEEKS[0]
  return (
    <div
      className="piece piece-glow flex h-16 w-[19rem] max-w-[calc(100%-2rem)] items-center gap-3 px-3 [--pr:24px]"
      style={{ "--glow": maya.color } as React.CSSProperties}
    >
      <span
        className="grid size-10 shrink-0 place-items-center rounded-full text-[15px] font-semibold"
        style={{ background: maya.color, color: maya.ink }}
      >
        M
      </span>
      <span className="min-w-0 flex-1 leading-tight">
        <span className="flex items-baseline gap-1.5">
          <span className="truncate text-[13px] font-semibold">Maya</span>
          <span className={cn("shrink-0 text-[11px]", FAINT)}>
            WhatsApp · now
          </span>
        </span>
        <span className={cn("mt-0.5 block truncate text-xs", MUTED)}>
          {maya.text}
        </span>
      </span>
    </div>
  )
}

function InboxPiece() {
  return (
    <div className="piece w-[20rem] max-w-[calc(100%-2rem)] px-3.5 pt-3 pb-3 [--pr:26px]">
      <div className="flex items-center gap-2 text-[13px] font-semibold">
        Notifications
        <span className="rounded-full bg-white/12 px-1.5 text-[10px] leading-4">
          4
        </span>
        <span className={cn("ml-auto text-[11px] font-medium", MUTED)}>
          Clear
        </span>
      </div>
      <div className="mt-2 flex gap-1 text-[10px] font-medium">
        {["All", "Messages", "Screenshots", "Reminders"].map((c, i) => (
          <span
            key={c}
            className={cn(
              "rounded-full px-2 py-0.5",
              i === 0 ? "bg-white text-neutral-950" : "bg-white/8 text-white/60"
            )}
          >
            {c}
          </span>
        ))}
      </div>
      <ul className="mt-2.5 space-y-2">
        {PEEKS.slice(0, 2).map((p, i) => (
          <li key={p.who} className="flex items-center gap-2.5">
            <span
              className="grid size-7 shrink-0 place-items-center rounded-full text-[11px] font-semibold"
              style={{ background: p.color, color: p.ink }}
            >
              {p.who[0]}
            </span>
            <span className="min-w-0 flex-1 leading-tight">
              <span className="flex items-baseline gap-1.5 text-[11px]">
                <span className="font-semibold">{p.who}</span>
                <span className={FAINT}>{i === 0 ? "2m ago" : "9m ago"}</span>
              </span>
              <span className={cn("block truncate text-[11px]", MUTED)}>
                {p.text}
              </span>
            </span>
          </li>
        ))}
      </ul>
    </div>
  )
}

function WelcomePiece() {
  return (
    <div
      className="piece piece-glow flex h-[72px] w-[20rem] max-w-[calc(100%-2rem)] items-center gap-3 px-3 [--pr:26px]"
      style={{ "--glow": TONES.accent } as React.CSSProperties}
    >
      <span className="grid size-11 shrink-0 place-items-center rounded-full bg-white/6">
        <svg viewBox="0 0 62 24" className="w-10" fill="none">
          <path
            d="M16 14.5l4-5 4 5M38 14.5l4-5 4 5"
            stroke="currentColor"
            strokeWidth="2.6"
            strokeLinecap="round"
            strokeLinejoin="round"
          />
        </svg>
      </span>
      <span className="min-w-0 flex-1 leading-tight">
        <span className="block text-[10px] font-semibold tracking-[0.05em] text-primary">
          AWAY 2 H 15 MIN
        </span>
        <span className="mt-0.5 block text-[13px] font-semibold">
          Welcome back
        </span>
        <span className={cn("mt-0.5 block truncate text-xs", MUTED)}>
          3 messages · 1 screenshot · Raining now
        </span>
      </span>
    </div>
  )
}

function TimersPiece() {
  return (
    <div className="piece w-[15.5rem] space-y-2.5 px-3.5 pt-3 pb-3.5 text-[13px] font-semibold [--pr:24px]">
      <div className="flex items-center gap-2">
        <Ring progress={74} color={AMBER} className="size-5" />
        Focus
        <span className="ml-auto text-[oklch(83.5%_0.12_66)]">18:42</span>
      </div>
      <div className="flex items-center gap-1.5 text-[11px] font-medium">
        {[1, 1, 1, 0].map((done, i) => (
          <i
            key={i}
            className={cn(
              "size-1.5 rounded-full",
              done ? "bg-[oklch(83.5%_0.12_66)]" : "bg-white/20"
            )}
          />
        ))}
        <span className={cn("ml-1", MUTED)}>3 sessions today</span>
      </div>
      <div className="flex items-center gap-2 border-t border-white/8 pt-2.5">
        <Ring progress={35} color={SKY} className="size-5" />
        Laundry
        <span className={cn("ml-auto", MUTED)}>40m</span>
      </div>
    </div>
  )
}

function ShelfPiece() {
  const file =
    "flex w-14 flex-col items-center gap-1 rounded-xl bg-white/8 px-1 pt-1.5 pb-1"
  return (
    <div className="piece w-[16rem] p-2 [--pr:22px]">
      <div className="flex items-center gap-1.5">
        <span className={file}>
          <img
            src="/art/dunes.webp"
            alt=""
            width={28}
            height={20}
            className="h-5 w-7 rounded-[5px] object-cover"
          />
          <span className="w-full truncate text-center text-[10px] text-white/70">
            dunes.jpg
          </span>
        </span>
        <span className={file}>
          <RiFileTextLine className="size-5 text-[oklch(75%_0.13_20)]" />
          <span className="w-full truncate text-center text-[10px] text-white/70">
            report.pdf
          </span>
        </span>
        <span className={file}>
          <RiFileTextLine className="size-5 text-[oklch(75%_0.11_245)]" />
          <span className="w-full truncate text-center text-[10px] text-white/70">
            notes.md
          </span>
        </span>
        <span className={cn("px-1.5 text-xs font-semibold", MUTED)}>+2</span>
      </div>
      <div className="mt-2 flex h-8 items-center gap-2 rounded-xl bg-white/6 px-2.5 text-xs">
        <RiClipboardLine className={cn("size-3.5 shrink-0", MUTED)} />
        <span className="truncate">“See you at 7 by the gate”</span>
      </div>
    </div>
  )
}

function PrayerPiece() {
  return (
    <div className="piece flex h-[38px] items-center gap-2 px-3.5 text-[13px] font-semibold">
      <RiMoonClearLine className="size-4 text-[oklch(83.5%_0.12_66)]" />
      Maghrib
      <span className={MUTED}>in 24 min</span>
      <span className="mx-1 h-3.5 w-px bg-white/15" />
      <RiDrizzleLine className="size-4 text-[oklch(78%_0.11_235)]" />
      <span className={MUTED}>Rain at 16:00</span>
    </div>
  )
}

const MIXER = [
  { name: "Spotify", level: 72 },
  { name: "Discord", level: 45 },
  { name: "Games", level: 90 },
]

function VolumePiece() {
  return (
    <div className="piece w-[16.5rem] space-y-2.5 px-3.5 pt-3 pb-3.5 [--pr:24px]">
      {MIXER.map((app) => (
        <div
          key={app.name}
          className="flex items-center gap-2.5 text-[11px] font-medium"
        >
          <span className="w-12 truncate text-white/80">{app.name}</span>
          <span className="h-1.5 flex-1 overflow-hidden rounded-full bg-white/15">
            <span
              className="block h-full rounded-full bg-primary"
              style={{ width: `${app.level}%` }}
            />
          </span>
          <span className={cn("w-6 text-right", FAINT)}>{app.level}</span>
        </div>
      ))}
    </div>
  )
}

function MeetingPiece() {
  return (
    <div className="piece flex h-14 w-[18rem] max-w-[calc(100%-2rem)] items-center gap-2.5 px-3 [--pr:22px]">
      <span className="grid size-8 shrink-0 place-items-center rounded-full bg-white/10 text-sm font-semibold">
        M
      </span>
      <span className="min-w-0 flex-1 leading-tight">
        <span className="block truncate text-[13px] font-semibold">Maya</span>
        <span className={cn("block truncate text-xs", MUTED)}>
          Hidden while you're in a call
        </span>
      </span>
      <span className="size-2 shrink-0 rounded-full bg-[oklch(78%_0.15_60)]" />
    </div>
  )
}

const HEADER_ITEMS = [
  { id: "date", label: "Date" },
  { id: "prayer", label: "Prayer" },
  { id: "water", label: "Water" },
  { id: "weather", label: "Weather" },
  { id: "wifi", label: "Wi-Fi" },
  { id: "battery", label: "Battery" },
] as const
type HeaderItem = (typeof HEADER_ITEMS)[number]["id"]

/** Settings › Appearance › Header, in miniature: the switches really hide things. */
function HeaderPiece() {
  const [hidden, setHidden] = React.useState<Set<HeaderItem>>(
    () => new Set(["water"])
  )
  const toggle = (id: HeaderItem) =>
    setHidden((h) => {
      const next = new Set(h)
      if (next.has(id)) next.delete(id)
      else next.add(id)
      return next
    })
  const item = (id: HeaderItem, children: React.ReactNode) => (
    <span
      className="grid transition-[grid-template-columns,opacity] duration-300 ease-out motion-reduce:transition-none"
      style={{
        gridTemplateColumns: hidden.has(id) ? "0fr" : "1fr",
        opacity: hidden.has(id) ? 0 : 1,
      }}
    >
      <span className="flex min-w-0 items-center gap-1 overflow-hidden whitespace-nowrap">
        {children}
      </span>
    </span>
  )

  return (
    <div className="flex w-full flex-col items-center self-stretch">
      <div
        aria-hidden="true"
        className="piece flex h-10 items-center gap-2 px-3.5 text-[11px] text-white/60 [--pr:16px]"
      >
        {item("date", <span>Tue, 22 Dec</span>)}
        {item(
          "prayer",
          <>
            <RiMoonClearLine className="size-3.5 text-[oklch(83.5%_0.12_66)]" />
            17:52
          </>
        )}
        <span className="size-2 rounded-full bg-[oklch(24%_0.02_260)] ring-[1.5px] ring-white/8" />
        {item(
          "water",
          <span className="flex gap-0.5">
            {Array.from({ length: 8 }, (_, i) => (
              <i
                key={i}
                className={cn(
                  "h-2 w-[3px] rounded-full",
                  i < 5 ? "bg-[oklch(80%_0.1_240)]" : "bg-white/20"
                )}
              />
            ))}
          </span>
        )}
        {item(
          "weather",
          <>
            <RiCloudLine className="size-3.5" />
            27°
          </>
        )}
        <ISpeaker className="size-3.5" />
        {item("wifi", <IWifi className="size-3.5" />)}
        {item(
          "battery",
          <>
            <span className="relative h-2.5 w-[19px] rounded-[3px] ring-[1.2px] ring-white/60">
              <i className="absolute inset-y-[2px] left-[2px] w-[9px] rounded-[1px] bg-white" />
            </span>
            64%
          </>
        )}
      </div>
      <div
        role="group"
        aria-label="Header items"
        className="mt-auto mb-3 flex flex-wrap justify-center gap-1 px-3"
      >
        {HEADER_ITEMS.map((it) => (
          <button
            key={it.id}
            type="button"
            aria-pressed={!hidden.has(it.id)}
            onClick={() => toggle(it.id)}
            className="h-6 rounded-full border px-2 text-[11px] font-medium text-muted-foreground transition-colors outline-none hover:text-foreground focus-visible:ring-3 focus-visible:ring-ring/40 aria-pressed:border-transparent aria-pressed:bg-foreground aria-pressed:text-background"
          >
            {it.label}
          </button>
        ))}
      </div>
    </div>
  )
}

const LOOKS = [
  {
    name: "Obsidian",
    pill: "bg-[linear-gradient(to_bottom,oklch(24%_0.01_285),oklch(11%_0.006_285))] text-white",
  },
  {
    name: "Frosted",
    pill: "bg-white/30 text-white ring-1 ring-white/30 backdrop-blur-md",
  },
  {
    name: "Album Wash",
    pill: "bg-[linear-gradient(to_bottom,oklch(62%_0.11_350),oklch(36%_0.1_330))] text-white",
  },
  { name: "Pure OLED", pill: "bg-black text-white" },
]

/** The same wallpaper four times, with the island in each look hanging from the top */
function LooksPiece() {
  return (
    <ul className="grid w-full max-w-2xl grid-cols-2 content-center gap-x-3 gap-y-4 px-5 py-5 sm:grid-cols-4">
      {LOOKS.map((l) => (
        <li key={l.name} className="flex flex-col items-center gap-2">
          <span className="relative flex aspect-[16/10] w-full justify-center overflow-hidden rounded-lg bg-[url(/art/dunes.webp)] bg-cover bg-center shadow-sm ring-1 ring-foreground/10">
            <span
              className={cn(
                "flex h-4 w-[44%] items-center justify-center rounded-b-[8px]",
                l.pill
              )}
            >
              <Eyes className="w-5" />
            </span>
          </span>
          <span className="text-center text-xs text-muted-foreground">
            {l.name}
          </span>
        </li>
      ))}
    </ul>
  )
}
