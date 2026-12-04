import { RiGithubFill, RiWindowsFill } from "@remixicon/react"

import { useIsland } from "@/components/island/island-store"
import { buttonVariants } from "@/components/ui/button"
import { CONTAINER, SITE } from "@/lib/site"
import { Reveal } from "@/components/reveal"

import { Logo } from "./site-header"

export function Cta() {
  const { startDownload } = useIsland()
  return (
    <section aria-labelledby="cta-title" className="border-t py-20 sm:py-28">
      <div className={CONTAINER}>
        <Reveal className="flex flex-col items-center text-center">
          <Logo className="size-12 rounded-2xl [&>svg]:w-9" />
          <h2
            id="cta-title"
            className="mt-6 max-w-xl text-3xl font-semibold tracking-tight sm:text-4xl"
          >
            Give your desktop an island
          </h2>
          <p className="mt-3 max-w-md text-muted-foreground">
            Version {SITE.version}, {SITE.installerSize}, MIT licensed. It runs
            from the tray and starts with Windows if you want it to.
          </p>
          <div className="mt-8 flex w-full flex-col justify-center gap-3 sm:w-auto sm:flex-row">
            <a
              href={SITE.download}
              onClick={startDownload}
              className={buttonVariants({ size: "lg" })}
            >
              <RiWindowsFill data-icon="inline-start" />
              Download for Windows
            </a>
            <a
              href={SITE.repo}
              target="_blank"
              rel="noreferrer"
              className={buttonVariants({ size: "lg", variant: "outline" })}
            >
              <RiGithubFill data-icon="inline-start" />
              View the source
            </a>
          </div>
        </Reveal>
      </div>
    </section>
  )
}
