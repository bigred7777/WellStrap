const depthFormat = new Intl.NumberFormat('en-US', { maximumFractionDigits: 3 })

/** A depth, length or diameter as people read it: 8,398.5 or 2.441. Blank when there is none. */
export function num(value: number | null | undefined): string {
  return value === null || value === undefined ? '' : depthFormat.format(value)
}

export function feet(value: number | null | undefined): string {
  return value === null || value === undefined ? '' : `${depthFormat.format(value)} ft`
}

/** A depth range in feet: "8,320 to 8,380 ft". */
export function interval(top: number, bottom: number | null | undefined): string {
  return bottom === null || bottom === undefined ? feet(top) : `${depthFormat.format(top)} to ${depthFormat.format(bottom)} ft`
}

/** A number field's text for the form: blank for none. */
export function text(value: number | string | null | undefined): string {
  return value === null || value === undefined ? '' : String(value)
}

/** The heading of a wellbore or completion: "Wellbore 1 · Original hole". */
export function ownerTitle(word: string, number: number, name: string | null): string {
  return [`${word} ${number}`, name].filter(Boolean).join(' · ')
}
