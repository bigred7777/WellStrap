import { useQuery } from '@tanstack/react-query'
import { apiFetch } from '@/lib/api/client'
import { downholeKey } from '../api'
import { useDetailMutation, type WellDetail } from '../detail/api'
import type { Station, SurveyType } from './parseStations'

/*
 * As listed by the site's Swagger page:
 *   GET    /api/app/well-detail/{id}/survey/{surveyId}
 *   POST   /api/app/well-detail/{id}/survey
 *   PUT    /api/app/well-detail/{id}/survey/{surveyId}
 *   DELETE /api/app/well-detail/{id}/survey/{surveyId}
 *   POST   /api/app/well-detail/{id}/save-survey-stations/{surveyId}
 *   POST   /api/app/well-detail/{id}/make-survey-definitive/{surveyId}
 */
const base = (wellId: string) => `/api/app/well-detail/${wellId}`

/** Which north a survey's azimuths are measured from, as the server numbers them. A label only. */
export const azimuthReferences = { unknown: 0, trueNorth: 1, gridNorth: 2, magneticNorth: 3 } as const

export interface SurveyFields {
  wellboreId: string
  surveyDate: string
  type: SurveyType
  company: string | null
  azimuthReference: number
  verticalSectionAzimuth: number | null
  comments: string | null
}

export interface Survey extends SurveyFields {
  id: string
  /** The wellbore's path is its definitive survey's. */
  isDefinitive: boolean
  stationCount: number
  deepestStation: number | null
}

/** A point on a path. Positions are null for a survey that measured no direction. */
export interface PathPoint {
  measuredDepth: number
  tvd: number
  north: number | null
  east: number | null
  verticalSection: number | null
  inclination: number
  /** Below the last station, on its direction held straight. */
  isProjected: boolean
}

export interface PathSummary {
  deepestStation: number
  tvdThere: number
  greatestInclination: number
  greatestInclinationDepth: number
  greatestDogleg: number | null
  greatestDoglegDepth: number | null
  kicksOffAbout: number | null
  landsAbout: number | null
  lateralLength: number | null
}

/** A wellbore's path from its definitive survey: points from the wellhead to total depth. */
export interface WellPath {
  surveyId: string
  hasPositions: boolean
  fromInclinationOnly: boolean
  verticalSectionAzimuth: number
  lastStationDepth: number
  /** A sidetrack that could not be placed on its parent. */
  tiedInAtSurface: boolean
  summary: PathSummary
  points: PathPoint[]
}

export interface PathStation {
  measuredDepth: number
  inclination: number
  azimuth: number | null
  courseLength: number
  tvd: number
  north: number | null
  east: number | null
  verticalSection: number | null
  closureDistance: number | null
  closureDirection: number | null
  doglegSeverity: number | null
}

export interface SurveyDetail {
  survey: Survey
  verticalSectionAzimuth: number
  verticalSectionAzimuthWasGiven: boolean
  hasPositions: boolean
  tiedInAtSurface: boolean
  summary: PathSummary | null
  stations: PathStation[]
  points: PathPoint[]
  /** The wellbore's plan, on this survey's section. */
  planPoints: PathPoint[] | null
  /** A sidetrack's parent, on this survey's section. */
  parentPoints: PathPoint[] | null
}

/** One survey with everything worked out for it. Read again whenever the well's records change. */
export function useSurvey(wellId: string, surveyId: string | null) {
  return useQuery({
    queryKey: [...downholeKey(wellId), 'survey', surveyId],
    enabled: surveyId !== null,
    queryFn: () => apiFetch<SurveyDetail>(`${base(wellId)}/survey/${surveyId}`),
  })
}

export function useAddSurvey(wellId: string) {
  return useDetailMutation(wellId, (input: SurveyFields & { isDefinitive: boolean }) =>
    apiFetch<WellDetail>(`${base(wellId)}/survey`, { method: 'POST', body: input }),
  )
}

export function useUpdateSurvey(wellId: string, surveyId: string) {
  return useDetailMutation(wellId, (input: SurveyFields) => apiFetch<WellDetail>(`${base(wellId)}/survey/${surveyId}`, { method: 'PUT', body: input }))
}

/** Replaces the survey's stations with the list given. */
export function useSaveStations(wellId: string, surveyId: string) {
  return useDetailMutation(wellId, (stations: Station[]) =>
    apiFetch<WellDetail>(`${base(wellId)}/save-survey-stations/${surveyId}`, { method: 'POST', body: { stations } }),
  )
}

export function useMakeDefinitive(wellId: string) {
  return useDetailMutation(wellId, (surveyId: string) => apiFetch<WellDetail>(`${base(wellId)}/make-survey-definitive/${surveyId}`, { method: 'POST' }))
}

export function useDeleteSurvey(wellId: string) {
  return useDetailMutation(wellId, (surveyId: string) => apiFetch<WellDetail>(`${base(wellId)}/survey/${surveyId}`, { method: 'DELETE' }))
}
