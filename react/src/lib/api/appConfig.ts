import { useQuery } from '@tanstack/react-query'
import { apiFetch } from './client'

/** The part of ABP's application configuration that the app uses. */
export interface AppConfig {
  currentUser: { isAuthenticated: boolean; userName: string | null; email: string | null }
  currentTenant: { id: string | null; name: string | null; isAvailable: boolean }
  auth: { grantedPolicies: Record<string, boolean> }
}

export const appConfigQueryKey = ['app-config'] as const

/** The signed-in user, their tenant and the permissions they hold. */
export function useAppConfig() {
  return useQuery({
    queryKey: appConfigQueryKey,
    queryFn: () => apiFetch<AppConfig>('/api/abp/application-configuration'),
    staleTime: 5 * 60 * 1000,
  })
}
