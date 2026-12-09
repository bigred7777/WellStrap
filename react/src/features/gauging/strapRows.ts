import { isValidHeight, parseHeight } from './heights'
import type { StrapRow } from './math'

export interface ReadStrapRow {
  /** The line's number among the lines that are not blank, from 1. */
  line: number
  row: StrapRow | null
  /** What is wrong with the line, when something is. */
  problem: string | null
}

/** A number as a spreadsheet writes it: 1,234.50 or 1234.5. */
function number(text: string): number | null {
  const plain = text.trim().replace(/,(?=\d{3}\b)/g, '')
  return /^\d+(\.\d+)?$/.test(plain) ? Number(plain) : null
}

/** In a strap table a bare number is inches; feet and inches are written 12-6 or 12' 6". */
function height(text: string): number | null {
  const typed = text.trim()
  if (/^\d+(\.\d+)?$/.test(typed)) {
    const inches = Number(typed)
    return isValidHeight(inches) ? inches : null
  }

  return parseHeight(typed)
}

/**
 * Reads strap table rows pasted from a spreadsheet or typed: one row to a line, three columns
 * (height, barrels, barrels per inch) parted by tabs, or by commas, or by spaces. Each line is
 * answered with the row it gives or with what is wrong with it.
 */
export function readStrapRows(text: string): ReadStrapRow[] {
  const result: ReadStrapRow[] = []
  let previous: number | null = null
  for (const raw of text.split(/\r?\n/)) {
    if (raw.trim() === '') {
      continue
    }

    const line = result.length + 1
    // A thousands comma inside a tab-separated value must not split it, so tabs are tried first.
    const columns = raw.includes('\t') ? raw.split('\t') : raw.includes(',') ? raw.split(',') : raw.trim().split(/\s+/)
    const cells = columns.map((x) => x.trim()).filter((x, index) => x !== '' || index < 3)
    if (cells.length !== 3) {
      result.push({ line, row: null, problem: `Row ${line} needs three columns: height, barrels, barrels per inch.` })
      continue
    }

    const [h, barrels, perInch] = [height(cells[0]), number(cells[1]), number(cells[2])]
    if (h === null) {
      result.push({ line, row: null, problem: `Row ${line}: "${cells[0]}" is not a height to the quarter inch, up to 50 feet.` })
      continue
    }

    if (barrels === null || perInch === null) {
      result.push({ line, row: null, problem: `Row ${line}: barrels and barrels per inch must be numbers.` })
      continue
    }

    const row = { height: h, barrels, barrelsPerInch: perInch }
    if (perInch <= 0) {
      result.push({ line, row, problem: `Row ${line}: barrels per inch must be above zero.` })
    } else if (previous !== null && h <= previous) {
      result.push({ line, row, problem: `Row ${line} is not higher than the row before it. Heights must go up from row to row.` })
    } else {
      result.push({ line, row, problem: null })
    }

    previous = h
  }

  return result
}

/** Rows as text that reads back to the same rows: feet-inches, barrels, barrels per inch, parted by tabs. */
export function writeStrapRows(rows: StrapRow[]): string {
  return rows
    .map((x) => {
      const quarters = Math.round(x.height * 4)
      const feet = Math.floor(quarters / 48)
      return `${feet}-${(quarters - feet * 48) / 4}\t${x.barrels.toFixed(2)}\t${x.barrelsPerInch}`
    })
    .join('\n')
}
