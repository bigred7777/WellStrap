import { describe, expect, it } from 'vitest'
import { readStrapRows, writeStrapRows } from './strapRows'

describe('strap table rows', () => {
  it('reads rows parted by tabs, commas or spaces, with heights in feet-inches or inches', () => {
    const rows = readStrapRows(`1-0\t19.80\t1.65\n48, 79.6, 1.66\n8' 0"\t159.90\t1.67\n\n  12-0   240.30   1.68  \n192\t1,320.60\t1.67`)
    expect(rows.map((x) => x.problem)).toEqual([null, null, null, null, null])
    expect(rows.map((x) => x.row)).toEqual([
      { height: 12, barrels: 19.8, barrelsPerInch: 1.65 },
      { height: 48, barrels: 79.6, barrelsPerInch: 1.66 },
      { height: 96, barrels: 159.9, barrelsPerInch: 1.67 },
      { height: 144, barrels: 240.3, barrelsPerInch: 1.68 },
      { height: 192, barrels: 1320.6, barrelsPerInch: 1.67 },
    ])
  })

  it('takes a bare number as inches, unlike a gauge cell', () => {
    expect(readStrapRows('12\t20\t1.67')[0].row?.height).toBe(12)
    expect(readStrapRows('24.5\t40\t1.67')[0].row?.height).toBe(24.5)
  })

  it('says which row is out of order, counting only rows that are not blank', () => {
    const rows = readStrapRows('1-0\t19.80\t1.65\n\n8-0\t159.90\t1.67\n6-0\t119.70\t1.67\n12-0\t240.30\t1.68\n12-0\t240.30\t1.68')
    expect(rows.map((x) => x.problem)).toEqual([
      null,
      null,
      'Row 3 is not higher than the row before it. Heights must go up from row to row.',
      null,
      'Row 5 is not higher than the row before it. Heights must go up from row to row.',
    ])
    expect(rows[2].row?.height).toBe(72)
  })

  it('says what is wrong with a row it cannot use', () => {
    const problems = readStrapRows('1-0\t19.80\n12.1\t20\t1.67\n2-0\tabc\t1.67\n3-0\t60\t0\n4-0\t80\t-1').map((x) => x.problem)
    expect(problems[0]).toBe('Row 1 needs three columns: height, barrels, barrels per inch.')
    expect(problems[1]).toBe('Row 2: "12.1" is not a height to the quarter inch, up to 50 feet.')
    expect(problems[2]).toBe('Row 3: barrels and barrels per inch must be numbers.')
    expect(problems[3]).toBe('Row 4: barrels per inch must be above zero.')
    expect(problems[4]).toBe('Row 5: barrels and barrels per inch must be numbers.')
  })

  it('gives nothing for nothing', () => {
    expect(readStrapRows('  \n\n')).toEqual([])
  })

  it('writes rows so that reading them back gives the same rows', () => {
    const rows = [
      { height: 12, barrels: 19.8, barrelsPerInch: 1.65 },
      { height: 150.25, barrels: 1250.5, barrelsPerInch: 1.675 },
    ]
    expect(writeStrapRows(rows)).toBe('1-0\t19.80\t1.65\n12-6.25\t1250.50\t1.675')
    expect(readStrapRows(writeStrapRows(rows)).map((x) => x.row)).toEqual(rows)
  })
})
