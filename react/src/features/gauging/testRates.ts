import { barrels, plain } from './format'
import { round2 } from './math'

/** The longest a test may run: a month of hours. The server's limit. */
export const maxTestHours = 744

export interface Rates {
  oil: number
  water: number
  gas: number
}

/**
 * Daily rates from what a test measured over a number of hours, the same as the server works them
 * out: volume ÷ hours × 24 to the hundredth, gas net of gas injected and never below zero. Null
 * when the hours cannot be used.
 */
export function testRates(
  hours: number | null,
  oil: number | null,
  water: number | null,
  gas: number | null,
  gasInjected: number | null,
): Rates | null {
  if (hours === null || !Number.isFinite(hours) || hours <= 0 || hours > maxTestHours) {
    return null
  }

  const perDay = (volume: number) => round2((volume * 24) / hours)
  return { oil: perDay(oil ?? 0), water: perDay(water ?? 0), gas: perDay(Math.max((gas ?? 0) - (gasInjected ?? 0), 0)) }
}

interface Source {
  testHours: number | null
  oilVolume: number | null
  waterVolume: number | null
  gasVolume: number | null
  gasInjected: number | null
}

/** Where a test's rates came from: typed as rates, or "4.50 / 1.60 / 40 over 6 h, 25 MCF injected". */
export function describeSource(test: Source): string {
  if (test.testHours === null) {
    return 'Rates as typed'
  }

  const part = (value: number | null, format: (value: number) => string) => (value === null ? '—' : format(value))
  const measured = `${part(test.oilVolume, barrels)} / ${part(test.waterVolume, barrels)} / ${part(test.gasVolume, plain)} over ${plain(test.testHours)} h`
  return test.gasInjected ? `${measured}, ${plain(test.gasInjected)} MCF injected` : measured
}
