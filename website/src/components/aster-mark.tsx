import { cn } from "@/lib/utils"

/**
 * Aster's logo: the island as a black pill with two capsule eyes and a pink
 * sparkle. Same geometry as docs/brand/aster-mark.svg, which
 * tools/make-icons.py draws. The pill sits in the middle of the box, so the
 * mark lines up inside round and square badges. Size it with a width class.
 */
export function AsterMark({
  className,
  sparkle = true,
}: {
  className?: string
  sparkle?: boolean
}) {
  return (
    <svg
      viewBox={sparkle ? "-282 -200 564 400" : "-262 -153 524 306"}
      className={cn("h-auto shrink-0", className)}
      aria-hidden="true"
      focusable="false"
    >
      <rect
        x="-262"
        y="-153"
        width="524"
        height="306"
        rx="153"
        fill="#0A0A0B"
      />
      <rect x="-68" y="-36" width="34" height="72" rx="17" fill="#FFFFFF" />
      <rect x="34" y="-36" width="34" height="72" rx="17" fill="#FFFFFF" />
      {sparkle && (
        <polygon
          points="242,-200 254.95,-173.95 281,-161 254.95,-148.05 242,-122 229.05,-148.05 203,-161 229.05,-173.95"
          fill="#F6A6C8"
        />
      )}
    </svg>
  )
}
