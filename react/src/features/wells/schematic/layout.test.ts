import { describe, expect, it } from 'vitest'
import { wellDetail } from '../detail/testData'
import { inchText, labelHeight, layoutSchematic, nominal, verticalPadding, type SchematicItem, type SchematicLayout } from './layout'
import { cased, cement, completion, formation, hole, level, options, perforation, plug, string, warning, well, wellbore } from './layoutTestData'

const draw = (bore = cased(), extra: Partial<typeof options> & { from?: number; to?: number } = {}, warnings = [] as ReturnType<typeof warning>[]) =>
  layoutSchematic(well([bore], warnings), 'wb-1', { ...options, ...extra })

/** Half-width for a diameter when the widest thing drawn is the 12 1/4 in hole. */
const half = (diameter: number, widest = 12.25) => (diameter / widest) * 137
/** Distance down the drawing for a depth in an 8,000 ft well drawn 1,000 units tall. */
const y = (depth: number, bottom = 8000) => verticalPadding + (depth / bottom) * 1000

const of = (layout: SchematicLayout, kind: string) => layout.items.filter((x) => x.kind === kind)
const one = (layout: SchematicLayout, recordId: string): SchematicItem => {
  const found = layout.items.filter((x) => x.recordId === recordId)
  expect(found, recordId).toHaveLength(1)
  return found[0]
}

describe('layoutSchematic', () => {
  it('draws nothing and reports empty for a wellbore with no records', () => {
    const layout = draw(wellbore())
    expect(layout.empty).toBe(true)
    expect(layout.items).toEqual([])
    expect(layout.ticks).toEqual([])
    expect(layoutSchematic(well([cased()]), 'no-such-wellbore', options).empty).toBe(true)
  })

  it("draws casing walls at each component's depths and diameter", () => {
    const layout = draw()
    expect(layout.empty).toBe(false)
    expect(layout.window).toEqual({ top: 0, bottom: 8000 })
    expect(layout.centre).toBe(310)

    const pipe = one(layout, 'prod-c1')
    expect(pipe).toMatchObject({ kind: 'casing', key: 'casing:prod-c1', top: 0, bottom: 7898, tab: 'strings', cx: 310, assumed: false, muted: false })
    expect(pipe.y1).toBeCloseTo(y(0))
    expect(pipe.y2).toBeCloseTo(y(7898))
    expect(pipe.outer).toBeCloseTo(half(5.5))
    expect(pipe.inner).toBeCloseTo(half(4.892))

    const shoe = one(layout, 'prod-c2')
    expect(shoe).toMatchObject({ kind: 'component', symbol: 3, top: 7898, bottom: 7900, inner: 0 })
    expect(shoe.outer).toBeCloseTo(half(5.5))

    // The surface casing is drawn before (outside) the production casing.
    const order = layout.items.map((x) => x.recordId)
    expect(order.indexOf('surf-c1')).toBeLessThan(order.indexOf('prod-c1'))
    expect(order.indexOf('h1')).toBeLessThan(order.indexOf('surf-c1'))
  })

  it('uses a wall of 8% where the inside diameter is not recorded', () => {
    const bore = cased()
    bore.strings[1].components[0].insideDiameter = null
    const pipe = one(draw(bore), 'prod-c1')
    expect(pipe.inner).toBeCloseTo(half(5.5) * 0.92)
    expect(pipe.assumed).toBe(false)
  })

  it('leaves out a pulled string and a removed plug', () => {
    const bore = cased()
    bore.completions[0].strings = [
      string('old', 'Tubing', 3, 0, [{ name: 'Tubing', length: 7000, od: 2.875 }], { isInHole: false, pulledDate: '2019-01-01', completionId: 'comp-1' }),
      string('new', 'Tubing', 3, 0, [{ name: 'Tubing', length: 7500, od: 2.875 }], { completionId: 'comp-1' }),
    ]
    bore.plugs = [plug('gone', 4000, 4100, { isInHole: false }), plug('there', 7600, 7602)]
    const ids = draw(bore).items.map((x) => x.recordId)

    expect(ids).toContain('new-c1')
    expect(ids).not.toContain('old-c1')
    expect(ids).toContain('there')
    expect(ids).not.toContain('gone')
  })

  it('puts cement between its casing and the hole wall', () => {
    const layout = draw()
    const surface = of(layout, 'cement').filter((x) => x.recordId === 'cem-surf')
    expect(surface).toHaveLength(1)
    expect(surface[0]).toMatchObject({ top: 0, bottom: 500, tab: 'hole', assumed: false })
    expect(surface[0].inner).toBeCloseTo(half(8.625))
    expect(surface[0].outer).toBeCloseTo(half(12.25))

    const production = of(layout, 'cement').filter((x) => x.recordId === 'cem-prod')
    expect(production).toHaveLength(1)
    expect(production[0].inner).toBeCloseTo(half(5.5))
    expect(production[0].outer).toBeCloseTo(half(7.875))
    expect(production[0].y1).toBeCloseTo(y(3000))
    expect(production[0].y2).toBeCloseTo(y(7900))
  })

  it('puts cement against the next casing out, hole section or not', () => {
    const bore = cased()
    bore.holeSections = []
    bore.cementJobs = [cement('cem-prod', 0, 400, 'prod'), cement('cem-deep', 6000, 7000, 'prod')]
    const layout = draw(bore)
    const widest = 8.625 * 1.25

    // Inside the surface casing: out to its inside wall.
    const shallow = of(layout, 'cement').find((x) => x.recordId === 'cem-prod')!
    expect(shallow.inner).toBeCloseTo(half(5.5, widest))
    expect(shallow.outer).toBeCloseTo(half(8.097, widest))
    expect(shallow.assumed).toBe(false)

    // Below it, with no hole recorded: a stand-in width, marked assumed.
    const deep = of(layout, 'cement').find((x) => x.recordId === 'cem-deep')!
    expect(deep.outer).toBeCloseTo(half(5.5, widest) * 1.25)
    expect(deep.assumed).toBe(true)
    expect(layout.assumed).toContain('Cement, 6,000 to 7,000 ft')
  })

  it('splits cement where what is outside it changes', () => {
    const bore = cased()
    bore.cementJobs = [cement('cem-prod', 200, 900, 'prod')]
    const pieces = of(draw(bore), 'cement')

    // Three pieces: beside the surface pipe, beside its shoe (which has no recorded inside diameter), and below it.
    expect(pieces.map((x) => [x.top, x.bottom, x.part])).toEqual([[200, 498, 0], [498, 500, 1], [500, 900, 2]])
    expect(new Set(pieces.map((x) => x.key))).toEqual(new Set(['cement:cem-prod']))
    // Above the surface shoe it fills out to the inside of the surface casing; below it, to the 7 7/8 in hole.
    expect(pieces[0].outer).toBeCloseTo(half(8.097))
    expect(pieces[2].outer).toBeCloseTo(half(7.875))
    expect(pieces.every((x) => x.name === 'Cement, 200 to 900 ft')).toBe(true)
  })

  it('fills against the innermost casing for a job not tied to a string', () => {
    const bore = cased()
    bore.cementJobs = [cement('loose', 100, 300, null)]
    const piece = of(draw(bore), 'cement')[0]
    expect(piece.inner).toBeCloseTo(half(5.5))
    expect(piece.outer).toBeCloseTo(half(8.097))
  })

  it("gives a component with no diameter its neighbour's size and marks it assumed", () => {
    const bore = cased()
    bore.strings[1].components[1].outsideDiameter = null
    const layout = draw(bore)

    const shoe = one(layout, 'prod-c2')
    expect(shoe.outer).toBeCloseTo(half(5.5))
    expect(shoe.assumed).toBe(true)
    expect(one(layout, 'prod-c1').assumed).toBe(false)
    expect(layout.assumed).toEqual(['Float shoe at 7,898 ft (Production casing)'])
    expect(shoe.facts).toContainEqual({ label: 'Outside diameter', value: 'Not recorded; drawn as 5.5 in' })
  })

  it('gives a string with no sizes at all a nominal width by kind and rank', () => {
    const bare = wellbore({
      totalDepth: 8000,
      strings: [
        string('surf', 'Surface casing', 1, 0, [{ name: 'Casing', length: 500 }]),
        string('prod', 'Production casing', 1, 0, [{ name: 'Casing', length: 7900 }]),
        string('liner', 'Liner', 2, 7700, [{ name: 'Casing', length: 300 }]),
      ],
      completions: [
        completion('comp-1', 1, {
          strings: [
            string('tbg', 'Tubing', 3, 0, [{ name: 'Tubing', length: 7000 }], { completionId: 'comp-1' }),
            string('rods', 'Rods', 4, 0, [{ name: 'Rods', length: 6900 }], { completionId: 'comp-1' }),
          ],
        }),
      ],
    })
    const layout = draw(bare)
    const widest = nominal.outerCasing * 1.25
    const outer = (id: string) => one(layout, id).outer

    expect(outer('surf-c1')).toBeCloseTo(half(9.625, widest))
    expect(outer('prod-c1')).toBeCloseTo(half(9.625 * 0.7, widest))
    expect(outer('liner-c1')).toBeCloseTo(half(9.625 * 0.49, widest))
    expect(outer('tbg-c1')).toBeCloseTo(half(2.875, widest))
    expect(outer('rods-c1')).toBeCloseTo(half(0.875, widest))
    expect(layout.items.filter((x) => x.kind !== 'depth-mark').every((x) => x.assumed)).toBe(true)
    expect(layout.assumed).toHaveLength(5)
  })

  it('draws a string with no components as a stub at its top depth', () => {
    const bore = cased()
    bore.strings.push(string('liner', 'Production liner', 2, 7600, []))
    const stub = one(draw(bore), 'liner')

    expect(stub).toMatchObject({ kind: 'casing', top: 7600, bottom: 7600, assumed: true, name: 'Production liner, no components recorded, top at 7,600 ft' })
    expect(stub.y1).toBeCloseTo(y(7600))
    expect(stub.y2).toBeGreaterThan(stub.y1)
    expect(stub.facts).toContainEqual({ label: 'Components', value: 'None recorded' })
  })

  it('draws a plug inside the innermost casing, narrower when it does not block', () => {
    const bore = cased()
    bore.plugs = [
      plug('deep', 7000, 7002),
      plug('shallow', 300, 310),
      plug('fish', 6000, 6030, { blocksWellbore: false, symbol: 5 }),
      plug('below', 7950, null),
    ]
    const layout = draw(bore)

    expect(one(layout, 'deep')).toMatchObject({ kind: 'plug', symbol: 2, tab: 'plugs', inner: 0, assumed: false })
    expect(one(layout, 'deep').outer).toBeCloseTo(half(4.892))
    // Both strings cross 300 ft; the production casing is the innermost.
    expect(one(layout, 'shallow').outer).toBeCloseTo(half(4.892))
    expect(one(layout, 'fish').outer).toBeCloseTo(half(4.892) * 0.5)
    // Below the shoe there is only hole; a plug with no bottom still has some height.
    const below = one(layout, 'below')
    expect(below.outer).toBeCloseTo(half(7.875))
    expect(below.bottom).toBe(7950)
    expect(below.y2 - below.y1).toBeGreaterThan(0)
    expect(below.name).toBe('Cast iron bridge plug at 7,950 ft')
  })

  it('puts perforations on the innermost casing and open-hole ones on the hole wall', () => {
    const bore = cased()
    bore.completions[0].perforations = [perforation('p1', 7400, 7460), perforation('oh', 7920, 7990, { isOpenHole: true })]
    const layout = draw(bore)

    const shot = one(layout, 'p1')
    expect(shot).toMatchObject({ kind: 'perforation', tab: 'perforations', top: 7400, bottom: 7460, muted: false, name: 'Open perforations, 7,400 to 7,460 ft' })
    expect(shot.inner).toBeCloseTo(half(5.5))
    expect(shot.outer).toBeGreaterThan(shot.inner)
    expect(shot.y1).toBeCloseTo(y(7400))
    expect(shot.y2).toBeCloseTo(y(7460))

    const open = one(layout, 'oh')
    expect(open.inner).toBeCloseTo(half(7.875))
    expect(open.name).toBe('Open open-hole interval, 7,920 to 7,990 ft')
  })

  it('mutes closed perforations and drops them when the option is off', () => {
    const bore = cased()
    bore.completions[0].perforations = [
      perforation('shut', 7400, 7460, { isOpen: false, closedDate: '2018-06-14' }),
      perforation('live', 7100, 7150),
    ]
    const shown = draw(bore)
    expect(one(shown, 'shut')).toMatchObject({ muted: true, name: 'Closed perforations, 7,400 to 7,460 ft' })
    expect(one(shown, 'live').muted).toBe(false)

    const hidden = draw(bore, { showClosedPerforations: false })
    expect(of(hidden, 'perforation').map((x) => x.recordId)).toEqual(['live'])
  })

  it('draws tubing inside casing and rods inside tubing', () => {
    const bore = cased()
    bore.completions[0].strings = [
      string('tbg', 'Tubing', 3, 0, [{ name: 'Tubing', length: 7000, od: 2.875, id: 2.441 }, { name: 'Packer', length: 7, od: 4.625, symbol: 5 }], { completionId: 'comp-1' }),
      string('rods', 'Rods', 4, 0, [{ name: 'Rods', length: 6900, od: 0.875 }, { name: 'Insert pump', length: 20, od: 1.75, symbol: 8 }], { completionId: 'comp-1' }),
    ]
    const layout = draw(bore)
    const [casing, tubing, rod] = [one(layout, 'prod-c1'), one(layout, 'tbg-c1'), one(layout, 'rods-c1')]

    expect(tubing).toMatchObject({ kind: 'tubing', cx: 310 })
    expect(rod).toMatchObject({ kind: 'rods', cx: 310, inner: 0 })
    expect(tubing.outer).toBeLessThan(casing.inner)
    expect(rod.outer).toBeLessThan(tubing.inner)
    expect(one(layout, 'tbg-c2')).toMatchObject({ kind: 'component', symbol: 5, name: 'Packer at 7,000 ft (Tubing)' })
    expect(one(layout, 'rods-c2')).toMatchObject({ kind: 'component', symbol: 8 })
    // Painted after the casing, tubing before the rods inside it.
    const order = layout.items.map((x) => x.recordId)
    expect(order.indexOf('prod-c1')).toBeLessThan(order.indexOf('tbg-c1'))
    expect(order.indexOf('tbg-c1')).toBeLessThan(order.indexOf('rods-c1'))
  })

  it("draws two completions' tubing side by side", () => {
    const bore = cased()
    bore.completions = [
      completion('comp-1', 1, {
        strings: [
          string('t1', 'Tubing', 3, 0, [{ name: 'Tubing', length: 7000, od: 2.375 }], { completionId: 'comp-1' }),
          string('r1', 'Rods', 4, 0, [{ name: 'Rods', length: 6900, od: 0.75 }], { completionId: 'comp-1' }),
        ],
      }),
      completion('comp-2', 2, { strings: [string('t2', 'Tubing', 3, 0, [{ name: 'Tubing', length: 5000, od: 2.375 }], { completionId: 'comp-2' })] }),
    ]
    const layout = draw(bore)
    const [first, second, rod] = [one(layout, 't1-c1'), one(layout, 't2-c1'), one(layout, 'r1-c1')]

    expect(first.cx).toBeLessThan(310)
    expect(second.cx).toBeGreaterThan(310)
    expect((first.cx + second.cx) / 2).toBeCloseTo(310)
    // They do not overlap, and the rods follow their own completion's tubing.
    expect(first.cx + first.outer).toBeLessThan(second.cx - second.outer)
    expect(rod.cx).toBe(first.cx)
  })

  it('draws only the latest fluid level', () => {
    const bore = cased()
    bore.completions[0].fluidLevels = [level('old', '2024-01-10', 5000), level('new', '2026-10-01', 6200), level('mid', '2025-05-05', 5500)]
    const layout = draw(bore)

    expect(of(layout, 'fluid-level').map((x) => x.recordId)).toEqual(['new'])
    const drawn = one(layout, 'new')
    expect(drawn).toMatchObject({ top: 6200, bottom: 6200, tab: 'fluid-levels', name: 'Fluid level at 6,200 ft on Oct 1, 2026' })
    expect(drawn.outer).toBeCloseTo(half(4.892))
    expect(drawn.y1).toBeCloseTo(y(6200))
  })

  it('draws the latest fluid level on or before the date shown, not a later one', () => {
    const bore = cased()
    bore.completions[0].fluidLevels = [level('old', '2024-01-10', 5000), level('new', '2026-10-01', 6200)]
    const layout = layoutSchematic(well([bore], [], '2025-01-01'), 'wb-1', options)
    expect(of(layout, 'fluid-level').map((x) => x.recordId)).toEqual(['old'])
  })

  it('marks total depth and plug-back depth', () => {
    const bore = cased()
    bore.plugBackDepth = 7850
    const marks = of(draw(bore), 'depth-mark')

    expect(marks.map((x) => x.name)).toEqual(['Plug-back depth 7,850 ft', 'Total depth 8,000 ft'])
    expect(marks[1]).toMatchObject({ top: 8000, tab: 'overview', recordId: 'td:wb-1' })
    expect(marks[1].y1).toBeCloseTo(y(8000))
    expect(of(draw(wellbore({ holeSections: [hole('h', 0, 900, 8.75)] })), 'depth-mark')).toEqual([])
  })

  it("carries a record's warning onto its item", () => {
    const bore = cased()
    bore.completions[0].perforations = [perforation('p1', 7400, 7460)]
    const layout = draw(bore, {}, [
      warning('prod-c1', 'Casing is larger than the hole.'),
      warning('surf', 'Surface casing ends below the total depth.'),
      warning('p1', 'Perforations are outside the casing.'),
      warning('cem-prod', 'Cement ends below the total depth.'),
    ])

    expect(one(layout, 'prod-c1').warning).toBe('Casing is larger than the hole.')
    // A warning about a string shows on each of its components.
    expect(one(layout, 'surf-c1').warning).toBe('Surface casing ends below the total depth.')
    expect(one(layout, 'surf-c2').warning).toBe('Surface casing ends below the total depth.')
    expect(one(layout, 'p1').warning).toBe('Perforations are outside the casing.')
    expect(of(layout, 'cement').find((x) => x.recordId === 'cem-prod')!.warning).toBe('Cement ends below the total depth.')
    expect(one(layout, 'prod-c2').warning).toBeNull()
  })

  it('draws oversize casing as recorded, overlapping the hole', () => {
    const bore = cased()
    bore.strings[1].components[0].outsideDiameter = 8.625
    bore.strings[1].components[0].insideDiameter = 8.097
    const layout = draw(bore)

    const pipe = one(layout, 'prod-c1')
    const wall = one(layout, 'h2')
    expect(pipe.outer).toBeCloseTo(half(8.625))
    expect(pipe.outer).toBeGreaterThan(wall.outer)
    // Its cement has no room, and is still drawn, outside the casing.
    const sheath = of(layout, 'cement').find((x) => x.recordId === 'cem-prod')!
    expect(sheath.outer).toBeGreaterThan(sheath.inner)
    expect(sheath.inner).toBeCloseTo(half(8.625))
  })

  it('draws deeper than total depth when the records go deeper', () => {
    const bore = cased()
    bore.totalDepth = 7000
    bore.holeSections = [hole('h1', 0, 500, 12.25), hole('h2', 500, 7000, 7.875)]
    const layout = draw(bore)

    expect(layout.window.bottom).toBe(7900)
    expect(one(layout, 'prod-c2').bottom).toBe(7900)
    expect(one(layout, 'td:wb-1').y1).toBeLessThan(one(layout, 'prod-c2').y2)
  })

  it('drops items outside the window and clips those that cross it', () => {
    const bore = cased()
    bore.completions[0].perforations = [perforation('p1', 7400, 7460)]
    const layout = draw(bore, { from: 7000, to: 7500 })

    expect(layout.window).toEqual({ top: 7000, bottom: 7500 })
    const ids = layout.items.map((x) => x.recordId)
    expect(ids).not.toContain('surf-c1')
    expect(ids).not.toContain('h1')
    expect(ids).not.toContain('prod-c2')
    expect(ids).not.toContain('td:wb-1')
    expect(ids).toContain('p1')

    const pipe = one(layout, 'prod-c1')
    expect([pipe.top, pipe.bottom]).toEqual([0, 7898])
    expect(pipe.y1).toBe(verticalPadding)
    expect(pipe.y2).toBe(options.height - verticalPadding)
    // 500 ft over 1,000 units: the perforations are 120 units tall.
    const shot = one(layout, 'p1')
    expect(shot.y2 - shot.y1).toBeCloseTo(120)
    expect(layout.ticks.map((x) => x.depth)).toEqual([7000, 7050, 7100, 7150, 7200, 7250, 7300, 7350, 7400, 7450, 7500])
  })

  it('names every item with its depths', () => {
    const bore = cased()
    bore.completions[0].perforations = [perforation('p1', 7400, 7460)]
    bore.plugs = [plug('plug', 7600, 7602)]
    const layout = draw(bore)

    expect(layout.items.map((x) => x.name)).toEqual([
      'Hole 12.25 in, 0 to 500 ft',
      'Hole 7.875 in, 500 to 8,000 ft',
      'Cement, 0 to 500 ft',
      'Cement, 3,000 to 7,900 ft',
      'Surface casing, 0 to 498 ft',
      'Float shoe at 498 ft (Surface casing)',
      'Production casing, 0 to 7,898 ft',
      'Float shoe at 7,898 ft (Production casing)',
      'Open perforations, 7,400 to 7,460 ft',
      'Cast iron bridge plug at 7,600 to 7,602 ft',
      'Total depth 8,000 ft',
    ])
    expect(layout.items.every((x) => x.facts.length > 0)).toBe(true)
  })

  it('never produces a coordinate that is not a finite number', () => {
    const unsized = wellbore({
      strings: [string('s', 'Surface casing', 1, 0, [{ name: 'Casing', length: 400 }, { name: 'Float shoe', length: 2 }]), string('empty', 'Liner', 2, 300, [])],
      cementJobs: [cement('c', 0, 400, 's'), cement('loose', 100, 200, null)],
      plugs: [plug('p', 350, null)],
      completions: [
        completion('comp-1', 1, {
          strings: [string('t', 'Tubing', 3, 0, [], { completionId: 'comp-1' }), string('r', 'Rods', 4, 0, [{ name: 'Rods', length: 300 }], { completionId: 'comp-1' })],
          perforations: [perforation('pf', 380, 390), perforation('oh', 395, 399, { isOpenHole: true })],
          fluidLevels: [level('l', '2026-01-01', 200)],
        }),
      ],
    })
    const surfaceOnly = wellbore({ totalDepth: 0 })
    const zeroSizes = cased()
    zeroSizes.strings.forEach((s) => s.components.forEach((c) => Object.assign(c, { outsideDiameter: 0, insideDiameter: 0 })))
    zeroSizes.holeSections.forEach((h) => (h.diameter = 0))
    const fixtures = [cased(), unsized, surfaceOnly, zeroSizes, wellbore(), wellDetail().wellbores[0]]

    for (const [index, bore] of fixtures.entries()) {
      for (const extra of [{}, { from: 100, to: 100 }, { from: 9e9, to: -5 }, { from: Number.NaN }]) {
        const layout = layoutSchematic(well([bore]), bore.id, { ...options, ...extra })
        const numbers = [
          layout.centre, layout.window.top, layout.window.bottom,
          ...layout.ticks.flatMap((t) => [t.depth, t.y]),
          ...layout.items.flatMap((x) => [x.top, x.bottom, x.y1, x.y2, x.cx, x.inner, x.outer]),
        ]
        expect(numbers.every(Number.isFinite), `fixture ${index}`).toBe(true)
        expect(layout.items.every((x) => x.outer > 0 && x.y2 >= x.y1 && x.outer >= x.inner), `fixture ${index}`).toBe(true)
      }
    }
  })
})

describe('labels', () => {
  const texts = (layout: SchematicLayout, side: 'left' | 'right' = 'right') => layout.labels.filter((x) => x.side === side).map((x) => x.text)

  it('labels each string at its shoe with size, weight and depth', () => {
    const layout = draw()
    expect(texts(layout)).toContain('Surface casing 8 5/8 in 24 lb/ft at 500 ft')
    expect(texts(layout)).toContain('Production casing 5 1/2 in 17 lb/ft at 7,900 ft')

    const label = layout.labels.find((x) => x.text.startsWith('Production casing'))!
    expect(label.anchorY).toBeCloseTo(y(7900))
    // It points at the string's last component, the shoe, and the shoe gets no second label.
    expect(label.itemKey).toBe('component:prod-c2')
    expect(texts(layout).filter((x) => x.startsWith('Float shoe'))).toEqual([])
  })

  it('leaves size and weight out of a label when they are unknown', () => {
    const bore = cased()
    bore.strings[1].components.forEach((c) => Object.assign(c, { outsideDiameter: null, weight: null }))
    bore.strings[0].components[0].weight = null
    bore.strings.push(string('liner', 'Production liner', 2, 7600, []))
    const layout = draw(bore)

    expect(texts(layout)).toContain('Production casing at 7,900 ft')
    expect(texts(layout)).toContain('Surface casing 8 5/8 in at 500 ft')
    expect(texts(layout)).toContain('Production liner, no components recorded')
  })

  it('labels non-pipe components, plugs, perforations, fluid level and depth marks on the right', () => {
    const bore = cased()
    bore.plugBackDepth = 7850
    bore.plugs = [plug('plug', 7600, 7602)]
    bore.completions[0] = completion('comp-1', 1, {
      strings: [
        string('tbg', 'Tubing', 3, 0, [
          { name: 'Tubing', length: 7000, od: 2.875, weight: 6.5 },
          { name: 'Packer', length: 7, od: 4.625, symbol: 5 },
          { name: 'Tubing', length: 60, od: 2.875, symbol: 1, main: true },
          { name: 'Seating nipple', length: 1, od: 2.875, symbol: 7 },
        ], { completionId: 'comp-1' }),
      ],
      perforations: [perforation('p1', 7400, 7460), perforation('p2', 7500, 7520, { isOpen: false }), perforation('oh', 7920, 7990, { isOpenHole: true })],
      fluidLevels: [level('l', '2026-10-01', 6200)],
    })
    const layout = draw(bore)

    expect(texts(layout)).toEqual([
      'Surface casing 8 5/8 in 24 lb/ft at 500 ft',
      'Fluid level 6,200 ft, Oct 1, 2026',
      'Packer 7,000 ft',
      'Tubing 2 7/8 in 6.5 lb/ft at 7,068 ft',
      'Perforations 7,400 to 7,460 ft',
      'Perforations 7,500 to 7,520 ft (closed)',
      'Cast iron bridge plug 7,600 to 7,602 ft',
      'Plug-back depth 7,850 ft',
      'Production casing 5 1/2 in 17 lb/ft at 7,900 ft',
      'Open hole 7,920 to 7,990 ft',
      'Total depth 8,000 ft',
    ])
    // Every label points at something drawn.
    const keys = new Set(layout.items.map((x) => x.key))
    expect(layout.labels.every((x) => keys.has(x.itemKey))).toBe(true)
  })

  it('labels formation tops on the left and draws them across the full width', () => {
    const bore = cased()
    bore.formationTops = [formation('f1', 'San Andres', 4700), formation('f2', 'Wolfcamp', 7300)]
    const layout = draw(bore)

    expect(texts(layout, 'left')).toEqual(['San Andres 4,700 ft', 'Wolfcamp 7,300 ft'])
    const top = one(layout, 'f1')
    expect(top).toMatchObject({ kind: 'formation', tab: 'formations', top: 4700, name: 'San Andres top at 4,700 ft', outer: layout.maxHalfWidth })
    expect(top.y1).toBeCloseTo(y(4700))
    // Behind everything else.
    expect(layout.items[0].kind).toBe('formation')
    expect(texts(layout).some((x) => x.includes('San Andres'))).toBe(false)
  })

  it('spreads labels that would overlap and keeps their order', () => {
    const bore = cased()
    bore.plugs = [plug('a', 7000, 7002), plug('b', 7010, 7012), plug('c', 7020, 7022), plug('d', 7025, null)]
    const layout = draw(bore)
    const right = layout.labels.filter((x) => x.side === 'right').sort((p, q) => p.y - q.y)

    for (let i = 1; i < right.length; i++) {
      expect(right[i].y - right[i - 1].y, right[i].text).toBeGreaterThanOrEqual(labelHeight - 1e-9)
      expect(right[i].anchorY, right[i].text).toBeGreaterThanOrEqual(right[i - 1].anchorY)
    }
    const plugs = right.filter((x) => x.text.startsWith('Cast iron'))
    expect(plugs.map((x) => x.itemKey)).toEqual(['plug:a', 'plug:b', 'plug:c', 'plug:d'])
    // The first stays where its plug is; the rest are pushed down from it.
    expect(plugs[0].y).toBeCloseTo(plugs[0].anchorY)
    expect(plugs[3].y).toBeGreaterThan(plugs[3].anchorY)
  })

  it('shifts a run of labels up when it would run off the bottom', () => {
    const bore = cased()
    bore.plugBackDepth = 7995
    bore.plugs = [plug('a', 7990, 7992), plug('b', 7994, null), plug('c', 7996, null)]
    const layout = draw(bore)
    const right = layout.labels.filter((x) => x.side === 'right').sort((p, q) => p.y - q.y)

    expect(Math.max(...right.map((x) => x.y))).toBeLessThanOrEqual(options.height - verticalPadding)
    for (let i = 1; i < right.length; i++) {
      expect(right[i].y - right[i - 1].y).toBeGreaterThanOrEqual(labelHeight - 1e-9)
    }
    expect(right.at(-1)!.text).toBe('Total depth 8,000 ft')
    expect(right.at(-1)!.y).toBeLessThan(right.at(-1)!.anchorY + 1e-9)
  })

  it('leaves out labels for what is outside the window', () => {
    const layout = draw(cased(), { from: 7000, to: 7950 })
    expect(texts(layout)).toEqual(['Production casing 5 1/2 in 17 lb/ft at 7,900 ft'])
  })

  it('writes diameters as inches with common fractions', () => {
    expect([5.5, 8.625, 2.875, 13.375, 7, 0.875, 9.625, 4.5, 1.0625].map(inchText)).toEqual([
      '5 1/2', '8 5/8', '2 7/8', '13 3/8', '7', '7/8', '9 5/8', '4 1/2', '1 1/16',
    ])
    expect(inchText(4.892)).toBe('4.892')
    expect(inchText(2.441)).toBe('2.441')
  })
})

describe('sidetracks', () => {
  /** The original hole, and a sidetrack leaving it at 5,000 ft with a liner hung at 4,800 ft. */
  function sidetracked() {
    const original = cased()
    original.name = 'Original hole'
    original.plugs = [plug('kick-plug', 5000, 5030)]
    original.formationTops = [formation('f1', 'San Andres', 4700)]
    original.completions[0] = completion('comp-1', 1, {
      strings: [string('old-tbg', 'Tubing', 3, 0, [{ name: 'Tubing', length: 7000, od: 2.875 }], { completionId: 'comp-1' })],
      perforations: [perforation('old-perf', 7400, 7460)],
    })
    const sidetrack = wellbore({
      id: 'wb-2',
      number: 2,
      name: 'Sidetrack 1',
      totalDepth: 9000,
      kickOffPoint: 5000,
      parentWellboreId: 'wb-1',
      holeSections: [hole('st-hole', 5000, 9000, 4.75)],
      strings: [string('liner', 'Production liner', 2, 4800, [{ name: 'Liner hanger', length: 10, od: 4.75, symbol: 4, main: false }, { name: 'Casing', length: 4180, od: 4.5, id: 4, symbol: 1, main: true }], { wellboreId: 'wb-2' })],
      cementJobs: [{ ...cement('st-cem', 4800, 8990, 'liner'), wellboreId: 'wb-2' }],
      completions: [completion('comp-2', 1, { strings: [string('st-tbg', 'Tubing', 3, 0, [{ name: 'Tubing', length: 4700, od: 2.875 }], { wellboreId: 'wb-2', completionId: 'comp-2' })] })],
    })
    return well([original, sidetrack])
  }
  const drawSidetrack = (detail = sidetracked()) => layoutSchematic(detail, 'wb-2', options)

  it("draws the parent's hole, casing and cement above the kick-off point, muted", () => {
    const layout = drawSidetrack()
    expect(layout.window).toEqual({ top: 0, bottom: 9000 })

    const pipe = one(layout, 'parent:prod-c1')
    expect(pipe).toMatchObject({ kind: 'casing', muted: true, top: 0, bottom: 5000, name: 'Production casing, 0 to 5,000 ft (parent wellbore)', warning: null })
    expect(one(layout, 'parent:surf-c1')).toMatchObject({ muted: true, bottom: 498 })
    expect(one(layout, 'parent:h2')).toMatchObject({ kind: 'hole', muted: true, top: 500, bottom: 5000 })
    const sheath = layout.items.filter((x) => x.recordId === 'parent:cem-prod')
    expect(sheath.map((x) => [x.top, x.bottom, x.muted])).toEqual([[3000, 5000, true]])
    // Nothing of the parent below where the sidetrack left it.
    expect(layout.items.filter((x) => x.muted).every((x) => x.bottom <= 5000)).toBe(true)
    expect(layout.items.map((x) => x.recordId)).not.toContain('parent:prod-c2')

    // Where the liner laps inside the parent's casing, its cement stops at that casing, not at the parent's hole.
    const lap = layout.items.find((x) => x.recordId === 'st-cem' && x.top === 4800)!
    expect(lap.bottom).toBe(4810)
    expect(Math.abs(lap.outer - pipe.inner)).toBeLessThan(1)
    expect(lap.outer).toBeLessThan(one(layout, 'parent:h2').outer - 10)

    // The sidetrack's own records are drawn as usual, after the parent's.
    expect(one(layout, 'liner-c2')).toMatchObject({ muted: false, top: 4810, bottom: 8990 })
    const order = layout.items.map((x) => x.recordId)
    expect(order.indexOf('parent:prod-c1')).toBeLessThan(order.indexOf('liner-c1'))

    const mark = one(layout, 'window:wb-2')
    expect(mark).toMatchObject({ kind: 'depth-mark', top: 5000, name: 'Sidetrack window 5,000 ft' })
    expect(layout.labels.map((x) => x.text)).toContain('Sidetrack window 5,000 ft, from Original hole')
    expect(layout.labels.some((x) => x.text.includes('Production casing'))).toBe(false)
  })

  it("puts the sidetrack's tubing inside the parent's casing above the kick-off point", () => {
    const detail = sidetracked()
    detail.wellbores[1].plugs = [{ ...plug('st-plug', 3000, 3002), wellboreId: 'wb-2' }]
    const layout = drawSidetrack(detail)

    // A plug above the kick-off point sits inside the parent's production casing.
    expect(one(layout, 'st-plug').outer).toBeCloseTo(one(layout, 'parent:prod-c1').inner)
    expect(one(layout, 'st-plug').assumed).toBe(false)
    expect(one(layout, 'st-tbg-c1').outer).toBeLessThan(one(layout, 'parent:prod-c1').inner)
  })

  it("does not draw the parent's tubing, rods, perforations or plugs", () => {
    const ids = drawSidetrack().items.map((x) => x.recordId).join(' ')
    for (const id of ['old-tbg', 'old-perf', 'kick-plug', 'f1']) {
      expect(ids).not.toContain(id)
    }
    expect(drawSidetrack().items.filter((x) => x.muted).every((x) => ['hole', 'cement', 'casing', 'component'].includes(x.kind))).toBe(true)
  })

  it('follows a sidetrack of a sidetrack to the first wellbore', () => {
    const detail = sidetracked()
    detail.wellbores.push(
      wellbore({
        id: 'wb-3', number: 3, name: 'Sidetrack 2', totalDepth: 9500, kickOffPoint: 7000, parentWellboreId: 'wb-2',
        holeSections: [hole('st2-hole', 7000, 9500, 3.875)],
      }),
    )
    const layout = layoutSchematic(detail, 'wb-3', options)
    const muted = layout.items.filter((x) => x.muted)

    // The first sidetrack down to 7,000 ft, and the original hole down to 5,000 ft where that left it.
    expect(one(layout, 'parent:liner-c2')).toMatchObject({ top: 4810, bottom: 7000 })
    expect(one(layout, 'parent:st-hole')).toMatchObject({ top: 5000, bottom: 7000 })
    expect(one(layout, 'parent:prod-c1')).toMatchObject({ top: 0, bottom: 5000 })
    expect(muted.filter((x) => x.recordId.endsWith('h2'))[0].bottom).toBe(5000)
    expect(layout.labels.map((x) => x.text)).toContain('Sidetrack window 7,000 ft, from Sidetrack 1')
  })

  it('stops following parents after the first repeat', () => {
    const detail = sidetracked()
    // Bad data: each names the other.
    Object.assign(detail.wellbores[0], { parentWellboreId: 'wb-2', kickOffPoint: 100 })
    const layout = drawSidetrack(detail)

    expect(layout.items.filter((x) => x.recordId === 'parent:prod-c1')).toHaveLength(1)
    expect(layout.items.some((x) => x.recordId.startsWith('parent:liner'))).toBe(false)
    expect(layout.items.map((x) => x.key + x.part).length).toBe(new Set(layout.items.map((x) => x.key + ':' + x.part)).size)
  })

  it('draws a sidetrack alone when it has no parent or no kick-off point', () => {
    const noParent = sidetracked()
    noParent.wellbores[1].parentWellboreId = null
    const alone = drawSidetrack(noParent)
    expect(alone.items.some((x) => x.muted)).toBe(false)
    expect(alone.items.some((x) => x.recordId.startsWith('window:'))).toBe(false)
    expect(alone.window).toEqual({ top: 0, bottom: 9000 })

    const noKickOff = sidetracked()
    noKickOff.wellbores[1].kickOffPoint = null
    expect(drawSidetrack(noKickOff).items.some((x) => x.muted)).toBe(false)

    const missingParent = sidetracked()
    missingParent.wellbores[1].parentWellboreId = 'gone'
    expect(drawSidetrack(missingParent).items.some((x) => x.muted)).toBe(false)
  })
})
