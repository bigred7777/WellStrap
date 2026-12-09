import { describe, expect, it } from 'vitest'
import { checkStations, parseStations, surveyTypes } from './parseStations'

const st = (measuredDepth: number, inclination: number, azimuth: number | null = null) => ({ measuredDepth, inclination, azimuth })

describe('parseStations', () => {
  it('reads tab-separated rows as copied from a spreadsheet, skipping the heading and blank lines', () => {
    const read = parseStations('MD\tIncl\tAzim\r\n0\t0\t0\r\n7,400.5\t9.6\t354.7\r\n\r\n8,300\t90\t355\r\n\r\n')
    expect(read.problems).toEqual([])
    expect(read.stations).toMatchObject([st(0, 0, 0), st(7400.5, 9.6, 354.7), st(8300, 90, 355)])
    expect(read.linesRead).toBe(3)
    expect(read.stations.map((x) => x.line)).toEqual([2, 3, 5])
  })

  it('reads commas, semicolons and runs of spaces as separators', () => {
    expect(parseStations('100,1.5,90\n200, 2 , 91').stations).toMatchObject([st(100, 1.5, 90), st(200, 2, 91)])
    expect(parseStations('100;1.5;90').stations).toMatchObject([st(100, 1.5, 90)])
    expect(parseStations('  100   1.5    90  \n200 2 91').stations).toMatchObject([st(100, 1.5, 90), st(200, 2, 91)])
    // With spaces or tabs between columns, a comma inside a number is a thousands separator.
    expect(parseStations('7,400 9.6 354.7').stations).toMatchObject([st(7400, 9.6, 354.7)])
  })

  it('takes two columns as depth and inclination with no azimuth, and an empty third column the same', () => {
    expect(parseStations('500\t1.25\n1000\t2').stations).toMatchObject([st(500, 1.25), st(1000, 2)])
    expect(parseStations('500\t1.25\t\n0,0,').stations).toMatchObject([st(500, 1.25), st(0, 0)])
  })

  it('reports each line it cannot read, by its number, and reads the rest', () => {
    const read = parseStations('Depth Inc Azi\n100 1 90\n200 ninety 90\n300\n400 1 90 5 6\n500 2 91')
    expect(read.stations).toMatchObject([st(100, 1, 90), st(500, 2, 91)])
    expect(read.problems).toEqual([
      { line: 3, text: 'Line 3: "ninety" is not a number.' },
      { line: 4, text: 'Line 4: one column; expected measured depth, inclination and azimuth.' },
      { line: 5, text: 'Line 5: 5 columns; expected measured depth, inclination and azimuth.' },
    ])
    expect(read.linesRead).toBe(5)
  })

  it('treats a first line of words as a heading only when it is the first', () => {
    expect(parseStations('a b c\n1 2 3\nx y z').problems.map((x) => x.line)).toEqual([3])
    expect(parseStations('').stations).toMatchObject([])
    expect(parseStations('MD Inc Az').stations).toMatchObject([])
  })

  it('reads five hundred rows', () => {
    const text = Array.from({ length: 500 }, (_, i) => `${(i * 30).toLocaleString('en-US')}\t${(i % 90).toFixed(2)}\t${(i % 360).toFixed(1)}`).join('\n')
    const read = parseStations(text)
    expect(read.problems).toEqual([])
    expect(read.stations).toHaveLength(500)
    expect(read.stations[499]).toMatchObject({ measuredDepth: 14970, inclination: 49, azimuth: 139 })
  })
})

describe('checkStations', () => {
  const lines = (...rows: ReturnType<typeof st>[]) => rows.map((x, i) => ({ ...x, line: i + 1 }))

  it('passes a sound list, with 360 and a vertical station without azimuth', () => {
    expect(checkStations(lines(st(0, 0), st(100, 5, 360), st(200, 180, 0)), surveyTypes.mwd)).toEqual([])
  })

  it('names two stations at one depth by their lines', () => {
    expect(checkStations(lines(st(100, 1, 0), st(200, 1, 0), st(100, 2, 0)), surveyTypes.gyro)).toEqual([
      { line: 3, text: 'Line 3: 100.00 ft is already in the list (line 1).' },
    ])
  })

  it('names values out of range', () => {
    expect(checkStations(lines(st(-5, 1, 0), st(70000, 1, 0), st(100, 181, 0), st(200, -1, 0), st(300, 5, 360.5), st(400, 5, -2)), surveyTypes.mwd).map((x) => x.text)).toEqual([
      'Line 1: measured depth must be between 0 and 60,000 ft.',
      'Line 2: measured depth must be between 0 and 60,000 ft.',
      'Line 3: inclination must be between 0 and 180 degrees.',
      'Line 4: inclination must be between 0 and 180 degrees.',
      'Line 5: azimuth must be between 0 and 360 degrees.',
      'Line 6: azimuth must be between 0 and 360 degrees.',
    ])
  })

  it('wants an azimuth off vertical unless the survey is inclination only, and none when it is', () => {
    expect(checkStations(lines(st(0, 0), st(100, 5)), surveyTypes.mwd)).toEqual([
      { line: 2, text: 'Line 2: needs an azimuth, since the hole is off vertical there.' },
    ])
    expect(checkStations(lines(st(0, 0), st(100, 5)), surveyTypes.inclinationOnly)).toEqual([])
    expect(checkStations(lines(st(100, 5, 90)), surveyTypes.inclinationOnly)).toEqual([
      { line: 1, text: 'Line 1: an inclination-only survey has no azimuths.' },
    ])
  })
})
