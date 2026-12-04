import * as React from "react"

import { useIsland } from "@/components/island/island-store"

type BatteryManager = EventTarget & {
  level: number
  charging: boolean
  chargingTime: number
  dischargingTime: number
}

/** What Chromium reports when there is no battery (a desktop PC). */
const looksAbsent = (b: BatteryManager) =>
  b.charging &&
  b.level === 1 &&
  b.chargingTime === 0 &&
  b.dischargingTime === Infinity

/**
 * Feeds the visitor's own battery to the island, where the browser shares it
 * (Chromium; Firefox and Safari don't). Plugging the charger in or out then
 * shows the island's charging toast with the real percentage.
 */
export function useRealBattery() {
  const { setBattery } = useIsland()

  React.useEffect(() => {
    const nav = navigator as Navigator & {
      getBattery?: () => Promise<BatteryManager>
    }
    if (!nav.getBattery) return

    let battery: BatteryManager | null = null
    let real = false
    let cancelled = false
    const read = (announce: boolean) => {
      if (!battery) return
      // A full laptop on its charger reads like a desktop until it changes
      real ||= announce || !looksAbsent(battery)
      if (real) setBattery(battery.level * 100, battery.charging, announce)
    }
    const onCharging = () => read(true)
    const onLevel = () => read(false)

    nav
      .getBattery()
      .then((b) => {
        if (cancelled) return
        battery = b
        read(false)
        b.addEventListener("chargingchange", onCharging)
        b.addEventListener("levelchange", onLevel)
      })
      .catch(() => {})

    return () => {
      cancelled = true
      battery?.removeEventListener("chargingchange", onCharging)
      battery?.removeEventListener("levelchange", onLevel)
    }
  }, [setBattery])
}
