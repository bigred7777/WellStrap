import type { ReactNode } from 'react'
import { useAppConfig } from '@/lib/api/appConfig'

/**
 * Whether the signed-in user holds a permission. False until the user's
 * permissions have loaded, so nothing is shown that might then be taken away.
 * This only decides what the app displays; the server enforces every permission itself.
 */
export function usePermission(name: string): boolean {
  const { data } = useAppConfig()
  return data?.auth.grantedPolicies[name] === true
}

export function IfGranted({ permission, children }: { permission: string; children: ReactNode }) {
  return usePermission(permission) ? <>{children}</> : null
}
