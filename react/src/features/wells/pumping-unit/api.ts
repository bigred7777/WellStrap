/**
 * Pumping units on a well's completions and their inspections, as /api/app/pumping-units serves them.
 *   GET    /{wellId}/for-well          the well's view: every completion with its unit, earlier units and last test
 *   POST   /{wellId}                   add a unit            PUT, DELETE /{unitId}
 *   POST   /{unitId}/take-off          take the unit off on a date
 *   POST   /{unitId}/inspection        add an inspection     PUT, DELETE /{inspectionId}/inspection
 *   GET    /suggestions                names typed before    GET, PUT /settings   the inspection interval
 * Every change answers with the well's whole view, which replaces what the screen holds.
 */
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { apiFetch } from '@/lib/api/client'

/** 0 not checked, 1 good, 2 fair, 3 poor. */
export type PartGrade = 0 | 1 | 2 | 3

export interface Counterweight {
  main: string | null
  auxiliary: string | null
  /** Inches from the end of the crank. */
  fromEnd: number | null
}

/** A unit's nameplate, motor and drive. Torque is thousand inch-pounds, structure hundred pounds, strokes and sheaves inches. */
export interface UnitFields {
  setOn: string
  takenOff: string | null
  maker: string | null
  type: string | null
  designation: string | null
  peakTorque: number | null
  structureRating: number | null
  maxStroke: number | null
  strokes: number[]
  strokeInUse: number | null
  gearRatio: number | null
  /** 1 clockwise, 2 counter-clockwise. */
  rotation: number | null
  /** 1 crank, 2 beam, 3 air. */
  counterbalance: number | null
  serialNumber: string | null
  gearboxSerial: string | null
  yearBuilt: number | null
  /** Four: lead left, lead right, lag left, lag right. */
  counterweights: Counterweight[]
  /** 1 electric, 2 gas engine. */
  motorKind: number | null
  motorMaker: string | null
  horsepower: number | null
  motorRpm: number | null
  motorFrame: string | null
  motorSerial: string | null
  motorSheave: number | null
  unitSheave: number | null
  beltCount: number | null
  beltSize: string | null
  comments: string | null
}

export interface InspectionFields {
  date: string
  inspectedBy: string | null
  company: string | null
  strokesPerMinute: number | null
  strokeLength: number | null
  /** 1 hand, 2 off, 3 auto. */
  running: number | null
  runTimePercent: number | null
  /** Twelve, in the parts' order. */
  grades: number[]
  gearOilNeedsChanging: boolean
  comments: string | null
}

export interface Inspection extends InspectionFields {
  id: string
  worst: number | null
  /** "Tail bearing (Poor) · Brake (Fair)". */
  found: string
}

export interface PumpingUnit extends UnitFields {
  id: string
  wellId: string
  completionId: string
  expectedSpm: number | null
  due: string | null
  daysOverdue: number | null
  /** Newest first. */
  inspections: Inspection[]
}

export interface Measured {
  date: string
  strokesPerMinute: number | null
  strokeLength: number | null
}

export interface CompletionUnits {
  completionId: string
  completionName: string
  current: PumpingUnit | null
  earlier: PumpingUnit[]
  lastTest: Measured | null
}

export interface WellPumpingUnits {
  completions: CompletionUnits[]
  intervalMonths: number
}

export interface Suggestions {
  makers: string[]
  types: string[]
  motorMakers: string[]
  companies: string[]
  inspectors: string[]
}

const base = '/api/app/pumping-units'
const key = (wellId: string) => ['pumping-units', wellId] as const

export function useWellPumpingUnits(wellId: string) {
  return useQuery({ queryKey: key(wellId), queryFn: () => apiFetch<WellPumpingUnits>(`${base}/${wellId}/for-well`) })
}

export function usePumpingUnitSuggestions() {
  return useQuery({ queryKey: ['pumping-units', 'suggestions'], queryFn: () => apiFetch<Suggestions>(`${base}/suggestions`), staleTime: 60_000 })
}

/** A change answers with the well's whole view; the typed names may have grown, and the reports read the same records. */
function useUnitsMutation<TInput>(wellId: string, mutationFn: (input: TInput) => Promise<WellPumpingUnits>) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn,
    onSuccess: (data) => {
      queryClient.setQueryData(key(wellId), data)
      void queryClient.invalidateQueries({ queryKey: ['pumping-units', 'suggestions'] })
      void queryClient.invalidateQueries({ queryKey: ['reports'] })
    },
  })
}

export function useSaveUnit(wellId: string) {
  return useUnitsMutation(wellId, ({ id, ...input }: UnitFields & { id?: string; completionId: string }) =>
    apiFetch<WellPumpingUnits>(id ? `${base}/${id}` : `${base}/${wellId}`, { method: id ? 'PUT' : 'POST', body: input }),
  )
}

export function useTakeOffUnit(wellId: string) {
  return useUnitsMutation(wellId, ({ id, takenOff }: { id: string; takenOff: string }) =>
    apiFetch<WellPumpingUnits>(`${base}/${id}/take-off`, { method: 'POST', body: { takenOff } }),
  )
}

export function useDeleteUnit(wellId: string) {
  return useUnitsMutation(wellId, (id: string) => apiFetch<WellPumpingUnits>(`${base}/${id}`, { method: 'DELETE' }))
}

export function useSaveInspection(wellId: string) {
  return useUnitsMutation(wellId, ({ id, unitId, ...input }: InspectionFields & { id?: string; unitId: string }) =>
    apiFetch<WellPumpingUnits>(id ? `${base}/${id}/inspection` : `${base}/${unitId}/inspection`, { method: id ? 'PUT' : 'POST', body: input }),
  )
}

export function useDeleteInspection(wellId: string) {
  return useUnitsMutation(wellId, (id: string) => apiFetch<WellPumpingUnits>(`${base}/${id}/inspection`, { method: 'DELETE' }))
}

export function usePumpingUnitSettings() {
  return useQuery({ queryKey: ['pumping-units', 'settings'], queryFn: () => apiFetch<{ intervalMonths: number }>(`${base}/settings`) })
}

export function useSavePumpingUnitSettings() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (intervalMonths: number) => apiFetch<{ intervalMonths: number }>(`${base}/settings`, { method: 'PUT', body: { intervalMonths } }),
    // Every unit's due date moves with the interval.
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['pumping-units'] }),
  })
}
