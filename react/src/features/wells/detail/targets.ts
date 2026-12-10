/**
 * Production targets, as /api/app/targets serves them (Wells and Production to read, Edit wells to change):
 *   GET /{wellId}/for-well               every target of the well's completions, newest first
 *   POST /{completionId}/to-completion   adds one; an earlier target that runs into it ends the day before
 *   PUT, DELETE /{targetId}
 */
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { productionKey } from '@/features/production/api'
import { apiFetch } from '@/lib/api/client'

/** What a completion is expected to make per day, gross, from a day until another or until changed. */
export interface Target {
  id: string
  completionId: string
  completionName: string
  from: string
  /** The last day; null means until changed. */
  to: string | null
  oil: number | null
  water: number | null
  gas: number | null
  comment: string | null
}

export type TargetFields = Pick<Target, 'from' | 'to' | 'oil' | 'water' | 'gas' | 'comment'>

const base = '/api/app/targets'
const key = ['targets'] as const

export function useWellTargets(wellId: string) {
  return useQuery({ queryKey: [...key, wellId], queryFn: async () => (await apiFetch<{ items: Target[] }>(`${base}/${wellId}/for-well`)).items })
}

/** A target changes what the well's months are set against, and the target reports. */
function useTargetMutation<TInput>(mutationFn: (input: TInput) => Promise<unknown>) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn,
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: key })
      await queryClient.invalidateQueries({ queryKey: productionKey })
      await queryClient.invalidateQueries({ queryKey: ['reports'] })
    },
  })
}

/** Adds a target to a completion, or changes one. */
export const useSaveTarget = () =>
  useTargetMutation(({ id, completionId, ...input }: TargetFields & { id?: string; completionId: string }) =>
    id ? apiFetch<Target>(`${base}/${id}`, { method: 'PUT', body: input }) : apiFetch<Target>(`${base}/${completionId}/to-completion`, { method: 'POST', body: input }),
  )

export const useDeleteTarget = () => useTargetMutation((id: string) => apiFetch(`${base}/${id}`, { method: 'DELETE' }))

/** The day before an ISO date. */
export function dayBefore(isoDate: string): string {
  const date = new Date(`${isoDate}T00:00:00Z`)
  date.setUTCDate(date.getUTCDate() - 1)
  return date.toISOString().slice(0, 10)
}

/**
 * The target of the completion that a new one starting on `from` would cut short: one that starts
 * earlier and has no end, or ends on or after that day. The server decides; this only words the note.
 */
export function cutBy(targets: Target[], completionId: string, from: string): Target | undefined {
  return targets.find((x) => x.completionId === completionId && x.from < from && (x.to === null || x.to >= from))
}
