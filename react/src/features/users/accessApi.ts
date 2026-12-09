import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { apiFetch } from '@/lib/api/client'

/*
 * As listed by the site's Swagger page:
 *   GET  /api/app/user-access            every limited user, with counts by kind
 *   GET  /api/app/user-access/{id}       one user's switch and assignments
 *   PUT  /api/app/user-access/{id}       replace them (not one's own)
 *   POST /api/app/user-access/preview    what a selection reaches
 */
const base = '/api/app/user-access'

/** Whether a user is limited to what is assigned, and what is. */
export interface UserAccess {
  userId: string
  isLimited: boolean
  operatorIds: string[]
  leaseIds: string[]
  routeIds: string[]
  batteryIds: string[]
  foremanIds: string[]
  superintendentIds: string[]
}

export interface AccessSummary {
  userId: string
  isLimited: boolean
  operators: number
  leases: number
  routes: number
  batteries: number
  foremen: number
  superintendents: number
}

export interface AccessPreview {
  wells: number
  batteries: number
}

const key = ['user-access'] as const

/** The limited users by id. A user who is not in it sees everything. */
export function useAccessSummaries(enabled: boolean) {
  return useQuery({
    queryKey: [...key, 'list'],
    enabled,
    queryFn: async () => {
      const { items } = await apiFetch<{ items: AccessSummary[] }>(base)
      return new Map(items.map((x) => [x.userId, x]))
    },
  })
}

export function useUserAccess(userId: string) {
  // Always read fresh: the dialog starts from what is saved now, not from what was saved last time it was open.
  return useQuery({ queryKey: [...key, 'user', userId], queryFn: () => apiFetch<UserAccess>(`${base}/${userId}`), gcTime: 0 })
}

/** What a selection reaches, worked out by the server before anything is saved. */
export function useAccessPreview(selection: UserAccess | null) {
  return useQuery({
    queryKey: [...key, 'preview', selection],
    enabled: selection !== null,
    placeholderData: keepPreviousData,
    queryFn: () => apiFetch<AccessPreview>(`${base}/preview`, { method: 'POST', body: selection }),
  })
}

export function useSaveUserAccess(userId: string) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (input: UserAccess) => apiFetch<UserAccess>(`${base}/${userId}`, { method: 'PUT', body: input }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: key }),
  })
}
