import * as React from "react"

import { DockProvider } from "@/components/docked-island"
import type { TourTab } from "@/components/island/island"
import { IslandProvider } from "@/components/island/island-store"
import { Anatomy } from "@/sections/anatomy"
import { Cta } from "@/sections/cta"
import { Faq } from "@/sections/faq"
import { Features } from "@/sections/features"
import { Hero } from "@/sections/hero"
import { Mascot } from "@/sections/mascot"
import { Privacy } from "@/sections/privacy"
import { SiteFooter } from "@/sections/site-footer"
import { SiteHeader } from "@/sections/site-header"
import { Tools } from "@/sections/tools"
import { Tour } from "@/sections/tour"

export default function App() {
  const [tab, setTab] = React.useState<TourTab>("music")

  // The island's dock jumps to the same tab in the tour.
  const goTour = React.useCallback((next: TourTab) => {
    setTab(next)
    const reduce = window.matchMedia("(prefers-reduced-motion: reduce)").matches
    requestAnimationFrame(() => {
      document
        .getElementById("tour")
        ?.scrollIntoView({ behavior: reduce ? "auto" : "smooth" })
      document
        .getElementById(`tour-tab-${next}`)
        ?.focus({ preventScroll: true })
    })
  }, [])

  // One island state for the whole page: the hero's demo and the copy that
  // follows the page down share it.
  return (
    <IslandProvider>
      <DockProvider tab={tab}>
        <div className="flex min-h-svh flex-col">
          <a
            href="#main"
            className="sr-only z-[60] rounded-lg bg-background px-3 py-2 text-sm font-medium focus:not-sr-only focus:fixed focus:top-3 focus:left-3 focus:ring-3 focus:ring-ring/30"
          >
            Skip to content
          </a>
          <SiteHeader />
          <main id="main" className="flex-1">
            <Hero onTour={goTour} />
            <Features />
            <Mascot />
            <Tools />
            <Tour value={tab} onValueChange={setTab} />
            <Anatomy />
            <Privacy />
            <Faq />
            <Cta />
          </main>
          <SiteFooter />
        </div>
      </DockProvider>
    </IslandProvider>
  )
}
