import type { DispositionCode } from './dispositionCodes'

const code = (id: string, product: 1 | 2, value: string, name: string, sortOrder: number, overrides: Partial<DispositionCode> = {}): DispositionCode => ({
  id, product, code: value, name, isActive: true, sortOrder, takesDirectEntry: false, inUse: false, ...overrides,
})

/** A few of a tenant's codes: oil first, each product in its own order. */
export const dispositionCodes: DispositionCode[] = [
  code('oil-0', 1, '0', 'Pipeline', 10),
  code('oil-1', 1, '1', 'Truck', 20, { takesDirectEntry: true, inUse: true }),
  code('oil-8', 1, '8', 'Skim', 120, { isActive: false }),
  code('gas-2', 2, '2', 'Transmission line', 20, { inUse: true }),
  code('gas-3', 2, '3', 'Processing plant', 50, { takesDirectEntry: true }),
]
