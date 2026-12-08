import { describe, expect, it } from 'vitest'
import { wellDetail } from '../detail/testData'
import { layoutSchematic, nominal, verticalPadding, type SchematicItem, type SchematicLayout } from './layout'
import { cased, cement, completion, hole, level, options, perforation, plug, string, warning, well, wellbore } from './layoutTestData'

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

  it('puts cement against the next casing out where there is no hole section', () => {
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

  it('splits cement where the hole size changes', () => {
    const bore = cased()
    bore.cementJobs = [cement('cem-prod', 200, 900, 'prod')]
    const pieces = of(draw(bore), 'cement')

    expect(pieces.map((x) => [x.top, x.bottom, x.part])).toEqual([[200, 500, 0], [500, 900, 1]])
    expect(new Set(pieces.map((x) => x.key))).toEqual(new Set(['cement:cem-prod']))
    // Above the surface shoe the hole is 12 1/4 in; below it 7 7/8 in.
    expect(pieces[0].outer).toBeCloseTo(half(12.25))
    expect(pieces[1].outer).toBeCloseTo(half(7.875))
    expect(pieces.every((x) => x.name === 'Cement, 200 to 900 ft')).toBe(true)
  })

  it('fills against the innermost casing for a job not tied to a string', () => {
    const bore = cased()
    bore.cementJobs = [cement('loose', 100, 300, null)]
    const piece = of(draw(bore), 'cement')[0]
    expect(piece.inner).toBeCloseTo(half(5.5))
    expect(piece.outer).toBeCloseTo(half(12.25))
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
