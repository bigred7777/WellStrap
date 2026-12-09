import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { apiFetch } from '@/lib/api/client'
import type { ComponentSymbol, PlugSymbol, StringKind } from '@/features/setup/api'
import { downholeKey, type DepthReference, type NamedRef } from '../api'
import type { Survey, WellPath } from '../surveys/api'

/*
 * WellStrap's well detail API, as listed by the site's Swagger page. Every call answers with the
 * well's whole downhole record as it now stands.
 *   GET    /api/app/well-detail/{id}?asOf=
 *   POST   /api/app/well-detail/{id}/run-string
 *   PUT, DELETE /api/app/well-detail/{id}/string/{stringId}
 *   POST   /api/app/well-detail/{id}/pull-string/{stringId}
 *   POST   /api/app/well-detail/{id}/component/{stringId}
 *   PUT, DELETE /api/app/well-detail/{id}/component?stringId=&componentId=
 *   POST   /api/app/well-detail/{id}/move-component?stringId=&componentId=
 *   POST   /api/app/well-detail/{id}/{record}            PUT, DELETE /api/app/well-detail/{id}/{record}/{recordId}
 *     where {record} is hole-section, cement-job, perforation, plug, formation-top or fluid-level
 *
 * Depths are measured depths in feet, diameters are inches, weights are pounds per foot.
 */

export interface ComponentFields {
  componentTypeId: string
  quantity: number
  /** The total for the row, in feet. */
  length: number
  outsideDiameter: number | null
  insideDiameter: number | null
  weight: number | null
  grade: string | null
  connection: string | null
  coating: string | null
  manufacturer: string | null
  model: string | null
  serialNumber: string | null
  comments: string | null
}

export interface StringComponent extends ComponentFields {
  id: string
  sequence: number
  componentType: NamedRef
  isMainPipe: boolean
  /** How the schematic draws it, from its component type. */
  symbol: ComponentSymbol
  /** Worked out by the server from the string's top depth and the lengths above. */
  top: number
  bottom: number
}

export interface TubularString {
  id: string
  wellboreId: string
  completionId: string | null
  stringType: NamedRef
  kind: StringKind
  runDate: string
  pulledDate: string | null
  topDepth: number
  bottomDepth: number | null
  isInHole: boolean
  comments: string | null
  components: StringComponent[]
}

export interface HoleSectionFields {
  wellboreId: string
  top: number
  bottom: number
  diameter: number
  comments: string | null
}

export interface HoleSection extends HoleSectionFields {
  id: string
}

export const cementStageKinds = { lead: 1, tail: 2 } as const
export type CementStageKind = (typeof cementStageKinds)[keyof typeof cementStageKinds]

export interface CementStage {
  kind: CementStageKind
  sacks: number | null
  cementClass: string | null
  slurryWeight: number | null
  yield: number | null
  comments: string | null
}

export interface CementJobFields {
  wellboreId: string
  stringId: string | null
  top: number
  bottom: number
  topMethodId: string | null
  jobDate: string | null
  comments: string | null
  stages: CementStage[]
}

export interface CementJob extends CementJobFields {
  id: string
  string: NamedRef | null
  topMethod: NamedRef | null
}

export interface PerforationFields {
  completionId: string
  top: number
  bottom: number
  openedDate: string | null
  closedDate: string | null
  isOpenHole: boolean
  shotsPerFoot: number | null
  totalShots: number | null
  holeDiameter: number | null
  gunType: string | null
  name: string | null
  comments: string | null
}

export interface Perforation extends PerforationFields {
  id: string
  /** True vertical depth of the top and bottom, when the wellbore has a path. Worked out by the server. */
  topTvd?: number | null
  bottomTvd?: number | null
  /** Either depth is below the path's last station. */
  tvdIsProjected?: boolean
  isOpen: boolean
}

export interface PlugFields {
  wellboreId: string
  plugTypeId: string
  top: number
  bottom: number | null
  diameter: number | null
  blocksWellbore: boolean
  setDate: string | null
  removedDate: string | null
  comments: string | null
}

export interface Plug extends PlugFields {
  id: string
  /** True vertical depth of the top and bottom, when the wellbore has a path. Worked out by the server. */
  topTvd?: number | null
  bottomTvd?: number | null
  /** Either depth is below the path's last station. */
  tvdIsProjected?: boolean
  plugType: NamedRef
  /** How the schematic draws it, from its plug type. */
  symbol: PlugSymbol
  isInHole: boolean
}

export interface FormationTopFields {
  wellboreId: string
  formationId: string
  top: number
  bottom: number | null
  comments: string | null
}

export interface FormationTop extends FormationTopFields {
  id: string
  /** True vertical depth of the top and bottom, when the wellbore has a path. Worked out by the server. */
  topTvd?: number | null
  bottomTvd?: number | null
  /** Either depth is below the path's last station. */
  tvdIsProjected?: boolean
  formation: NamedRef
}

export const fluidLevelKinds = { producing: 1, static: 2 } as const
export type FluidLevelKind = (typeof fluidLevelKinds)[keyof typeof fluidLevelKinds]

export interface FluidLevelFields {
  completionId: string
  date: string
  depth: number
  kind: FluidLevelKind
  isStable: boolean
  comments: string | null
}

export interface FluidLevel extends FluidLevelFields {
  id: string
}

export interface CompletionDetail {
  id: string
  number: number
  name: string | null
  /** Tubing and rod strings. */
  strings: TubularString[]
  perforations: Perforation[]
  fluidLevels: FluidLevel[]
}

export interface WellboreDetail {
  id: string
  number: number
  name: string | null
  totalDepth: number | null
  plugBackDepth: number | null
  /** Where this wellbore leaves the one it was sidetracked from. */
  kickOffPoint: number | null
  parentWellboreId: string | null
  /** Shown with the depths; never added to or taken from them. */
  kellyBushingHeight: number | null
  depthReference: DepthReference | null
  /** Casing and liner strings. */
  strings: TubularString[]
  holeSections: HoleSection[]
  cementJobs: CementJob[]
  plugs: Plug[]
  formationTops: FormationTop[]
  completions: CompletionDetail[]
  /** Directional surveys, newest first. */
  surveys?: Survey[]
  /** The path from the definitive survey; null or absent when there is none. */
  path?: WellPath | null
  totalDepthTvd?: number | null
  totalDepthTvdIsProjected?: boolean
}

/** The tab of the well page a warning's record is on. */
export type WarningTab = 'strings' | 'hole' | 'perforations' | 'plugs' | 'surveys'

export interface WellWarning {
  kind: number
  recordType: string
  recordId: string
  wellboreId: string
  message: string
  tab: WarningTab
}

export interface WellDetail {
  wellId: string
  /** The date the "in the hole" and "open" flags refer to. */
  asOf: string
  wellbores: WellboreDetail[]
  warnings: WellWarning[]
}

export interface RunStringInput {
  wellboreId: string
  completionId: string | null
  stringTypeId: string
  runDate: string
  topDepth: number
  copyComponentsFromStringId: string | null
  comments: string | null
}

export interface UpdateStringInput {
  stringId: string
  stringTypeId: string
  runDate: string
  pulledDate: string | null
  topDepth: number
  comments: string | null
}

const base = '/api/app/well-detail'


/** A well's downhole records, with the "in the hole" flags as of today or of the date given. */
export function useWellDetail(wellId: string, asOf?: string) {
  return useQuery({
    queryKey: [...downholeKey(wellId), asOf ?? 'today'],
    queryFn: () => apiFetch<WellDetail>(`${base}/${wellId}${asOf ? `?asOf=${asOf}` : ''}`),
    retry: false,
  })
}

/**
 * Every change answers with the detail as it stands today; that replaces what is on screen.
 * Views of the well as of another date are read again.
 */
export function useDetailMutation<TInput>(wellId: string, mutationFn: (input: TInput) => Promise<WellDetail>) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn,
    onSuccess: async (detail) => {
      queryClient.setQueryData([...downholeKey(wellId), 'today'], detail)
      await queryClient.invalidateQueries({
        queryKey: downholeKey(wellId),
        predicate: (query) => query.queryKey[3] !== 'today',
      })
    },
  })
}

const call = (path: string, method: string, body?: unknown) => apiFetch<WellDetail>(`${base}/${path}`, { method, body })

// Strings and their components

export function useRunString(wellId: string) {
  return useDetailMutation(wellId, (input: RunStringInput) => call(`${wellId}/run-string`, 'POST', input))
}

export function useUpdateString(wellId: string) {
  return useDetailMutation(wellId, ({ stringId, ...input }: UpdateStringInput) =>
    call(`${wellId}/string/${stringId}`, 'PUT', input),
  )
}

export function usePullString(wellId: string) {
  return useDetailMutation(wellId, ({ stringId, pulledDate }: { stringId: string; pulledDate: string }) =>
    call(`${wellId}/pull-string/${stringId}`, 'POST', { pulledDate }),
  )
}

export function useDeleteString(wellId: string) {
  return useDetailMutation(wellId, (stringId: string) => call(`${wellId}/string/${stringId}`, 'DELETE'))
}

export type SaveComponentInput = ComponentFields & { stringId: string; componentId?: string; atSequence?: number | null }

export function useSaveComponent(wellId: string) {
  return useDetailMutation(wellId, ({ stringId, componentId, ...input }: SaveComponentInput) =>
    componentId
      ? call(`${wellId}/component?stringId=${stringId}&componentId=${componentId}`, 'PUT', input)
      : call(`${wellId}/component/${stringId}`, 'POST', input),
  )
}

export function useMoveComponent(wellId: string) {
  return useDetailMutation(
    wellId,
    ({ stringId, componentId, toSequence }: { stringId: string; componentId: string; toSequence: number }) =>
      call(`${wellId}/move-component?stringId=${stringId}&componentId=${componentId}`, 'POST', { toSequence }),
  )
}

export function useDeleteComponent(wellId: string) {
  return useDetailMutation(wellId, ({ stringId, componentId }: { stringId: string; componentId: string }) =>
    call(`${wellId}/component?stringId=${stringId}&componentId=${componentId}`, 'DELETE'),
  )
}

// The other downhole records all save and delete the same way.

export type RecordName = 'hole-section' | 'cement-job' | 'perforation' | 'plug' | 'formation-top' | 'fluid-level'

function useSaveRecord<TFields>(wellId: string, record: RecordName) {
  return useDetailMutation(wellId, ({ id, ...input }: TFields & { id?: string }) =>
    id ? call(`${wellId}/${record}/${id}`, 'PUT', input) : call(`${wellId}/${record}`, 'POST', input),
  )
}

export function useDeleteRecord(wellId: string, record: RecordName) {
  return useDetailMutation(wellId, (id: string) => call(`${wellId}/${record}/${id}`, 'DELETE'))
}

export const useSaveHoleSection = (wellId: string) => useSaveRecord<HoleSectionFields>(wellId, 'hole-section')
export const useSaveCementJob = (wellId: string) => useSaveRecord<CementJobFields>(wellId, 'cement-job')
export const useSavePerforation = (wellId: string) => useSaveRecord<PerforationFields>(wellId, 'perforation')
export const useSavePlug = (wellId: string) => useSaveRecord<PlugFields>(wellId, 'plug')
export const useSaveFormationTop = (wellId: string) => useSaveRecord<FormationTopFields>(wellId, 'formation-top')
export const useSaveFluidLevel = (wellId: string) => useSaveRecord<FluidLevelFields>(wellId, 'fluid-level')
