import { CONTAINER, SITE } from "@/lib/site"
import { cn } from "@/lib/utils"
import { Reveal } from "@/components/reveal"

import { Logo } from "./site-header"

export function SiteFooter() {
  return (
    <footer className="border-t py-10">
      <Reveal
        margin="0px"
        className={cn(
          CONTAINER,
          "flex flex-col gap-6 text-sm text-muted-foreground md:flex-row md:items-start md:justify-between"
        )}
      >
        <div className="flex items-center gap-2">
          <Logo
            className="size-6 rounded-md [&>svg]:w-[18px]"
            sparkle={false}
          />
          <span>
            <span className="font-medium text-foreground">Aster</span> · MIT
            licence ·{" "}
            <a
              href={SITE.repo}
              target="_blank"
              rel="noreferrer"
              className="underline underline-offset-4 hover:text-foreground"
            >
              GitHub
            </a>
          </span>
        </div>
        <p className="max-w-md text-xs leading-relaxed md:text-right">
          Album covers in the demo are crops of a{" "}
          <a
            href={SITE.photoCredit}
            target="_blank"
            rel="noreferrer"
            className="underline underline-offset-4 hover:text-foreground"
          >
            public-domain photo by Bob Wick, BLM
          </a>
          . The songs and lyrics in the demo were made up for this page.
        </p>
      </Reveal>
    </footer>
  )
}
