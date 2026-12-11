import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { apiFetch } from '@/lib/api/client'

/*
 * As listed by the site's Swagger page:
 *   GET  /api/app/demo-data/status
 *   POST /api/app/demo-data/load
 *   POST /api/app/demo-data/detail
 *   POST /api/app/demo-data/gauging
 *   POST /api/app/demo-data/tests
 *   POST /api/app/demo-data/allocations
 *   POST /api/app/demo-data/surveys
 */
export interface DemoDataStatus {
  /** True while the tenant has no wells. */
  canLoad: boolean
  wellCount: number
  /** True when the tenant has demo wells and none of them has downhole records yet. */
  canAddDetail: boolean
  /** True when the tenant has demo batteries and none of them has tanks, meters or entries yet. */
  canAddGauging?: boolean
  /** True when the tenant has demo wells and none of them has a well test or an injection reading yet. */
  canAddTests?: boolean
  /** True when batteries have production figures and none of it has been shared among the wells yet. */
  canAddAllocations?: boolean
  /** True when the tenant has demo wells and none of them has a directional survey yet. */
  canAddSurveys?: boolean
  /** True when there are demo wells and none of them has a well event yet. */
  canAddEvents?: boolean
  /** The demo wells have rig jobs and none has a cost. */
  canAddCosts?: boolean
  /** There are demo wells and none has a partner or a target. */
  canAddPartners?: boolean
  /** There are demo wells and none of them has a drilling job. */
  canAddDrilling?: boolean
  /** There are demo wells and a lease of theirs has no regulatory district yet. */
  canAddRegulatory?: boolean
  /** There are demo wells and none of them has a pumping unit. */
  canAddPumpingUnits?: boolean
}

const statusKey = ['demo-data', 'status'] as const

export function useDemoDataStatus() {
  return useQuery({ queryKey: statusKey, queryFn: () => apiFetch<DemoDataStatus>('/api/app/demo-data/status') })
}

export function useLoadDemoData() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: () => apiFetch('/api/app/demo-data/load', { method: 'POST' }),
    // Loading adds operators, leases, batteries, list entries and wells, so everything is read again.
    onSuccess: () => queryClient.invalidateQueries(),
  })
}

/** Adds downhole records to demo wells that were loaded before well detail existed. */
export function useAddDemoDetail() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: () => apiFetch('/api/app/demo-data/detail', { method: 'POST' }),
    onSuccess: () => queryClient.invalidateQueries(),
  })
}

/** Adds tanks, meters and ninety days of gauging to demo batteries that were loaded before gauging existed. */
export function useAddDemoGauging() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: () => apiFetch('/api/app/demo-data/gauging', { method: 'POST' }),
    onSuccess: () => queryClient.invalidateQueries(),
  })
}

/** Adds a year of well tests and ninety days of injection readings to demo wells that were loaded before those existed. */
export function useAddDemoTests() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: () => apiFetch('/api/app/demo-data/tests', { method: 'POST' }),
    onSuccess: () => queryClient.invalidateQueries(),
  })
}

/** Shares every gauged day's production among the wells, for a tenant whose days were gauged before allocation existed. */
export function useAddDemoAllocations() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: () => apiFetch('/api/app/demo-data/allocations', { method: 'POST' }),
    onSuccess: () => queryClient.invalidateQueries(),
  })
}

/** Adds directional surveys to a few demo wells that were loaded before surveys existed. */
export function useAddDemoSurveys() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: () => apiFetch('/api/app/demo-data/surveys', { method: 'POST' }),
    onSuccess: () => queryClient.invalidateQueries(),
  })
}

/** Adds two years of well events to demo wells that were loaded before events existed. */
export function useAddDemoEvents() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: () => apiFetch('/api/app/demo-data/events', { method: 'POST' }),
    onSuccess: () => queryClient.invalidateQueries(),
  })
}

/** The demo lease whose wells each show one particular case, and the well on it with a liner. */
export const showcase = { lease: 'Mesa Verde Unit', wellNumber: '9' } as const

/** The showcase well's id, so the page can link straight to it. Null when the tenant no longer has it. */
export function useShowcaseWell(enabled: boolean) {
  return useQuery({
    queryKey: ['demo-data', 'showcase'],
    enabled,
    queryFn: async () => {
      const page = await apiFetch<{ items: { id: string; leaseName: string; wellNumber: string }[] }>(
        `/api/app/wells?filter=${encodeURIComponent(showcase.lease)}&maxResultCount=100`,
      )
      return page.items.find((x) => x.leaseName === showcase.lease && x.wellNumber === showcase.wellNumber)?.id ?? null
    },
  })
}

/** Adds costs and AFEs to the demo rig jobs of a tenant loaded before jobs had costs. */
export function useAddDemoCosts() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: () => apiFetch('/api/app/demo-data/costs', { method: 'POST' }),
    onSuccess: () => queryClient.invalidateQueries(),
  })
}

/** Adds partners to the demo wells and targets to some, for a tenant loaded before wells had them. */
export function useAddDemoPartners() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: () => apiFetch('/api/app/demo-data/partners', { method: 'POST' }),
    onSuccess: () => queryClient.invalidateQueries(),
  })
}

/** Adds a finished drilling job to two of the demo wells, for a tenant loaded before wells had them. */
export function useAddDemoDrilling() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: () => apiFetch('/api/app/demo-data/drilling', { method: 'POST' }),
    onSuccess: () => queryClient.invalidateQueries(),
  })
}

/** Gives the demo meter types, ticket dispositions, leases and batteries what the monthly regulatory statement needs. Fills only what is empty. */
export function useAddDemoRegulatory() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: () => apiFetch('/api/app/demo-data/regulatory', { method: 'POST' }),
    onSuccess: () => queryClient.invalidateQueries(),
  })
}

/** Gives every third demo well a made-up pumping unit and motor with up to three inspections. */
export function useAddDemoPumpingUnits() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: () => apiFetch('/api/app/demo-data/pumping-units', { method: 'POST' }),
    onSuccess: () => queryClient.invalidateQueries(),
  })
}
