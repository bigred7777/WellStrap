import { http, HttpResponse } from 'msw'
import { server } from '@/test/server'
import type { NamedRef } from '../api'
import type { StringComponent, TubularString, WellDetail } from './api'

const ref = (id: string, name: string): NamedRef => ({ id, name, isActive: true })

export const component = (n: number, overrides: Partial<StringComponent> = {}): StringComponent => ({
  id: `comp-${n}`,
  sequence: n,
  componentTypeId: 'ct-casing',
  componentType: ref('ct-casing', 'Casing'),
  isMainPipe: true,
  symbol: 1,
  quantity: 1,
  length: 100,
  outsideDiameter: null,
  insideDiameter: null,
  weight: null,
  grade: null,
  connection: null,
  coating: null,
  manufacturer: null,
  model: null,
  serialNumber: null,
  comments: null,
  top: 0,
  bottom: 100,
  ...overrides,
})

export const tubular = (id: string, overrides: Partial<TubularString> = {}): TubularString => ({
  id,
  wellboreId: 'wb-1',
  completionId: null,
  stringType: ref('sty-prod', 'Production casing'),
  kind: 1,
  runDate: '2010-03-01',
  pulledDate: null,
  topDepth: 0,
  bottomDepth: null,
  isInHole: true,
  comments: null,
  components: [],
  ...overrides,
})

/** A well with something on every tab: two casing strings, tubing run twice, rods, and one warning. */
export const wellDetail = (overrides: Partial<WellDetail> = {}): WellDetail => ({
  wellId: 'well-1',
  asOf: '2026-12-07',
  warnings: [
    {
      kind: 4,
      recordType: 'Perforation',
      recordId: 'perf-2',
      wellboreId: 'wb-1',
      message: 'Perforations at 8,450 to 8,500 ft are outside the casing, which ends at 8,400 ft.',
      tab: 'perforations',
    },
  ],
  wellbores: [
    {
      id: 'wb-1',
      number: 1,
      name: 'Original hole',
      totalDepth: 8600,
      plugBackDepth: 8550,
      kickOffPoint: null,
      parentWellboreId: null,
      kellyBushingHeight: 14,
      depthReference: 1,
      strings: [
        tubular('str-surf', {
          stringType: ref('sty-surf', 'Surface casing'),
          runDate: '2010-02-10',
          bottomDepth: 500,
          components: [
            component(1, {
              id: 'c-surf-1', quantity: 16, length: 498.5, outsideDiameter: 8.625, insideDiameter: 8.097, weight: 24, grade: 'J-55', top: 0, bottom: 498.5,
            }),
            component(2, {
              id: 'c-surf-2', componentTypeId: 'ct-shoe', componentType: ref('ct-shoe', 'Float shoe'), isMainPipe: false, symbol: 0, length: 1.5, outsideDiameter: 8.625, top: 498.5, bottom: 500,
            }),
          ],
        }),
        tubular('str-prod', {
          bottomDepth: 8400,
          components: [
            component(1, {
              id: 'c-prod-1', quantity: 271, length: 8398.5, outsideDiameter: 5.5, insideDiameter: 4.892, weight: 17, grade: 'N-80', top: 0, bottom: 8398.5,
            }),
            component(2, {
              id: 'c-prod-2', componentTypeId: 'ct-shoe', componentType: ref('ct-shoe', 'Float shoe'), isMainPipe: false, symbol: 0, length: 1.5, outsideDiameter: 5.5, top: 8398.5, bottom: 8400,
            }),
          ],
        }),
      ],
      holeSections: [
        { id: 'hole-1', wellboreId: 'wb-1', top: 0, bottom: 500, diameter: 12.25, comments: null },
        { id: 'hole-2', wellboreId: 'wb-1', top: 500, bottom: 8600, diameter: 7.875, comments: null },
      ],
      cementJobs: [
        {
          id: 'cem-1',
          wellboreId: 'wb-1',
          stringId: 'str-surf',
          string: ref('str-surf', 'Surface casing'),
          top: 0,
          bottom: 500,
          topMethodId: 'ctm-circ',
          topMethod: ref('ctm-circ', 'Circulated'),
          jobDate: '2010-02-11',
          comments: null,
          stages: [
            { kind: 1, sacks: 220, cementClass: 'C', slurryWeight: 12.8, yield: 1.9, comments: null },
            { kind: 2, sacks: 100, cementClass: 'C', slurryWeight: 14.8, yield: 1.33, comments: null },
          ],
        },
      ],
      plugs: [
        // Shallowest first, as the server sends them.
        {
          id: 'plug-2',
          wellboreId: 'wb-1',
          plugTypeId: 'pt-cement',
          plugType: ref('pt-cement', 'Cement plug'),
          top: 4000,
          bottom: 4100,
          diameter: null,
          blocksWellbore: true,
          setDate: '2014-12-01',
          removedDate: '2015-01-05',
          isInHole: false,
          symbol: 1,
          comments: 'Drilled out.',
        },
        {
          id: 'plug-1',
          wellboreId: 'wb-1',
          plugTypeId: 'pt-cibp',
          plugType: ref('pt-cibp', 'Cast iron bridge plug'),
          top: 8300,
          bottom: 8302,
          diameter: 4.75,
          blocksWellbore: true,
          setDate: '2018-06-14',
          removedDate: null,
          isInHole: true,
          symbol: 2,
          comments: 'Set above the old perforations.',
        },
      ],
      formationTops: [
        { id: 'top-1', wellboreId: 'wb-1', formationId: 'item-8-1', formation: ref('item-8-1', 'San Andres'), top: 4700, bottom: null, comments: null },
      ],
      completions: [
        {
          id: 'comp-1',
          number: 1,
          name: 'San Andres',
          strings: [
            tubular('str-tbg-old', {
              completionId: 'comp-1',
              stringType: ref('sty-tbg', 'Tubing'),
              kind: 3,
              runDate: '2010-03-05',
              pulledDate: '2019-08-12',
              isInHole: false,
              bottomDepth: 8000,
              components: [
                component(1, {
                  id: 'c-old-1', componentTypeId: 'ct-tubing', componentType: ref('ct-tubing', 'Tubing'), quantity: 258, length: 8000, outsideDiameter: 2.875, top: 0, bottom: 8000,
                }),
              ],
            }),
            tubular('str-tbg', {
              completionId: 'comp-1',
              stringType: ref('sty-tbg', 'Tubing'),
              kind: 3,
              runDate: '2019-08-12',
              bottomDepth: 8107.2,
              components: [
                component(1, {
                  id: 'c-tbg-1', componentTypeId: 'ct-tubing', componentType: ref('ct-tubing', 'Tubing'), quantity: 261, length: 8100, outsideDiameter: 2.875, insideDiameter: 2.441, weight: 6.5, grade: 'J-55', top: 0, bottom: 8100,
                }),
                component(2, {
                  id: 'c-tbg-2', componentTypeId: 'ct-packer', componentType: ref('ct-packer', 'Packer'), isMainPipe: false, symbol: 0, length: 7.2, outsideDiameter: 4.625, top: 8100, bottom: 8107.2, manufacturer: 'Baker', model: 'AS-1X',
                }),
              ],
            }),
            tubular('str-rods', {
              completionId: 'comp-1',
              stringType: ref('sty-rods', 'Rods'),
              kind: 4,
              runDate: '2019-08-13',
              bottomDepth: 8050,
              components: [
                component(1, {
                  id: 'c-rod-1', componentTypeId: 'ct-rods', componentType: ref('ct-rods', 'Rods'), quantity: 322, length: 8050, outsideDiameter: 0.875, top: 0, bottom: 8050,
                }),
              ],
            }),
          ],
          perforations: [
            {
              id: 'perf-1', completionId: 'comp-1', top: 8320, bottom: 8380, openedDate: '2010-03-02', closedDate: '2018-06-14', isOpen: false, isOpenHole: false, shotsPerFoot: 4, totalShots: 240, holeDiameter: 0.42, gunType: null, name: 'Lower', comments: 'Squeezed.',
            },
            {
              id: 'perf-2', completionId: 'comp-1', top: 8450, bottom: 8500, openedDate: '2018-06-20', closedDate: null, isOpen: true, isOpenHole: false, shotsPerFoot: null, totalShots: null, holeDiameter: null, gunType: null, name: null, comments: null,
            },
          ],
          fluidLevels: [
            { id: 'fl-1', completionId: 'comp-1', date: '2026-10-01', depth: 6200, kind: 1, isStable: true, comments: null },
            { id: 'fl-2', completionId: 'comp-1', date: '2025-09-15', depth: 6050, kind: 2, isStable: false, comments: 'After a 48 hour shut-in.' },
          ],
        },
      ],
    },
  ],
  ...overrides,
})

/** Answers the detail request for well-1. */
export function answerWellDetail(detail: WellDetail = wellDetail()) {
  server.use(http.get('*/api/app/well-detail/well-1', () => HttpResponse.json(detail)))
}

export interface SentChange {
  method: string
  path: string
  body: unknown
}

/** Records every change a tab sends for well-1, answering each with `answer` (the well as it was, unless given). */
export function recordChanges(answer: WellDetail = wellDetail()): SentChange[] {
  const sent: SentChange[] = []
  const record = async ({ request }: { request: Request }) => {
    const url = new URL(request.url)
    const text = await request.text()
    sent.push({
      method: request.method,
      path: url.pathname.replace('/api/app/well-detail/well-1/', '') + url.search,
      body: text ? JSON.parse(text) : undefined,
    })
    return HttpResponse.json(answer)
  }
  server.use(
    http.post('*/api/app/well-detail/well-1/*', record),
    http.put('*/api/app/well-detail/well-1/*', record),
    http.delete('*/api/app/well-detail/well-1/*', record),
  )
  return sent
}

/** The fixture well with one part of it emptied or replaced. */
export function wellDetailWith(change: (detail: WellDetail) => void): WellDetail {
  const detail = wellDetail()
  change(detail)
  return detail
}
