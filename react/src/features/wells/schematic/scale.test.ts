import { describe, expect, it } from 'vitest'
import { wellDetail, wellDetailWith } from '../detail/testData'
import { axisTicks, depthRange, depthScale, minimumHalfWidth, resolveWindow, widthScale } from './scale'

/** The fixture well stripped to nothing, then given back one kind of record at a time. */
function bare(change: (bore: ReturnType<typeof wellDetail>['wellbores'][0]) => void = () => {}) {
  return wellDetailWith((detail) => {
    const bore = detail.wellbores[0]
    Object.assign(bore, { totalDepth: null, plugBackDepth: null, strings: [], holeSections: [], cementJobs: [], plugs: [], formationTops: [] })
    bore.completions[0] = { ...bore.completions[0], strings: [], perforations: [], fluidLevels: [] }
    change(bore)
  })
}

describe('depthRange', () => {
  it('ranges from 0 to the deepest of total depth, hole, strings, perforations and plugs', () => {
    const full = wellDetail()
    expect(depthRange(full, 'wb-1')).toEqual({ top: 0, bottom: 8600 })

    expect(depthRange(bare((b) => (b.totalDepth = 7000)), 'wb-1')).toEqual({ top: 0, bottom: 7000 })
    expect(depthRange(bare((b) => (b.holeSections = full.wellbores[0].holeSections)), 'wb-1')).toEqual({ top: 0, bottom: 8600 })
    expect(depthRange(bare((b) => (b.strings = [full.wellbores[0].strings[0]])), 'wb-1')).toEqual({ top: 0, bottom: 500 })
    expect(depthRange(bare((b) => (b.completions[0].perforations = full.wellbores[0].completions[0].perforations)), 'wb-1')).toEqual({ top: 0, bottom: 8500 })
    expect(depthRange(bare((b) => (b.plugs = [full.wellbores[0].plugs[1]])), 'wb-1')).toEqual({ top: 0, bottom: 8302 })
    expect(depthRange(bare((b) => (b.completions[0].strings = [full.wellbores[0].completions[0].strings[1]])), 'wb-1')).toEqual({ top: 0, bottom: 8107.2 })
  })

  it('leaves out pulled strings and removed plugs', () => {
    const full = wellDetail()
    const pulled = full.wellbores[0].completions[0].strings[0]
    const removed = full.wellbores[0].plugs[0]
    expect(pulled.isInHole || removed.isInHole).toBe(false)
    expect(depthRange(bare((b) => {
      b.completions[0].strings = [pulled]
      b.plugs = [removed]
      b.totalDepth = 300
    }), 'wb-1')).toEqual({ top: 0, bottom: 300 })
  })

  it('returns null when the wellbore has nothing with a depth', () => {
    expect(depthRange(bare(), 'wb-1')).toBeNull()
    expect(depthRange(wellDetail(), 'no-such-wellbore')).toBeNull()
  })

  it('starts a sidetrack that has no parent at its own shallowest record', () => {
    const sidetrack = bare((b) => {
      b.kickOffPoint = 5000
      b.totalDepth = 9000
      b.holeSections = [{ id: 'h', wellboreId: 'wb-1', top: 5000, bottom: 9000, diameter: 4.75, comments: null }]
    })
    expect(depthRange(sidetrack, 'wb-1')).toEqual({ top: 5000, bottom: 9000 })

    sidetrack.wellbores[0].parentWellboreId = 'wb-0'
    expect(depthRange(sidetrack, 'wb-1')).toEqual({ top: 0, bottom: 9000 })
  })

  it('gives a well recorded only at surface some height', () => {
    expect(depthRange(bare((b) => (b.totalDepth = 0)), 'wb-1')).toEqual({ top: 0, bottom: 100 })
  })
})

describe('resolveWindow', () => {
  const range = { top: 0, bottom: 9000 }

  it('uses the whole range when nothing is asked for', () => {
    expect(resolveWindow(range)).toEqual(range)
    expect(resolveWindow(range, 2000)).toEqual({ top: 2000, bottom: 9000 })
    expect(resolveWindow(range, undefined, 3000)).toEqual({ top: 0, bottom: 3000 })
  })

  it('falls back to the full range for an empty or reversed window', () => {
    expect(resolveWindow(range, 5000, 5000)).toEqual(range)
    expect(resolveWindow(range, 6000, 2000)).toEqual(range)
    expect(resolveWindow(range, Number.NaN, Number.POSITIVE_INFINITY)).toEqual(range)
    expect(resolveWindow(range, 9500, 9800)).toEqual(range)
  })

  it('clamps a window that reaches outside the well', () => {
    expect(resolveWindow(range, -500, 4000)).toEqual({ top: 0, bottom: 4000 })
    expect(resolveWindow(range, 8000, 12000)).toEqual({ top: 8000, bottom: 9000 })
  })
})

describe('scales', () => {
  it('maps depth linearly onto the height', () => {
    const y = depthScale({ top: 2000, bottom: 6000 }, 1000)
    expect(y(2000)).toBe(0)
    expect(y(6000)).toBe(1000)
    expect(y(3000)).toBe(250)
    expect(y(1000)).toBe(-250)
  })

  it('maps diameter onto half-width and never below the floor', () => {
    const w = widthScale(12.25, 200)
    expect(w(12.25)).toBe(200)
    expect(w(6.125)).toBe(100)
    expect(w(0.01)).toBe(minimumHalfWidth)
    expect(Number.isFinite(widthScale(0, 200)(5))).toBe(true)
  })

  it('chooses 5 to 12 round ticks for ranges from 200 ft to 25,000 ft', () => {
    for (const bottom of [200, 350, 500, 999, 1500, 2400, 4300, 7100, 9000, 11100, 16500, 25000]) {
      const ticks = axisTicks({ top: 0, bottom })
      expect(ticks.length, `0 to ${bottom}`).toBeGreaterThanOrEqual(5)
      expect(ticks.length, `0 to ${bottom}`).toBeLessThanOrEqual(12)
      expect(ticks[0]).toBe(0)
      const step = ticks[1] - ticks[0]
      const leading = step / 10 ** Math.floor(Math.log10(step))
      expect([1, 2, 2.5, 5]).toContain(Math.round(leading * 10) / 10)
      expect(ticks.every((x, i) => i === 0 || Math.abs(x - ticks[i - 1] - step) < 1e-6)).toBe(true)
    }

    expect(axisTicks({ top: 8120, bottom: 8480 })).toEqual([8150, 8200, 8250, 8300, 8350, 8400, 8450])
  })
})
