import type { ReactNode } from "react"

import {
  Accordion,
  AccordionContent,
  AccordionItem,
  AccordionTrigger,
} from "@/components/ui/accordion"
import { CONTAINER } from "@/lib/site"

import { SectionHeading } from "./section-heading"

const Path = ({ children }: { children: ReactNode }) => (
  <code className="rounded-md bg-muted px-1.5 py-0.5 font-mono text-[0.85em] break-all text-foreground">
    {children}
  </code>
)

const QA: { q: string; a: ReactNode }[] = [
  {
    q: "Windows says it protected my PC. Is Aster safe?",
    a: (
      <>
        The installer isn't code-signed yet, so SmartScreen warns about it.
        Choose <strong>More info</strong>, then <strong>Run anyway</strong>. All
        of the source is on GitHub if you'd like to read it or build it
        yourself.
      </>
    ),
  },
  {
    q: "What do I need to run it?",
    a: "Windows 10 version 1809 or later, or Windows 11. .NET comes bundled, so there's nothing else to install.",
  },
  {
    q: "Does it need admin rights?",
    a: (
      <>
        No. It installs for your user only, into{" "}
        <Path>%LOCALAPPDATA%\Programs\Aster</Path>.
      </>
    ),
  },
  {
    q: "Where are my settings kept?",
    a: (
      <>
        In <Path>%LOCALAPPDATA%\DynamicIsland\settings.json</Path>. Uninstalling
        leaves that file alone, so your setup is still there if you come back.
      </>
    ),
  },
  {
    q: "How do I uninstall it?",
    a: (
      <>
        Open <strong>Settings › Apps › Installed apps</strong>, find Aster and
        choose <strong>Uninstall</strong>.
      </>
    ),
  },
  {
    q: "Will it slow my PC down?",
    a: "When nothing on the island is moving, its animations stop. At idle it uses roughly 0.3 to 1.5 percent of one CPU core.",
  },
  {
    q: "Will it get in my way while I'm gaming?",
    a: (
      <>
        No. Once a game has been in front for a few seconds, the island thins
        to a line and holds notifications until you're done. You can turn that
        off in <strong>Settings › Notifications › Game mode</strong>.
      </>
    ),
  },
  {
    q: "Can I change the keyboard shortcuts?",
    a: (
      <>
        Yes, in <strong>Settings › General › Shortcuts</strong>. Click one,
        press the keys you'd like instead, or press Backspace to clear it. If
        another app already uses a combination, Settings says so.
      </>
    ),
  },
]

export function Faq() {
  return (
    <section
      aria-labelledby="faq-title"
      id="faq"
      className="border-t py-20 sm:py-28"
    >
      <div
        className={
          CONTAINER +
          " grid gap-10 lg:grid-cols-[minmax(0,5fr)_minmax(0,7fr)] lg:gap-16"
        }
      >
        <SectionHeading id="faq-title" title="Questions people ask first" />
        <div>
          <Accordion>
            {QA.map((item) => (
              <AccordionItem key={item.q} value={item.q}>
                <AccordionTrigger>{item.q}</AccordionTrigger>
                <AccordionContent className="leading-relaxed text-muted-foreground">
                  {item.a}
                </AccordionContent>
              </AccordionItem>
            ))}
          </Accordion>
        </div>
      </div>
    </section>
  )
}
