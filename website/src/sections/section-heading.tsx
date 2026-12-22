import type { ReactNode } from "react"

import { cn } from "@/lib/utils"

export function SectionHeading({
  id,
  title,
  children,
  className,
}: {
  id: string
  title: string
  children?: ReactNode
  className?: string
}) {
  return (
    <div className={cn("max-w-2xl", className)}>
      <h2 id={id} className="text-3xl font-semibold tracking-tight sm:text-4xl">
        {title}
      </h2>
      {children && (
        <p className="mt-4 text-base text-muted-foreground sm:text-lg">
          {children}
        </p>
      )}
    </div>
  )
}
