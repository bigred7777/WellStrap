import type { ComponentSymbol, PlugSymbol, StringKind } from '@/features/setup/api'
import type {
  CementJob,
  CompletionDetail,
  FluidLevel,
  FormationTop,
  HoleSection,
  Perforation,
  Plug,
  StringComponent,
  TubularString,
  WellboreDetail,
  WellDetail,
  WellWarning,
} from '../detail/api'

/*
 * Small wells built by hand for the layout tests. Each builder takes only what a test is about;
 * component depths are worked out from the lengths, as the server does.
 */

const ref = (id: string, name: string) => ({ id, name, isActive: true })

export interface PartSpec {
  name: string
  length: number
  od?: number | null
  id?: number | null
  weight?: number | null
  symbol?: ComponentSymbol
  main?: boolean
}

export function string(id: string, typeName: string, kind: StringKind, topDepth: number, parts: PartSpec[], overrides: Partial<TubularString> = {}): TubularString {
  let depth = topDepth
  const components: StringComponent[] = parts.map((part, index) => {
    const top = depth
    depth += part.length
    return {
      id: `${id}-c${index + 1}`,
      sequence: index + 1,
      componentTypeId: `ct-${part.name}`,
      componentType: ref(`ct-${part.name}`, part.name),
      isMainPipe: part.main ?? index === 0,
      symbol: part.symbol ?? (index === 0 ? 1 : 0),
      quantity: 1,
      length: part.length,
      outsideDiameter: part.od ?? null,
      insideDiameter: part.id ?? null,
      weight: part.weight ?? null,
      grade: null,
      connection: null,
      coating: null,
      manufacturer: null,
      model: null,
      serialNumber: null,
      comments: null,
      top,
      bottom: depth,
    }
  })
  return {
    id,
    wellboreId: 'wb-1',
    completionId: null,
    stringType: ref(`sty-${typeName}`, typeName),
    kind,
    runDate: '2010-03-01',
    pulledDate: null,
    topDepth,
    bottomDepth: components.length > 0 ? depth : null,
    isInHole: true,
    comments: null,
    components,
    ...overrides,
  }
}

export const hole = (id: string, top: number, bottom: number, diameter: number): HoleSection => ({ id, wellboreId: 'wb-1', top, bottom, diameter, comments: null })

export const cement = (id: string, top: number, bottom: number, stringId: string | null): CementJob => ({
  id, wellboreId: 'wb-1', stringId, string: stringId ? ref(stringId, 'Casing') : null, top, bottom, topMethodId: null, topMethod: null,
  jobDate: null, comments: null, stages: [],
})

export const perforation = (id: string, top: number, bottom: number, overrides: Partial<Perforation> = {}): Perforation => ({
  id, completionId: 'comp-1', top, bottom, openedDate: '2010-03-02', closedDate: null, isOpen: true, isOpenHole: false, shotsPerFoot: null,
  totalShots: null, holeDiameter: null, gunType: null, name: null, comments: null, ...overrides,
})

export const plug = (id: string, top: number, bottom: number | null, overrides: Partial<Plug> = {}): Plug => ({
  id, wellboreId: 'wb-1', plugTypeId: 'pt-1', plugType: ref('pt-1', 'Cast iron bridge plug'), symbol: 2 as PlugSymbol, top, bottom,
  diameter: null, blocksWellbore: true, setDate: null, removedDate: null, isInHole: true, comments: null, ...overrides,
})

export const formation = (id: string, name: string, top: number): FormationTop => ({
  id, wellboreId: 'wb-1', formationId: `f-${id}`, formation: ref(`f-${id}`, name), top, bottom: null, comments: null,
})

export const level = (id: string, date: string, depth: number): FluidLevel => ({ id, completionId: 'comp-1', date, depth, kind: 1, isStable: true, comments: null })

export const completion = (id: string, number: number, parts: Partial<CompletionDetail> = {}): CompletionDetail => ({
  id, number, name: null, strings: [], perforations: [], fluidLevels: [], ...parts,
})

export const wellbore = (parts: Partial<WellboreDetail> = {}): WellboreDetail => ({
  id: 'wb-1', number: 1, name: null, totalDepth: null, plugBackDepth: null, kickOffPoint: null, parentWellboreId: null, kellyBushingHeight: null,
  depthReference: null, strings: [], holeSections: [], cementJobs: [], plugs: [], formationTops: [], completions: [completion('comp-1', 1)],
  ...parts,
})

export const well = (wellbores: WellboreDetail[], warnings: WellWarning[] = [], asOf = '2026-12-08'): WellDetail => ({
  wellId: 'well-1', asOf, wellbores, warnings,
})

export const warning = (recordId: string, message: string): WellWarning => ({
  kind: 1, recordType: 'Component', recordId, wellboreId: 'wb-1', message, tab: 'strings',
})

/** Surface and production casing, cemented, in a two-size hole. The usual starting point. */
export const cased = (): WellboreDetail =>
  wellbore({
    totalDepth: 8000,
    holeSections: [hole('h1', 0, 500, 12.25), hole('h2', 500, 8000, 7.875)],
    strings: [
      string('surf', 'Surface casing', 1, 0, [{ name: 'Casing', length: 498, od: 8.625, id: 8.097, weight: 24 }, { name: 'Float shoe', length: 2, od: 8.625, symbol: 3 }]),
      string('prod', 'Production casing', 1, 0, [{ name: 'Casing', length: 7898, od: 5.5, id: 4.892, weight: 17 }, { name: 'Float shoe', length: 2, od: 5.5, symbol: 3 }]),
    ],
    cementJobs: [cement('cem-surf', 0, 500, 'surf'), cement('cem-prod', 3000, 7900, 'prod')],
  })

export const options = { width: 720, height: 1048, showClosedPerforations: true }
