import * as React from "react"
import { flushSync } from "react-dom"
import { RiMoonLine, RiSunLine } from "@remixicon/react"

import { useTheme } from "@/components/theme-provider"
import { Button } from "@/components/ui/button"
import {
  Tooltip,
  TooltipContent,
  TooltipTrigger,
} from "@/components/ui/tooltip"

type Reveal = { x: number; y: number; radius: number }

/**
 * Chromium and Safari: a view transition, so the new page itself grows out of
 * the button. The circle is a CSS animation (.theme-reveal in index.css) so
 * it is in place on the transition's very first frame.
 */
function revealWithSnapshots({ x, y, radius }: Reveal, apply: () => void) {
  const root = document.documentElement
  root.style.setProperty("--reveal-x", `${x}px`)
  root.style.setProperty("--reveal-y", `${y}px`)
  root.style.setProperty("--reveal-r", `${radius}px`)
  root.classList.add("theme-reveal")

  const transition = document.startViewTransition(() => flushSync(apply))
  transition.ready.catch(() => {})
  return transition.finished.finally(() => {
    root.classList.remove("theme-reveal")
    for (const name of ["--reveal-x", "--reveal-y", "--reveal-r"]) {
      root.style.removeProperty(name)
    }
  })
}

/** The element at the same place in the copy as `element` is in the page. */
function twinOf(element: Element, copy: Element) {
  const path: number[] = []
  for (let node = element; node !== document.body;) {
    const parent = node.parentElement
    if (!parent) return undefined
    path.push(Array.prototype.indexOf.call(parent.children, node))
    node = parent
  }
  let twin: Element | undefined = copy
  for (let i = path.length - 1; i >= 0 && twin; i--)
    twin = twin.children[path[i]]
  return twin
}

/**
 * Starts the copy's CSS animations where the page's own are, so nothing in it
 * replays its entrance or jumps back to the start of a loop.
 */
function matchAnimations(live: CSSAnimation[], copy: HTMLElement) {
  const copies = copy
    .getAnimations({ subtree: true })
    .filter((a): a is CSSAnimation => a instanceof CSSAnimation)
  const unmatched = new Set(copies)
  for (const animation of live) {
    const effect = animation.effect as KeyframeEffect | null
    if (!effect?.target) continue
    const target = twinOf(effect.target, copy)
    const twin = copies.find((a) => {
      const e = a.effect as KeyframeEffect | null
      return (
        unmatched.has(a) &&
        e?.target === target &&
        e?.pseudoElement === effect.pseudoElement &&
        a.animationName === animation.animationName
      )
    })
    if (!twin || animation.currentTime === null) continue
    twin.currentTime = animation.currentTime
    unmatched.delete(twin)
  }
  // Whatever is left had already finished on the page
  for (const animation of unmatched) {
    try {
      animation.finish()
    } catch {
      // an endless animation can't finish; leave it running
    }
  }
}

/**
 * Firefox and Zen: their view transitions can show a blank page for a frame
 * (Mozilla bug 1964210), so there the old page is a copy laid over the real
 * one instead of a snapshot. The real page switches theme underneath at once
 * and a hole grows in the copy, from the button, until none of it is left.
 */
function revealWithCopy(
  { x, y, radius }: Reveal,
  current: "light" | "dark",
  apply: () => void
) {
  const root = document.documentElement
  const width = root.clientWidth
  const height = root.clientHeight
  // The viewport with a circle of radius r cut out around the button
  const holed = (r: number) =>
    `path(evenodd, "M0 0H${width}V${height}H0Z M${x - r} ${y}A${r} ${r} 0 1 0 ${x + r} ${y}A${r} ${r} 0 1 0 ${x - r} ${y}Z")`

  const live = document
    .getAnimations()
    .filter((a): a is CSSAnimation => a instanceof CSSAnimation)
  const copy = document.createElement("div")
  // .light / .dark keep the copy in the old theme's colours
  copy.className = `theme-copy ${current}`
  copy.setAttribute("aria-hidden", "true")
  copy.inert = true
  copy.style.width = `${width}px`
  copy.style.height = `${height}px`
  copy.style.clipPath = holed(0)
  // Cloned scripts don't run again
  for (const child of document.body.children) copy.append(child.cloneNode(true))
  document.body.append(copy)
  copy.scrollTo(window.scrollX, window.scrollY)
  matchAnimations(live, copy)

  // Same task as the copy going in, so no frame shows the new theme uncovered
  flushSync(apply)
  return copy
    .animate(
      { clipPath: [holed(0), holed(radius)] },
      {
        duration: 700,
        easing: "cubic-bezier(0.45, 0, 0.25, 1)",
        fill: "forwards",
      }
    )
    .finished.finally(() => copy.remove())
}

export function ThemeToggle({ className }: { className?: string }) {
  const { theme, setTheme } = useTheme()
  const [tipOpen, setTipOpen] = React.useState(false)
  // During a view transition the page can't be hovered, so the browser
  // reports that the pointer left the button. `switching` holds the tooltip
  // and the hover look (data-switching) steady until the switch is over.
  const [switching, setSwitching] = React.useState(false)
  const busy = React.useRef(false)
  const isDark =
    theme === "dark" ||
    (theme === "system" &&
      window.matchMedia("(prefers-color-scheme: dark)").matches)
  const label = isDark ? "Switch to light mode" : "Switch to dark mode"

  // The new theme grows out of the button as a circle until it covers the
  // page, in both directions.
  function toggle(event: React.MouseEvent<HTMLButtonElement>) {
    const next = isDark ? "light" : "dark"
    if (window.matchMedia("(prefers-reduced-motion: reduce)").matches) {
      setTheme(next)
      return
    }
    // One switch at a time; a click mid-switch would cut it short.
    if (busy.current) return

    const button = event.currentTarget
    const box = button.getBoundingClientRect()
    const x = box.left + box.width / 2
    const y = box.top + box.height / 2
    const reveal = {
      x,
      y,
      radius: Math.hypot(
        Math.max(x, window.innerWidth - x),
        Math.max(y, window.innerHeight - y)
      ),
    }
    const apply = () => setTheme(next)
    const snapshots =
      "startViewTransition" in document &&
      !navigator.userAgent.includes("Firefox/")

    busy.current = true
    setSwitching(true)
    const done = snapshots
      ? revealWithSnapshots(reveal, apply)
      : revealWithCopy(reveal, isDark ? "dark" : "light", apply)
    done.finally(() => {
      busy.current = false
      setSwitching(false)
      // The browser re-checks hover right after; if the pointer really moved
      // away during the switch, close the tooltip it couldn't close itself.
      window.setTimeout(() => {
        if (!button.matches(":hover")) setTipOpen(false)
      }, 150)
    })
  }

  return (
    <Tooltip
      open={tipOpen}
      onOpenChange={(open) => {
        if (!open && switching) return
        setTipOpen(open)
      }}
    >
      <TooltipTrigger
        closeOnClick={false}
        render={
          <Button
            variant="ghost"
            size="icon"
            className={className}
            aria-label={label}
            data-switching={switching ? "" : undefined}
            onClick={toggle}
          />
        }
      >
        {isDark ? <RiSunLine /> : <RiMoonLine />}
      </TooltipTrigger>
      <TooltipContent>{label}</TooltipContent>
    </Tooltip>
  )
}
