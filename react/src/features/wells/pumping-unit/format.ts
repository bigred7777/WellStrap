import type { PumpingUnit } from './api'

/** The twelve parts an inspection grades, in the order they are stored. */
export const partNames = [
  'Brake', 'Base and tie-downs', 'Structure and bolts', 'Alignment and level', 'Bridle and polished rod', 'Saddle bearing', 'Tail bearing', 'Wrist pins',
  'Gearbox seals', 'Gearbox oil', 'Belts and sheaves', 'Guards and ladder',
] as const

export const gradeLabels: Record<number, string> = { 0: 'Not checked', 1: 'Good', 2: 'Fair', 3: 'Poor' }
export const rotationLabels: Record<number, string> = { 1: 'Clockwise', 2: 'Counter-clockwise' }
export const counterbalanceLabels: Record<number, string> = { 1: 'Crank', 2: 'Beam', 3: 'Air' }
export const motorKindLabels: Record<number, string> = { 1: 'Electric', 2: 'Gas engine' }
export const runningLabels: Record<number, string> = { 1: 'Hand', 2: 'Off', 3: 'Auto' }
export const weightPositions = ['Lead, left', 'Lead, right', 'Lag, left', 'Lag, right'] as const

const figure = new Intl.NumberFormat('en-US', { maximumFractionDigits: 3 })
/** A figure as typed, with thousands separated: 1,170 and 28.9. Empty when there is none. */
export const fig = (value: number | null | undefined) => (value === null || value === undefined ? '' : figure.format(value))

/**
 * Peak torque, structure rating and maximum stroke as a nameplate designation gives them
 * (C-228D-213-86 is 228, 213 and 86), or nothing when it is not written the usual way.
 * The server reads a designation the same way.
 */
export function ratings(designation: string): { torque: number; structure: number; stroke: number } | null {
  const match = /^[A-Za-z]+-(\d{1,4})[A-Za-z]?-(\d{1,4})-(\d{1,3})$/.exec(designation.trim())
  if (!match) {
    return null
  }

  const [torque, structure, stroke] = [Number(match[1]), Number(match[2]), Number(match[3])]
  return torque > 0 && structure > 0 && stroke > 0 ? { torque, structure, stroke } : null
}

/** Strokes per minute the motor's speed gives through the two sheaves and the gearbox; nothing unless all four are known. */
export function expectedSpm(motorRpm: number | null, motorSheave: number | null, unitSheave: number | null, gearRatio: number | null): number | null {
  if (!motorRpm || !motorSheave || !unitSheave || !gearRatio || motorRpm < 0 || motorSheave < 0 || unitSheave < 0 || gearRatio < 0) {
    return null
  }

  return Math.round(((motorRpm * motorSheave) / (unitSheave * gearRatio)) * 10) / 10
}

/** Stroke lengths as typed, apart by commas or spaces: ascending, without repeats, leaving out what is not a number. */
export function parseStrokes(text: string): number[] {
  const numbers = text.split(/[\s,;]+/).filter((x) => x !== '').map(Number).filter((x) => Number.isFinite(x) && x > 0)
  return [...new Set(numbers)].sort((a, b) => a - b)
}

/** "54, 64, 74 and 86". */
export function listOf(values: number[]): string {
  const words = values.map(fig)
  return words.length <= 1 ? words.join('') : `${words.slice(0, -1).join(', ')} and ${words[words.length - 1]}`
}

/** A unit by its maker and designation, or "Unit" when neither was typed. */
export const unitName = (unit: Pick<PumpingUnit, 'maker' | 'designation'>) => [unit.maker, unit.designation].filter(Boolean).join(' ') || 'Unit'

/** "Ridgeline gas engine 60 hp". */
export const motorName = (unit: Pick<PumpingUnit, 'motorMaker' | 'motorKind' | 'horsepower'>) =>
  [unit.motorMaker, unit.motorKind === 2 ? 'gas engine' : null, unit.horsepower === null ? null : `${fig(unit.horsepower)} hp`].filter(Boolean).join(' ')
