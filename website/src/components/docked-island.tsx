import * as React from "react"

import { Island, type Activity, type TourTab } from "@/components/island/island"
import {
  ICamera,
  IFolder,
  IKeys,
  IMusic,
  IRuler,
  ITimer,
} from "@/components/island/island-icons"
import { useIsland } from "@/components/island/island-store"
import { useRealBattery } from "@/components/use-battery"

const TOUR: Record<TourTab, { label: string; icon: React.ReactNode }> = {
  music: { label: "Music", icon: <IMusic /> },
  camera: { label: "Camera", icon: <ICamera /> },
  shelf: { label: "Shelf", icon: <IFolder /> },
  focus: { label: "Focus", icon: <ITimer /> },
}

// The sections that give the docked island something of their own to say
const SECTIONS = [
  "features",
  "mascot",
  "tools",
  "tour",
  "anatomy",
  "privacy",
  "faq",
] as const
type Section = (typeof SECTIONS)[number]

function activityFor(section: Section | null, tab: TourTab): Activity | null {
  switch (section) {
    case "tour":
      return {
        key: `tour-${tab}`,
        icon: TOUR[tab].icon,
        label: TOUR[tab].label,
        detail: "Tour",
      }
    case "tools":
      // The Tools section answers in this island, the way the app does
      return {
        key: "tools",
        icon: <IKeys />,
        label: "Ctrl+Alt+C",
        detail: "Pick a color",
      }
    case "anatomy":
      return {
        key: "anatomy",
        icon: <IRuler />,
        label: "184 × 38 px",
        detail: "at rest",
      }
    case "privacy":
      return {
        key: "privacy",
        icon: <i className="ai-dot" />,
        label: "Nothing leaves your PC",
      }
    default:
      // Features, the mascot and the FAQ show the demo as it is: the mascot,
      // the song or the timer
      return null
  }
}

const DockContext = React.createContext({ navHidden: false })

/** Whether the navbar has stepped aside for the docked island. */
export const useDock = () => React.useContext(DockContext)

/**
 * Once the hero's little desktop scrolls away, a copy of the island hangs
 * from the top of the window and follows the page, with a note for the part
 * in view. The navbar and the island take turns at the top, the way the app
 * tucks itself away: scrolling down shows the island, scrolling up brings the
 * navbar back. Anything the island has to say (a notification, a toast, a
 * download, charging, a game) always gets it.
 */
export function DockProvider({
  tab,
  children,
}: {
  tab: TourTab
  children: React.ReactNode
}) {
  const { state } = useIsland()
  useRealBattery()

  const [stageInView, setStageInView] = React.useState(true)
  const [down, setDown] = React.useState(true)
  const [atEnd, setAtEnd] = React.useState(false)
  const [section, setSection] = React.useState<Section | null>(null)

  // Hidden while any island of the page's own is on screen: the hero's demo
  // or the mascot's playground
  React.useEffect(() => {
    const stages = document.querySelectorAll("[data-island-stage]")
    if (!stages.length) return
    const seen = new Set<Element>()
    const io = new IntersectionObserver((entries) => {
      for (const e of entries)
        if (e.isIntersecting) seen.add(e.target)
        else seen.delete(e.target)
      setStageInView(seen.size > 0)
    })
    stages.forEach((el) => io.observe(el))
    return () => io.disconnect()
  }, [])

  // The part of the page under the middle of the window
  React.useEffect(() => {
    const els = SECTIONS.map((id) => document.getElementById(id)).filter(
      (el): el is HTMLElement => !!el
    )
    const io = new IntersectionObserver(
      (entries) => {
        for (const e of entries)
          if (e.isIntersecting) setSection(e.target.id as Section)
      },
      { rootMargin: "-45% 0px -50% 0px" }
    )
    els.forEach((el) => io.observe(el))
    return () => io.disconnect()
  }, [])

  React.useEffect(() => {
    let last = window.scrollY
    let frame = 0
    const onScroll = () => {
      if (frame) return
      frame = requestAnimationFrame(() => {
        frame = 0
        const y = window.scrollY
        if (Math.abs(y - last) > 6) {
          setDown(y > last)
          last = y
        }
        const root = document.documentElement
        setAtEnd(y + window.innerHeight >= root.scrollHeight - 8)
      })
    }
    window.addEventListener("scroll", onScroll, { passive: true })
    return () => {
      window.removeEventListener("scroll", onScroll)
      cancelAnimationFrame(frame)
    }
  }, [])

  const urgent =
    !!state.download ||
    !!state.peek ||
    !!state.pendingPeek ||
    !!state.toast ||
    !!state.fetch ||
    !!state.game ||
    state.now < state.chargeUntil
  const island = !stageInView && (down || urgent)
  const dock = React.useMemo(() => ({ navHidden: island }), [island])

  const backToDemo = () => {
    const reduce = window.matchMedia("(prefers-reduced-motion: reduce)").matches
    document.querySelector("[data-island-stage]")?.scrollIntoView({
      behavior: reduce ? "auto" : "smooth",
      block: "center",
    })
  }

  return (
    <DockContext.Provider value={dock}>
      {children}
      <div className="pointer-events-none fixed inset-x-0 top-0 z-[60] h-[290px]">
        <Island
          docked
          visible={island}
          activity={atEnd ? null : activityFor(section, tab)}
          sleepy={atEnd}
          onDockedClick={backToDemo}
        />
      </div>
    </DockContext.Provider>
  )
}
