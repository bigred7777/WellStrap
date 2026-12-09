import { allocationStatus, type AllocationStatus } from './api'

export type Product = 'oil' | 'water' | 'gas'
export const products: Product[] = ['oil', 'water', 'gas']
export const productLabels: Record<Product, string> = { oil: 'Oil', water: 'Water', gas: 'Gas' }
export const productUnits: Record<Product, string> = { oil: 'bbl', water: 'bbl', gas: 'MCF' }

const pill = 'inline-flex rounded-full px-2.5 py-0.5 text-xs font-semibold'

export function Badge({ tone, children }: { tone: 'good' | 'warn' | 'none'; children: React.ReactNode }) {
  const tones = { good: 'bg-emerald-100 text-emerald-800', warn: 'bg-amber-100 text-amber-800', none: 'bg-slate-100 text-slate-600' }
  return <span className={`${pill} ${tones[tone]}`}>{children}</span>
}

interface Statuses {
  oilStatus: AllocationStatus
  waterStatus: AllocationStatus
  gasStatus: AllocationStatus
  lackingTest?: number
}

export const isAllocated = (day: Statuses) =>
  day.oilStatus === allocationStatus.allocated && day.waterStatus === allocationStatus.allocated && day.gasStatus === allocationStatus.allocated

/** Why a status is not "allocated", in a few words. */
export function reasonText(status: AllocationStatus, lackingTest = 0): string {
  switch (status) {
    case allocationStatus.notGauged:
      return 'The battery has no figure for the day'
    case allocationStatus.noTest:
      return lackingTest > 1 ? `${lackingTest} wells have no test` : 'A well has no test'
    case allocationStatus.noProducingWell:
      return 'No well was producing'
    default:
      return ''
  }
}

/**
 * The reason a day was not fully allocated, with the products it holds for when it is not all three:
 * "A well has no test (oil, gas)". The first product that was not allocated gives the reason.
 */
export function dayReason(day: Statuses): { status: AllocationStatus; text: string } | null {
  const missing = products.filter((x) => day[`${x}Status`] !== allocationStatus.allocated)
  if (missing.length === 0) {
    return null
  }

  const status = day[`${missing[0]}Status`]
  const which = missing.length === products.length ? '' : ` (${missing.map((x) => productLabels[x].toLowerCase()).join(', ')})`
  return { status, text: reasonText(status, day.lackingTest) + which }
}
