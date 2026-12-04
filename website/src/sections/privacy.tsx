import { RiCloudLine, RiComputerLine, RiMusic2Line } from "@remixicon/react"

import { Card, CardContent } from "@/components/ui/card"
import { Separator } from "@/components/ui/separator"
import { CONTAINER } from "@/lib/site"
import { Reveal } from "@/components/reveal"

import { SectionHeading } from "./section-heading"

const ROWS = [
  {
    icon: RiMusic2Line,
    who: "LRCLIB",
    what: "The song's title and artist, to look up lyrics. Results are cached on your PC for 30 days.",
  },
  {
    icon: RiCloudLine,
    who: "Open-Meteo",
    what: "Your city's name once, to find it, then its coordinates every 30 minutes for the weather. You can turn weather off.",
  },
  {
    icon: RiComputerLine,
    who: "Nothing else",
    what: "Notifications, audio levels and your clipboard are read on your PC and stay there. Prayer times are worked out locally. There's no account and no analytics.",
  },
]

export function Privacy() {
  return (
    <section
      aria-labelledby="privacy-title"
      id="privacy"
      className="border-t py-20 sm:py-28"
    >
      <div
        className={
          CONTAINER +
          " grid gap-10 lg:grid-cols-[minmax(0,5fr)_minmax(0,7fr)] lg:gap-16"
        }
      >
        <SectionHeading
          id="privacy-title"
          eyebrow="Privacy"
          title="What leaves your PC, and what doesn't"
        >
          Aster reads a lot to do its job: what's playing, your notifications,
          your clipboard. Here is the complete list of what it sends anywhere.
        </SectionHeading>
        <Reveal delay={120}>
          <Card className="py-2">
            <CardContent className="px-0">
              <ul>
                {ROWS.map((r, i) => (
                  <li key={r.who}>
                    {i > 0 && <Separator />}
                    <div className="flex gap-4 px-5 py-5">
                      <span
                        className="grid size-9 shrink-0 place-items-center rounded-xl bg-muted"
                        aria-hidden="true"
                      >
                        <r.icon className="size-[18px]" />
                      </span>
                      <div>
                        <p className="font-medium">{r.who}</p>
                        <p className="mt-1 text-sm leading-relaxed text-muted-foreground">
                          {r.what}
                        </p>
                      </div>
                    </div>
                  </li>
                ))}
              </ul>
            </CardContent>
          </Card>
        </Reveal>
      </div>
    </section>
  )
}
