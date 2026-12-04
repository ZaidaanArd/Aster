import {
  RiBattery2ChargeLine,
  RiGithubFill,
  RiNotification3Line,
  RiPauseFill,
  RiPlayFill,
  RiTimerLine,
  RiWindowsFill,
} from "@remixicon/react"

import { Island, type TourTab } from "@/components/island/island"
import { IslandProvider, useIsland } from "@/components/island/island-store"
import { Button, buttonVariants } from "@/components/ui/button"
import { CONTAINER, SITE } from "@/lib/site"
import { cn } from "@/lib/utils"

export function Hero({ onTour }: { onTour: (tab: TourTab) => void }) {
  return (
    <section id="top" className="relative">
      <div
        className={cn(
          CONTAINER,
          "flex flex-col items-center pt-16 pb-20 text-center sm:pt-24 sm:pb-28"
        )}
      >
        <h1 className="enter max-w-3xl text-4xl font-semibold tracking-tight [--enter-delay:120ms] sm:text-5xl lg:text-6xl">
          A tiny island at the top of your Windows screen
        </h1>
        <p className="enter mt-5 max-w-2xl text-base text-muted-foreground [--enter-delay:240ms] sm:text-lg">
          Aster shows the song that's playing with its lyrics, counts down your
          focus sessions and lets notifications peek in. Hover to open it. Move
          away and it tucks itself back in.
        </p>
        <div className="enter mt-8 flex w-full flex-col justify-center gap-3 [--enter-delay:340ms] sm:w-auto sm:flex-row">
          <a href={SITE.download} className={buttonVariants({ size: "lg" })}>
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
          Free and open source · {SITE.installerSize} installer · no account, no
          admin rights
        </p>

        <IslandProvider>
          <Stage onTour={onTour} />
        </IslandProvider>
      </div>
    </section>
  )
}

/** A "screen" with the live island hanging from its top edge, and a row of things to try. */
function Stage({ onTour }: { onTour: (tab: TourTab) => void }) {
  const { state, togglePlay, toggleFocus, showPeek, togglePlug } = useIsland()

  return (
    <div className="enter-stage mt-14 w-full max-w-4xl overflow-hidden rounded-[min(var(--radius-4xl),24px)] border bg-card shadow-sm [--enter-delay:520ms] sm:mt-16">
      <div className="relative h-72 overflow-hidden bg-muted/50 sm:h-[22rem] dark:bg-muted/60">
        {/* A soft wallpaper: a pink glow under the island, and a faint dot grid */}
        <div
          aria-hidden="true"
          className="enter-glow absolute inset-0 bg-[radial-gradient(60%_70%_at_50%_0%,color-mix(in_oklch,var(--primary)_30%,transparent),transparent_75%)] [--enter-delay:1150ms]"
        />
        <div
          aria-hidden="true"
          className="absolute inset-0 bg-[radial-gradient(color-mix(in_oklch,var(--foreground)_14%,transparent)_1px,transparent_1px)] [mask-image:linear-gradient(to_bottom,black_20%,transparent_85%)] bg-size-[18px_18px]"
        />
        <Island onTour={onTour} bootDelay={1150} />
        <p className="absolute inset-x-0 bottom-4 px-4 text-xs text-muted-foreground">
          <span className="pointer-coarse:hidden">
            Hover the island to open it. Scroll on it to change the volume.
          </span>
          <span className="hidden pointer-coarse:inline">
            Tap the island to open it.
          </span>
        </p>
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
