import { ApiError } from './client'

/**
 * The form field a server refusal is about, so its message can be shown beside that field.
 * The message itself comes from the server, already written for the user.
 */
const fieldByCode: Record<string, string> = {
  'WellStrap:Lists:DuplicateName': 'name',
  'WellStrap:Lists:DuplicateCode': 'code',
  'WellStrap:Operators:DuplicateName': 'name',
  'WellStrap:Leases:DuplicateName': 'name',
  'WellStrap:Batteries:DuplicateName': 'name',
  'WellStrap:Wells:InvalidApiNumber': 'apiNumber',
  'WellStrap:Wells:DuplicateApiNumber': 'apiNumber',
  'WellStrap:Wells:DuplicateWellNumber': 'wellNumber',
  'WellStrap:Wells:InvalidState': 'state',
  'WellStrap:Wells:CoordinatesIncomplete': 'latitude',
  'WellStrap:Wells:CoordinatesOutOfRange': 'latitude',
  'WellStrap:Wells:PlugBackBelowTotalDepth': 'plugBackDepth',
  'WellStrap:Completions:DuplicateEffectiveDate': 'effectiveDate',
  'WellStrap:Completions:FutureEffectiveDate': 'effectiveDate',
  'WellStrap:Completions:InterestOutOfRange': 'workingInterest',
}

export function errorField(error: unknown): string | undefined {
  return error instanceof ApiError && error.code ? fieldByCode[error.code] : undefined
}

export function errorText(error: unknown): string {
  return error instanceof Error ? error.message : 'Something went wrong.'
}
