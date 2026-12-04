import * as React from "react"

import { cn } from "@/lib/utils"

/**
 * Fades and lifts its content in the first time it scrolls into view.
 * Anything already on screen when the page loads shows straight away.
 */
export function Reveal({
  delay = 0,
  margin = "0px 0px -10% 0px",
  className,
  style,
  ...props
}: React.ComponentProps<"div"> & {
  delay?: number
  /** IntersectionObserver rootMargin; the bottom inset makes things reveal a little later. */
  margin?: string
}) {
  const ref = React.useRef<HTMLDivElement>(null)
  const [shown, setShown] = React.useState(false)

  React.useEffect(() => {
    const el = ref.current
    if (!el) return
    const io = new IntersectionObserver(
      (entries) => {
        // Also show anything that's already above the viewport, e.g. after a
        // refresh halfway down the page, so it isn't hidden when scrolling up.
        if (
          entries.some((e) => e.isIntersecting || e.boundingClientRect.top < 0)
        ) {
          setShown(true)
          io.disconnect()
        }
      },
      { threshold: 0.15, rootMargin: margin }
    )
    io.observe(el)
    return () => io.disconnect()
  }, [margin])

  return (
    <div
      ref={ref}
      data-shown={shown ? "" : undefined}
      className={cn("reveal", className)}
      style={
        { "--reveal-delay": `${delay}ms`, ...style } as React.CSSProperties
      }
      {...props}
    />
  )
}
