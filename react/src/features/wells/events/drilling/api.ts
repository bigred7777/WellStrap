import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { apiFetch } from '@/lib/api/client'

/*
 * Daily drilling reports, as listed by the site's Swagger page. Every address begins with the id of
 * the event, which must be of the Drilling category.
 *   GET  /api/app/drilling/{eventId}                         the job's daily reports, chart points and bit record
 *   GET, PUT /api/app/drilling/{eventId}/day/{dayId}         one day's report; PUT sets its figures
 *   POST /api/app/drilling/{eventId}/line/{dayId}            a line of the day's time log
 *   PUT, DELETE /api/app/drilling/{eventId}/line/{lineId}
 *   POST /api/app/drilling/{eventId}/bit
 *   PUT, DELETE /api/app/drilling/{eventId}/bit/{bitId}
 *   POST /api/app/drilling/{eventId}/run/{dayId}             what a bit did that day
 *   PUT, DELETE /api/app/drilling/{eventId}/run/{runId}
 * A change to a day answers with the day; a change to a bit answers with the job.
 * Clock times are written 14:30:00. Cost figures are null unless the user holds Job costs.
 */
const base = '/api/app/drilling'

export const drillingClassLabels: Record<number, string> = {
  1: 'Intangible drilling',
  2: 'Tangible drilling',
  3: 'Intangible completion',
  4: 'Tangible completion',
}

export interface DrillingDayRow {
  dayId: string
  /** The day's place among the job's days, by date. */
  number: number
  date: string
  daysFromSpud: number
  depth: number | null
  /** Depth less the depth of the day before. */
  made: number | null
  presentOperations: string | null
  mudWeight: number | null
  hours: number | null
  cost: number | null
  costToDate: number | null
}

export interface DrillBit {
  id: string
  number: number
  size: number | null
  make: string | null
  type: string | null
  serialNumber: string | null
  depthIn: number | null
  depthOut: number | null
  comments: string | null
  /** "2 · 7.875 in PDC" */
  label: string
  hours: number
  feet: number
  feetPerHour: number | null
  runCount: number
  /** Depth out less depth in, less the feet of its runs, when that is not zero. */
  mismatch: number | null
}

export interface DrillingJobPage {
  eventId: string
  wellId: string
  proposedDepth: number | null
  days: DrillingDayRow[]
  bits: DrillBit[]
  costsByClass: { class: number | null; amount: number }[] | null
}

export interface TimeLine {
  id: string
  from: string
  to: string
  isNextDay: boolean
  hours: number
  operationId: string
  operationName: string
  description: string | null
  depth: number | null
}

export interface BitRun {
  id: string
  bitId: string
  bitNumber: number
  bitLabel: string
  hours: number | null
  feet: number | null
  weightOnBit: number | null
  rotaryRpm: number | null
  motorRpm: number | null
  hoursToDate: number
  feetToDate: number
}

export interface DayFigures {
  startTime: string
  depth: number | null
  trueVerticalDepth: number | null
  presentOperations: string | null
  mudType: string | null
  mudWeight: number | null
  viscosity: number | null
  plasticViscosity: number | null
  yieldPoint: number | null
  waterLoss: number | null
  chlorides: number | null
  solids: number | null
  comments: string | null
}

export interface DrillingDayPage extends DayFigures {
  eventId: string
  wellId: string
  wellName: string
  eventSummary: string
  contractor: string | null
  rig: string | null
  supervisor: string | null
  dayId: string
  number: number
  date: string
  previousDayId: string | null
  nextDayId: string | null
  /** The event day's own hours and summary. */
  hours: number | null
  summary: string | null
  made: number | null
  lines: TimeLine[]
  logHours: number | null
  runs: BitRun[]
  bits: DrillBit[]
  costsToday: { expenseItemName: string; serviceCompanyName: string | null; comment: string | null; amount: number }[] | null
  costToday: number | null
  costToDate: number | null
}

export interface TimeLineFields {
  to: string
  operationId: string
  description: string | null
  depth: number | null
}

export type BitFields = Pick<DrillBit, 'number' | 'size' | 'make' | 'type' | 'serialNumber' | 'depthIn' | 'depthOut' | 'comments'>
export type BitRunFields = Pick<BitRun, 'bitId' | 'hours' | 'feet' | 'weightOnBit' | 'rotaryRpm' | 'motorRpm'>

const key = ['drilling'] as const

export function useDrillingJob(eventId: string, enabled = true) {
  return useQuery({ queryKey: [...key, 'job', eventId], queryFn: () => apiFetch<DrillingJobPage>(`${base}/${eventId}`), enabled, retry: false })
}

export function useDrillingDay(eventId: string, dayId: string) {
  return useQuery({ queryKey: [...key, 'day', eventId, dayId], queryFn: () => apiFetch<DrillingDayPage>(`${base}/${eventId}/day/${dayId}`), retry: false })
}

/** A change to a day or a bit changes the job's list, every day's to-date figures, the event's hours and any report on screen. */
function useDrillingMutation<TInput>(mutationFn: (input: TInput) => Promise<unknown>) {
  const queryClient = useQueryClient()
  return useMutation({ mutationFn, onSuccess: () => queryClient.invalidateQueries() })
}

export const useSaveDayFigures = (eventId: string, dayId: string) =>
  useDrillingMutation((input: DayFigures) => apiFetch<DrillingDayPage>(`${base}/${eventId}/day/${dayId}`, { method: 'PUT', body: input }))

export const useSaveLine = (eventId: string, dayId: string) =>
  useDrillingMutation(({ id, ...input }: TimeLineFields & { id?: string }) =>
    id
      ? apiFetch<DrillingDayPage>(`${base}/${eventId}/line/${id}`, { method: 'PUT', body: input })
      : apiFetch<DrillingDayPage>(`${base}/${eventId}/line/${dayId}`, { method: 'POST', body: input }),
  )

export const useDeleteLine = (eventId: string) =>
  useDrillingMutation((lineId: string) => apiFetch<DrillingDayPage>(`${base}/${eventId}/line/${lineId}`, { method: 'DELETE' }))

export const useSaveBit = (eventId: string) =>
  useDrillingMutation(({ id, ...input }: BitFields & { id?: string }) =>
    id
      ? apiFetch<DrillingJobPage>(`${base}/${eventId}/bit/${id}`, { method: 'PUT', body: input })
      : apiFetch<DrillingJobPage>(`${base}/${eventId}/bit`, { method: 'POST', body: input }),
  )

export const useDeleteBit = (eventId: string) =>
  useDrillingMutation((bitId: string) => apiFetch<DrillingJobPage>(`${base}/${eventId}/bit/${bitId}`, { method: 'DELETE' }))

export const useSaveRun = (eventId: string, dayId: string) =>
  useDrillingMutation(({ id, ...input }: BitRunFields & { id?: string }) =>
    id
      ? apiFetch<DrillingDayPage>(`${base}/${eventId}/run/${id}`, { method: 'PUT', body: input })
      : apiFetch<DrillingDayPage>(`${base}/${eventId}/run/${dayId}`, { method: 'POST', body: input }),
  )

export const useDeleteRun = (eventId: string) =>
  useDrillingMutation((runId: string) => apiFetch<DrillingDayPage>(`${base}/${eventId}/run/${runId}`, { method: 'DELETE' }))
