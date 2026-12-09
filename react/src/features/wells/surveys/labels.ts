import { formatDate } from '../format'
import { azimuthReferences, type Survey } from './api'
import { surveyTypes, type SurveyType } from './parseStations'

export const surveyTypeLabels: Record<SurveyType, string> = {
  [surveyTypes.mwd]: 'MWD',
  [surveyTypes.gyro]: 'Gyro',
  [surveyTypes.inclinationOnly]: 'Inclination only',
  [surveyTypes.plan]: 'Plan',
  [surveyTypes.other]: 'Other',
}

export const azimuthReferenceLabels: Record<number, string> = {
  [azimuthReferences.trueNorth]: 'True north',
  [azimuthReferences.gridNorth]: 'Grid north',
  [azimuthReferences.magneticNorth]: 'Magnetic north',
  [azimuthReferences.unknown]: 'Not known',
}

/** What a survey is called on screen: its type and date. */
export const surveyTitle = (survey: Pick<Survey, 'type' | 'surveyDate'>) => `${surveyTypeLabels[survey.type]} · ${formatDate(survey.surveyDate)}`

const two = new Intl.NumberFormat('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 })
const whole = new Intl.NumberFormat('en-US', { maximumFractionDigits: 0 })

/** A depth, distance or angle to the hundredth, as a survey report prints them. */
export const fixed = (value: number | null | undefined) => (value === null || value === undefined ? '—' : two.format(value))

/** A depth to the foot. */
export const footed = (value: number | null | undefined) => (value === null || value === undefined ? '—' : whole.format(value))
