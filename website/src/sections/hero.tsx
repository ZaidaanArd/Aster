import * as React from "react"
import {
  RiArrowUpSLine,
  RiBattery2ChargeLine,
  RiBattery2Line,
  RiFolder3Fill,
  RiGithubFill,
  RiMailFill,
  RiMusic2Fill,
  RiNotification3Line,
  RiPauseFill,
  RiPlayFill,
  RiSearchLine,
  RiTerminalBoxFill,
  RiTimerLine,
  RiVolumeUpLine,
  RiWifiLine,
  RiWindowsFill,
} from "@remixicon/react"

import { AsterMark } from "@/components/aster-mark"
import { Island, type TourTab } from "@/components/island/island"
import { useIsland } from "@/components/island/island-store"
import { Button, buttonVariants } from "@/components/ui/button"
import { CONTAINER, SITE } from "@/lib/site"
import { cn } from "@/lib/utils"

export function Hero({ onTour }: { onTour: (tab: TourTab) => void }) {
  const { startDownload } = useIsland()
  return (
    <section id="top" className="relative">
      <div
        className={cn(
          CONTAINER,
          "flex flex-col items-center pt-16 pb-20 text-center sm:pt-24 sm:pb-28"
        )}
      >
        <a
          href="#tools"
          className="enter mb-6 inline-flex max-w-full items-center gap-2 rounded-full border bg-card/70 py-1 pr-3.5 pl-1.5 text-sm text-muted-foreground shadow-xs transition-colors outline-none [--enter-delay:60ms] hover:text-foreground focus-visible:ring-3 focus-visible:ring-ring/40"
        >
          <span className="shrink-0 rounded-full bg-primary px-2 py-0.5 text-xs font-semibold text-primary-foreground">
            New in 0.13
          </span>
          <span className="truncate sm:hidden">
            Game mode and a color picker
          </span>
          <span className="hidden truncate sm:block">
            Game mode, a color picker and keyboard shortcuts
          </span>
        </a>
        <h1 className="enter max-w-3xl text-4xl font-semibold tracking-tight [--enter-delay:120ms] sm:text-5xl lg:text-6xl">
          A tiny island at the top of your Windows screen
        </h1>
        <p className="enter mt-5 max-w-2xl text-base text-muted-foreground [--enter-delay:240ms] sm:text-lg">
          Aster shows the song that's playing with its lyrics, counts down your
          focus sessions and lets notifications peek in. In between, a small
          face keeps you company. Hover to open it; move away and it tucks
          itself back in.
        </p>
        <div className="enter mt-8 flex w-full flex-col justify-center gap-3 [--enter-delay:340ms] sm:w-auto sm:flex-row">
          <a
            href={SITE.download}
            onClick={startDownload}
            className={buttonVariants({ size: "lg" })}
          >
            <RiWindowsFill data-icon="inline-start" />
            Download for Windows
          </a>
          <a
            href={SITE.repo}
            target="_blank"
            rel="noreferrer"
            className={buttonVariants({ size: "lg", variant: "outline" })}
          >
            <RiGithubFill data-icon="inline-start" />
            View the source
          </a>
        </div>
        <p className="enter mt-4 text-xs text-muted-foreground [--enter-delay:420ms]">
          Free and open source. A {SITE.installerSize} installer that needs no
          account and no admin rights.
        </p>

        <Stage onTour={onTour} />
      </div>
    </section>
  )
}

/** A small Windows desktop with the live island hanging from its top edge, and a row of things to try. */
function Stage({ onTour }: { onTour: (tab: TourTab) => void }) {
  const { state, togglePlay, toggleFocus, showPeek, togglePlug } = useIsland()

  return (
    <div className="enter-stage mt-14 w-full max-w-4xl overflow-hidden rounded-[min(var(--radius-4xl),24px)] border bg-card shadow-sm [--enter-delay:520ms] sm:mt-16">
      {/* data-island-stage: the docked island waits until this leaves the screen */}
      <div
        data-island-stage=""
        className="desk relative h-80 overflow-hidden sm:h-[24rem]"
      >
        {/* A pink glow under the island */}
        <div
          aria-hidden="true"
          className="enter-glow absolute inset-0 bg-[radial-gradient(60%_70%_at_50%_0%,color-mix(in_oklch,var(--primary)_30%,transparent),transparent_75%)] [--enter-delay:1150ms]"
        />
        <Island onTour={onTour} bootDelay={1150} />
        <p className="absolute inset-x-0 bottom-14 flex justify-center px-4">
          <span className="rounded-full bg-background/60 px-3 py-1 text-xs text-muted-foreground backdrop-blur-sm">
            <span className="pointer-coarse:hidden">
              Hover the island to open it. Scroll on it to change the volume.
            </span>
            <span className="hidden pointer-coarse:inline">
              Tap the island to open it.
            </span>
          </span>
        </p>
        <Taskbar />
      </div>
      <div className="flex flex-wrap items-center justify-center gap-2 border-t bg-background/60 p-3">
        <span className="mr-1 hidden text-xs font-medium text-muted-foreground sm:inline">
          Try it
        </span>
        <Button
          variant="outline"
          size="sm"
          aria-pressed={state.playing}
          onClick={togglePlay}
        >
          {state.playing ? (
            <RiPauseFill data-icon="inline-start" />
          ) : (
            <RiPlayFill data-icon="inline-start" />
          )}
          {state.playing ? "Pause music" : "Play music"}
        </Button>
        <Button
          variant="outline"
          size="sm"
          aria-pressed={!!state.timer}
          onClick={toggleFocus}
        >
          <RiTimerLine data-icon="inline-start" />
          {state.timer ? "Stop focus timer" : "Start focus timer"}
        </Button>
        <Button variant="outline" size="sm" onClick={showPeek}>
          <RiNotification3Line data-icon="inline-start" />
          Send a notification
        </Button>
        <Button
          variant="outline"
          size="sm"
          aria-pressed={state.plugged}
          onClick={togglePlug}
        >
          <RiBattery2ChargeLine data-icon="inline-start" />
          {state.plugged ? "Unplug charger" : "Plug in charger"}
        </Button>
      </div>
    </div>
  )
}

/** The visitor's own time, as the taskbar shows it, kept to the minute. */
function useClock() {
  const [now, setNow] = React.useState(() => new Date())
  React.useEffect(() => {
    let id = 0
    const tick = () => {
      setNow(new Date())
      id = window.setTimeout(tick, 60_000 - (Date.now() % 60_000) + 50)
    }
    id = window.setTimeout(tick, 60_000 - (Date.now() % 60_000) + 50)
    return () => window.clearTimeout(id)
  }, [])
  return now
}

const APPS = [
  { Icon: RiWindowsFill, label: "Start", tone: "text-sky-500", wide: true },
  { Icon: RiSearchLine, label: "Search", tone: "text-foreground/70" },
  { Icon: RiFolder3Fill, label: "Files", tone: "text-amber-400", wide: true },
  { Icon: RiTerminalBoxFill, label: "Terminal", tone: "text-foreground/80" },
  { Icon: RiMusic2Fill, label: "Music", tone: "text-primary", wide: true },
  { Icon: RiMailFill, label: "Mail", tone: "text-sky-400" },
] as const

/**
 * A taskbar along the bottom of the little desktop: a few apps in the middle,
 * and the tray with Aster's icon, the battery and the visitor's real clock.
 */
function Taskbar() {
  const { state } = useIsland()
  const now = useClock()
  const time = now.toLocaleTimeString(undefined, {
    hour: "2-digit",
    minute: "2-digit",
  })
  const date = now.toLocaleDateString(undefined, {
    day: "numeric",
    month: "numeric",
    year: "numeric",
  })
  const Battery = state.plugged ? RiBattery2ChargeLine : RiBattery2Line

  return (
    <div
      aria-hidden="true"
      className="desk-taskbar absolute inset-x-0 bottom-0 flex h-10 items-center px-2 text-foreground"
    >
      {/* Centred as Windows 11 has them; on a phone there's no room beside
          the tray, so they sit on the left, as its "Left" alignment does */}
      <div className="flex items-center gap-1 sm:absolute sm:left-1/2 sm:-translate-x-1/2">
        {APPS.map(({ Icon, label, tone, ...rest }) => (
          <span
            key={label}
            title={label}
            className={cn(
              "relative grid size-8 place-items-center rounded-md",
              !("wide" in rest) && "max-sm:hidden"
            )}
          >
            <Icon className={cn("size-[18px]", tone)} />
            {/* The music app is "running" while the demo plays */}
            {label === "Music" && state.playing && (
              <i className="absolute bottom-0.5 h-[3px] w-2.5 rounded-full bg-primary" />
            )}
          </span>
        ))}
      </div>
      <div className="ml-auto flex items-center gap-2.5 pr-1 text-[11px] leading-tight">
        <RiArrowUpSLine className="size-4 opacity-70 max-sm:hidden" />
        <span title="Aster" className="grid place-items-center">
          <AsterMark
            className="w-[18px] drop-shadow-[0_0_0.5px_rgb(255_255_255/0.6)]"
            sparkle={false}
          />
        </span>
        <span className="flex items-center gap-1.5 max-sm:hidden">
          <RiWifiLine className="size-[15px]" />
          <RiVolumeUpLine className="size-[15px]" />
        </span>
        <span className="flex items-center gap-1">
          <Battery className="size-[15px]" />
          <span className="tabular-nums">{state.battery.level}%</span>
        </span>
        <span className="flex flex-col items-end tabular-nums">
          <span>{time}</span>
          <span className="opacity-70 max-sm:hidden">{date}</span>
        </span>
      </div>
    </div>
  )
}
