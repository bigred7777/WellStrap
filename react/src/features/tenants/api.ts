import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { apiFetch } from '@/lib/api/client'

/*
 * The tenant administration API (host side only), as listed by the site's Swagger page:
 *   GET   /api/app/tenant-admin
 *   POST  /api/app/tenant-admin
 *   POST  /api/app/tenant-admin/test-connection
 *   PUT   /api/app/tenant-admin/{id}/connection-string
 *   POST  /api/app/tenant-admin/{id}/activate
 *   POST  /api/app/tenant-admin/{id}/deactivate
 */
const base = '/api/app/tenant-admin'

/** Where a tenant's data lives. The numbers match the server's TenantTier. */
export const TenantTier = { Shared: 0, Dedicated: 1 } as const
export type TenantTier = (typeof TenantTier)[keyof typeof TenantTier]

export const tierLabel: Record<TenantTier, string> = { 0: 'Shared', 1: 'Dedicated' }

export interface Tenant {
  id: string
  name: string
  tier: TenantTier
  isActive: boolean
  /** A dedicated tenant's connection string with its password hidden. Empty for shared tenants. */
  maskedConnectionString: string
  /** The tenant's zone by IANA name; null when it has set none and runs on the server's. */
  timeZone?: string | null
  /** "Central (Chicago)" for a usual zone, otherwise the name. */
  timeZoneDisplay?: string | null
  serverTimeZone?: string
}

export interface CreateTenantInput {
  name: string
  tier: TenantTier
  adminEmailAddress: string
  adminPassword: string
  connectionString: string | null
  timeZone: string
}

export interface ConnectionTestResult {
  succeeded: boolean
  error: string | null
}

const tenantsKey = ['tenants'] as const

export function useTenants() {
  return useQuery({
    queryKey: tenantsKey,
    queryFn: async () => (await apiFetch<{ items: Tenant[] }>(base)).items,
  })
}

export function useCreateTenant() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (input: CreateTenantInput) => apiFetch<Tenant>(base, { method: 'POST', body: input }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: tenantsKey }),
  })
}

export function useTestConnection() {
  return useMutation({
    mutationFn: (connectionString: string) =>
      apiFetch<ConnectionTestResult>(`${base}/test-connection`, { method: 'POST', body: { connectionString } }),
  })
}

export function useUpdateConnectionString() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ id, connectionString }: { id: string; connectionString: string }) =>
      apiFetch(`${base}/${id}/connection-string`, { method: 'PUT', body: { connectionString } }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: tenantsKey }),
  })
}

export function useSetTenantActive() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ id, isActive }: { id: string; isActive: boolean }) =>
      apiFetch(`${base}/${id}/${isActive ? 'activate' : 'deactivate'}`, { method: 'POST' }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: tenantsKey }),
  })
}
