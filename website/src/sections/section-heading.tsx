import type { ReactNode } from "react"

import { cn } from "@/lib/utils"
import { Reveal } from "@/components/reveal"

export function SectionHeading({
  id,
  eyebrow,
  title,
  children,
  className,
}: {
  id: string
  eyebrow: string
  title: string
  children?: ReactNode
  className?: string
}) {
  return (
    <Reveal className={cn("max-w-2xl", className)}>
      <p className="text-sm font-medium text-muted-foreground">{eyebrow}</p>
      <h2
        id={id}
        className="mt-2 text-3xl font-semibold tracking-tight sm:text-4xl"
      >
        {title}
      </h2>
      {children && (
        <p className="mt-4 text-base text-muted-foreground">{children}</p>
      )}
    </Reveal>
  )
}
