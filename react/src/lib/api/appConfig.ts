import { useQuery } from '@tanstack/react-query'
import { setTenantZone } from '@/lib/tenantTime'
import { apiFetch } from './client'

/** The part of ABP's application configuration that the app uses. */
export interface AppConfig {
  currentUser: { isAuthenticated: boolean; userName: string | null; email: string | null }
  currentTenant: { id: string | null; name: string | null; isAvailable: boolean }
  auth: { grantedPolicies: Record<string, boolean> }
  /** The tenant's time zone by IANA name, for a signed-in user. */
  extraProperties?: { timeZone?: string | null }
}

export const appConfigQueryKey = ['app-config'] as const

/** The signed-in user, their tenant and the permissions they hold. */
export function useAppConfig() {
  return useQuery({
    queryKey: appConfigQueryKey,
    queryFn: async () => {
      const config = await apiFetch<AppConfig>('/api/abp/application-configuration')
      // Today and now are the tenant's from here on. A configuration naming no zone clears the last one.
      setTenantZone(config.extraProperties?.timeZone)
      return config
    },
    staleTime: 5 * 60 * 1000,
  })
}
