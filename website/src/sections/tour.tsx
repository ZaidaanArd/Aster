import * as React from "react"
import { Tabs as TabsPrimitive } from "@base-ui/react/tabs"
import {
  RiCameraLine,
  RiFolder3Line,
  RiMusic2Line,
  RiTimerLine,
} from "@remixicon/react"

import type { TourTab } from "@/components/island/island"
import { TabsContent, TabsList, TabsTrigger } from "@/components/ui/tabs"
import { CONTAINER } from "@/lib/site"
import { cn } from "@/lib/utils"
import { Reveal } from "@/components/reveal"

import { SectionHeading } from "./section-heading"

// Real captures from the app, at 2x. Panels are 498 × 251; Camera grows to 558 × 315.
const TABS: {
  value: TourTab
  label: string
  icon: typeof RiMusic2Line
  src: string
  w: number
  h: number
  alt: string
  text: string
  shape: string
}[] = [
  {
    value: "music",
    label: "Music",
    icon: RiMusic2Line,
    src: "/tabs/music.webp",
    w: 996,
    h: 502,
    alt: "Aster's Music tab: album art with a vinyl record, the song title, a waveform seek bar, playback controls and the tab dock.",
    text: "Album art, a live waveform and lyrics that keep time. When more than one player is going, pick which one to control.",
    shape: "w-[89.3%] rounded-[5.22%/10.36%]",
  },
  {
    value: "camera",
    label: "Camera",
    icon: RiCameraLine,
    src: "/tabs/camera.webp",
    w: 1116,
    h: 630,
    alt: "Aster's Camera tab: a live viewfinder with a shutter button and a mirror toggle beside it.",
    text: "A quick mirror before a call. Photos are saved to Pictures\\Aster\\Camera, and the camera is only on while this tab is open.",
    shape: "w-full rounded-[4.66%/8.25%]",
  },
  {
    value: "shelf",
    label: "Shelf",
    icon: RiFolder3Line,
    src: "/tabs/shelf.webp",
    w: 996,
    h: 502,
    alt: "Aster's Shelf tab: a drop zone for files on the left and a list of parked files on the right.",
    text: "Park up to eight files, then drag them out to Explorer, Discord or an email. Your clipboard history lives here too.",
    shape: "w-[89.3%] rounded-[5.22%/10.36%]",
  },
  {
    value: "focus",
    label: "Focus",
    icon: RiTimerLine,
    src: "/tabs/focus.webp",
    w: 996,
    h: 502,
    alt: "Aster's Focus tab: an amber countdown ring with start and reset buttons and today's session count.",
    text: "A 25-minute focus session with an amber ring, a count of today's sessions and a nudge when it's time for a break.",
    shape: "w-[89.3%] rounded-[5.22%/10.36%]",
  },
]

// Tailwind's `lg` is 64rem, so this flips exactly when the lg: classes do.
const LG = "(min-width: 64rem)"

function useMediaQuery(query: string) {
  const subscribe = React.useCallback(
    (onChange: () => void) => {
      const mql = window.matchMedia(query)
      mql.addEventListener("change", onChange)
      return () => mql.removeEventListener("change", onChange)
    },
    [query]
  )
  return React.useSyncExternalStore(
    subscribe,
    () => window.matchMedia(query).matches,
    () => false
  )
}

export function Tour({
  value,
  onValueChange,
}: {
  value: TourTab
  onValueChange: (v: TourTab) => void
}) {
  // A column of tabs on lg, so the arrow keys follow it: up/down there,
  // left/right in the row above the picture on smaller screens.
  const wide = useMediaQuery(LG)

  return (
    <section
      aria-labelledby="tour-title"
      id="tour"
      className="border-t py-20 sm:py-28"
    >
      <div className={CONTAINER}>
        <SectionHeading
          id="tour-title"
          eyebrow="Tour"
          title="Open it up and there are four tabs"
        >
          These are real captures from the app, not mock-ups.
        </SectionHeading>

        <Reveal delay={80}>
          {/* Base UI's root, not the ui Tabs: that wrapper keeps `orientation`
              for its own styles and never passes it on, so the arrow keys
              would stay left/right in the column. */}
          <TabsPrimitive.Root
            data-slot="tabs"
            value={value}
            onValueChange={(v) => onValueChange(v as TourTab)}
            orientation={wide ? "vertical" : "horizontal"}
            className="group/tabs mt-10 grid grid-cols-1 gap-6 lg:grid-cols-[18rem_minmax(0,1fr)] lg:items-center lg:gap-10"
          >
            <TabsList
              aria-label="Island tabs"
              // min-h on lg holds the tallest open tab (Camera), so the rows
              // above the open one stay put when it changes.
              className="h-10! w-full max-w-md p-1 sm:w-fit lg:h-auto! lg:min-h-80 lg:w-full lg:items-stretch lg:justify-start lg:gap-1 lg:bg-transparent lg:p-0"
            >
              {TABS.map((t) => (
                <TabsTrigger
                  key={t.value}
                  value={t.value}
                  id={`tour-tab-${t.value}`}
                  aria-label={t.label}
                  // Tight padding on phones keeps all four in one row at 360px.
                  className="group/trigger sm:px-3 lg:h-auto lg:flex-none lg:flex-col lg:items-start lg:gap-0 lg:px-4 lg:py-3 lg:text-left lg:whitespace-normal lg:aria-[selected=false]:hover:bg-muted/50 lg:dark:aria-[selected=false]:hover:bg-muted/30 lg:data-active:bg-muted lg:dark:data-active:bg-muted/60"
                >
                  <span className="flex items-center gap-1.5 lg:gap-2">
                    <t.icon />
                    {t.label}
                  </span>
                  {/* Opens under the label of the active tab only. The panel
                      repeats it for screen readers, so it's hidden here. */}
                  <span
                    aria-hidden
                    className="hidden grid-rows-[0fr] transition-[grid-template-rows] duration-300 ease-out group-data-active/trigger:grid-rows-[1fr] motion-reduce:transition-none lg:grid"
                  >
                    <span className="min-h-0 overflow-hidden">
                      <span className="block pt-1.5 pl-6 text-sm leading-relaxed font-normal text-muted-foreground">
                        {t.text}
                      </span>
                    </span>
                  </span>
                </TabsTrigger>
              ))}
            </TabsList>

            {TABS.map((t) => (
              <TabsContent key={t.value} value={t.value} className="grid gap-5">
                {/* Fixed height on lg: Camera's capture is taller than the rest. */}
                <div className="grid place-items-center overflow-hidden rounded-[min(var(--radius-4xl),24px)] border bg-muted/40 px-4 py-8 sm:px-10 sm:py-12 lg:min-h-[28rem]">
                  <img
                    src={t.src}
                    width={t.w}
                    height={t.h}
                    alt={t.alt}
                    loading="lazy"
                    decoding="async"
                    className={cn(
                      "h-auto max-w-[620px] shadow-[0_30px_60px_-28px_oklch(6%_0.02_268/0.8)]",
                      t.shape
                    )}
                  />
                </div>
                <div className="lg:sr-only">
                  <h3 className="text-lg font-semibold">{t.label}</h3>
                  <p className="mt-2 text-sm leading-relaxed text-muted-foreground">
                    {t.text}
                  </p>
                </div>
              </TabsContent>
            ))}
          </TabsPrimitive.Root>
        </Reveal>
      </div>
    </section>
  )
}
