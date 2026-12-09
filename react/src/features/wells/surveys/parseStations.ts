/** The kinds of survey, as the server numbers them. */
export const surveyTypes = { mwd: 1, gyro: 2, inclinationOnly: 3, plan: 4, other: 5 } as const

export type SurveyType = (typeof surveyTypes)[keyof typeof surveyTypes]

export interface Station {
  measuredDepth: number
  inclination: number
  azimuth: number | null
}

/** A station read from pasted text, with the line it came from so that a problem can point at it. */
export interface ReadStation extends Station {
  line: number
}

export interface Problem {
  line?: number
  text: string
}

export interface ParsedStations {
  stations: ReadStation[]
  problems: Problem[]
  /** Lines that held something other than the heading. */
  linesRead: number
}

const maxDepth = 60000
const thousands = /^-?\d{1,3}(,\d{3})+(\.\d+)?$/
const plainNumber = /^-?(\d+\.?\d*|\.\d+)$/

/**
 * Splits a pasted line into its columns. Tabs win, as a spreadsheet copies them; then semicolons; then
 * spaces, where a comma inside a column is a thousands separator; and commas last.
 */
function columns(line: string): { cells: string[]; commaSeparated: boolean } {
  if (line.includes('\t')) {
    return { cells: line.split('\t'), commaSeparated: false }
  }

  if (line.includes(';')) {
    return { cells: line.split(';'), commaSeparated: false }
  }

  const spaced = line.trim().split(/\s+/)
  if (!line.includes(',') || (spaced.length >= 2 && spaced.every((x) => !x.includes(',') || thousands.test(x)))) {
    return { cells: spaced, commaSeparated: false }
  }

  return { cells: line.split(','), commaSeparated: true }
}

function toNumber(cell: string, commaSeparated: boolean): number | null {
  const text = commaSeparated ? cell : cell.replace(/,/g, '')
  return plainNumber.test(text) ? Number(text) : null
}

/**
 * Reads stations from text pasted out of a spreadsheet or a survey report: measured depth, inclination
 * and, where there is one, azimuth. A first line with no numbers in it is a heading; blank lines are
 * passed over. Every other line is either read or reported with its number.
 */
export function parseStations(text: string): ParsedStations {
  const stations: ReadStation[] = []
  const problems: Problem[] = []
  let linesRead = 0
  let first = true

  text.split(/\r\n|\r|\n/).forEach((raw, index) => {
    const line = index + 1
    if (raw.trim() === '') {
      return
    }

    const { cells: untrimmed, commaSeparated } = columns(raw)
    const cells = untrimmed.map((x) => x.trim())
    // A trailing separator leaves one empty column behind; it is not a fourth column.
    while (cells.length > 3 && cells[cells.length - 1] === '') {
      cells.pop()
    }

    const wasFirst = first
    first = false
    if (wasFirst && cells.every((x) => x === '' || toNumber(x, commaSeparated) === null)) {
      return
    }

    linesRead++
    if (cells.length < 2 || cells.length > 3) {
      const count = cells.length === 1 ? 'one column' : `${cells.length} columns`
      problems.push({ line, text: `Line ${line}: ${count}; expected measured depth, inclination and azimuth.` })
      return
    }

    const values = cells.map((x) => toNumber(x, commaSeparated))
    const bad = cells.findIndex((x, i) => values[i] === null && !(i === 2 && x === ''))
    if (bad >= 0) {
      problems.push({ line, text: `Line ${line}: "${cells[bad]}" is not a number.` })
      return
    }

    stations.push({ line, measuredDepth: values[0]!, inclination: values[1]!, azimuth: cells.length === 3 ? values[2] : null })
  })

  return { stations, problems, linesRead }
}

/**
 * The rules a survey's stations must keep, checked before anything is sent so that each failure can
 * be pointed at. The server checks them again.
 */
export function checkStations(stations: (Station & { line?: number })[], type: SurveyType): Problem[] {
  const problems: Problem[] = []
  const seen = new Map<number, number>()
  stations.forEach((station, index) => {
    const line = station.line ?? index + 1
    const say = (text: string) => problems.push({ line, text: `Line ${line}: ${text}` })
    if (!(station.measuredDepth >= 0 && station.measuredDepth <= maxDepth)) {
      say('measured depth must be between 0 and 60,000 ft.')
    } else if (seen.has(station.measuredDepth)) {
      say(`${station.measuredDepth.toFixed(2)} ft is already in the list (line ${seen.get(station.measuredDepth)}).`)
    } else {
      seen.set(station.measuredDepth, line)
    }

    if (!(station.inclination >= 0 && station.inclination <= 180)) {
      say('inclination must be between 0 and 180 degrees.')
    }

    if (station.azimuth !== null && !(station.azimuth >= 0 && station.azimuth <= 360)) {
      say('azimuth must be between 0 and 360 degrees.')
    } else if (type === surveyTypes.inclinationOnly && station.azimuth !== null) {
      say('an inclination-only survey has no azimuths.')
    } else if (type !== surveyTypes.inclinationOnly && station.azimuth === null && station.inclination !== 0) {
      say('needs an azimuth, since the hole is off vertical there.')
    }
  })

  return problems
}
