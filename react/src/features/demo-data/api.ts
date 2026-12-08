import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { apiFetch } from '@/lib/api/client'

/*
 * As listed by the site's Swagger page:
 *   GET  /api/app/demo-data/status
 *   POST /api/app/demo-data/load
 */
export interface DemoDataStatus {
  /** True while the tenant has no wells. */
  canLoad: boolean
  wellCount: number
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
