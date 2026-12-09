/*
 * Tank heights. They are stored in inches to the quarter inch and typed the way a gauger says them:
 * feet and inches. Everything here works in whole quarters so no fraction is lost to rounding.
 */

export const maxHeight = 600

/** True for a height on the quarter inch between empty and 50 feet. */
export function isValidHeight(inches: number): boolean {
  return Number.isFinite(inches) && inches >= 0 && inches <= maxHeight && Number.isInteger(inches * 4)
}

function part(token: string): number | null {
  const fraction = /^(\d+)\/(\d+)$/.exec(token)
  if (fraction) {
    const bottom = Number(fraction[2])
    return bottom === 0 ? null : Number(fraction[1]) / bottom
  }

  return /^\d+(\.\d+)?$|^\.\d+$/.test(token) ? Number(token) : null
}

/**
 * Reads a height as typed and gives inches, or null when it cannot be read or is not a quarter inch
 * between 0 and 50 feet.
 *
 *   12 6.5    12-6.5    12'6 1/2"    12' 6.5"   all 150.5 (feet, then inches)
 *   12        12'                               144 (a bare number under 50 is feet)
 *   150       84.5      30"                     inches (50 or more, or marked as inches)
 */
export function parseHeight(text: string): number | null {
  const typed = text.trim().toLowerCase()
  if (typed === '') {
    return null
  }

  const marksFeet = /'|ft/.test(typed)
  const marksInches = /"|in/.test(typed)
  const tokens = typed
    .replace(/feet|ft|inches|in/g, ' ')
    .replace(/['"]/g, ' ')
    .replace(/(\d)\s*-\s*(?=[\d.])/g, '$1 ')
    .split(/\s+/)
    .filter(Boolean)
  const parts = tokens.map(part)
  if (parts.length === 0 || parts.length > 3 || parts.some((x) => x === null)) {
    return null
  }

  const [a, b, c] = parts as number[]
  const isFraction = (index: number) => tokens[index].includes('/')
  let inches: number
  if (parts.length === 1) {
    if (isFraction(0)) {
      return null
    }

    inches = marksFeet ? a * 12 : marksInches || a >= 50 ? a : a * 12
  } else if (parts.length === 2 && isFraction(1) && marksInches && !marksFeet) {
    // 6 1/2" is six and a half inches.
    inches = a + b
  } else {
    // Feet, inches, and perhaps a fraction of an inch.
    if (isFraction(0) || (parts.length === 3 && (isFraction(1) || !isFraction(2)))) {
      return null
    }

    const inchPart = b + (c ?? 0)
    if (!Number.isInteger(a) || inchPart >= 12 || (c !== undefined && !Number.isInteger(b))) {
      return null
    }

    inches = a * 12 + inchPart
  }

  // Decimal feet such as 12.1 land between quarters by a hair; anything truly off the quarter is refused.
  const quarters = Math.round(inches * 4)
  if (Math.abs(inches * 4 - quarters) > 1e-6) {
    return null
  }

  inches = quarters / 4
  return isValidHeight(inches) ? inches : null
}

const quarterText = ['', ' 1/4', ' 1/2', ' 3/4']

/** Inches as a gauger writes them: 12' 6 1/2". */
export function formatHeight(inches: number): string {
  const quarters = Math.round(inches * 4)
  const feet = Math.floor(quarters / 48)
  const rest = quarters - feet * 48
  return `${feet}' ${Math.floor(rest / 4)}${quarterText[rest % 4]}"`
}

/** A height for a text cell: feet and inches with a space, as it is quickest to type. Blank for none. */
export function heightText(inches: number | null | undefined): string {
  if (inches === null || inches === undefined) {
    return ''
  }

  const quarters = Math.round(inches * 4)
  const feet = Math.floor(quarters / 48)
  return `${feet} ${(quarters - feet * 48) / 4}`
}
