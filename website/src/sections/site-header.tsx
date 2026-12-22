import { RiGithubFill, RiWindowsFill } from "@remixicon/react"

import { AsterMark } from "@/components/aster-mark"
import { useDock } from "@/components/docked-island"
import { useIsland } from "@/components/island/island-store"
import { ThemeToggle } from "@/components/theme-toggle"
import { buttonVariants } from "@/components/ui/button"
import {
  Tooltip,
  TooltipContent,
  TooltipTrigger,
} from "@/components/ui/tooltip"
import { SITE } from "@/lib/site"
import { cn } from "@/lib/utils"

/** The mark on its own light badge, so the black pill shows in both themes. */
export function Logo({
  className,
  sparkle = true,
}: {
  className?: string
  sparkle?: boolean
}) {
  return (
    <span
      className={cn(
        "grid size-7 shrink-0 place-items-center rounded-lg bg-[#EEEEF1] ring-1 ring-foreground/10",
        className
      )}
      aria-hidden="true"
    >
      <AsterMark className="w-5" sparkle={sparkle} />
    </span>
  )
}

const LINKS = [
  { href: "#features", label: "Features" },
  { href: "#mascot", label: "Mascot" },
  { href: "#tools", label: "Tools" },
  { href: "#tour", label: "Tour" },
  { href: "#privacy", label: "Privacy" },
  { href: "#faq", label: "FAQ" },
]

const iconButton = cn(
  buttonVariants({ variant: "ghost", size: "icon" }),
  // data-switching: the theme toggle keeps its hover look while the page
  // can't be hovered during the theme transition
  "size-9 rounded-full hover:bg-foreground/5 data-switching:bg-foreground/5 dark:hover:bg-white/10 dark:data-switching:bg-white/10"
)

/** A floating capsule: white on the light page, black on the dark one, like the island. */
export function SiteHeader() {
  const { navHidden } = useDock()
  const { startDownload } = useIsland()
  return (
    // Steps up out of the way while the docked island has the top of the
    // window, unless something in it has keyboard focus
    <header
      data-hidden={navHidden ? "" : undefined}
      className="enter-down sticky top-3 z-50 px-3 transition-[translate] duration-300 ease-out motion-reduce:transition-none [&[data-hidden]:not(:has(:focus-visible))]:-translate-y-[calc(100%+1.5rem)]"
    >
      <div className="mx-auto flex h-14 max-w-5xl items-center gap-1 rounded-full bg-white/90 p-1.5 shadow-[0_12px_32px_-14px_rgb(0_0_0/0.4)] ring-1 ring-black/5 backdrop-blur-md dark:bg-neutral-950/85 dark:shadow-[0_12px_32px_-14px_rgb(0_0_0/0.9)] dark:ring-white/10">
        <a
          href="#top"
          className="flex shrink-0 items-center gap-2.5 rounded-full pr-2 outline-none focus-visible:ring-3 focus-visible:ring-ring/40"
        >
          <span
            className="grid size-11 place-items-center rounded-full bg-[#EEEEF1] ring-1 ring-black/5"
            aria-hidden="true"
          >
            <AsterMark className="w-8" />
          </span>
          <span className="font-heading text-base font-semibold tracking-tight max-[340px]:sr-only">
            Aster
          </span>
        </a>

        <nav
          aria-label="Sections"
          className="mx-auto hidden items-center gap-0.5 md:flex"
        >
          {LINKS.map((l) => (
            <a
              key={l.href}
              href={l.href}
              className="inline-flex h-9 items-center rounded-full px-3.5 text-sm font-medium text-foreground/70 transition-colors outline-none hover:bg-foreground/5 hover:text-foreground focus-visible:ring-3 focus-visible:ring-ring/40 dark:hover:bg-white/10"
            >
              {l.label}
            </a>
          ))}
        </nav>

        <div className="ml-auto flex items-center gap-0.5 md:ml-0">
          <Tooltip>
            <TooltipTrigger
              render={
                <a
                  href={SITE.repo}
                  target="_blank"
                  rel="noreferrer"
                  aria-label="Aster on GitHub"
                  className={iconButton}
                />
              }
            >
              <RiGithubFill />
            </TooltipTrigger>
            <TooltipContent>Source on GitHub</TooltipContent>
          </Tooltip>
          <ThemeToggle className={iconButton} />
          <a
            href={SITE.download}
            onClick={startDownload}
            className="nav-sheen relative ml-1 inline-flex h-11 shrink-0 items-center gap-2 overflow-hidden rounded-full bg-neutral-950 px-5 text-sm font-medium text-white ring-1 ring-white/10 transition-transform outline-none focus-visible:ring-3 focus-visible:ring-ring/50 active:translate-y-px dark:bg-white dark:text-neutral-950 dark:ring-black/5"
          >
            <RiWindowsFill className="relative size-4" aria-hidden="true" />
            <span className="relative">Download</span>
          </a>
        </div>
      </div>
    </header>
  )
}
