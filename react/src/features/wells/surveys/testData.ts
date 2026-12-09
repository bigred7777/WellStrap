import type { PathPoint, Survey, SurveyDetail, WellPath } from './api'

export const survey = (id: string, overrides: Partial<Survey> = {}): Survey => ({
  id,
  wellboreId: 'wb-1',
  surveyDate: '2025-03-14',
  type: 1,
  company: 'Ridgeline Directional',
  azimuthReference: 1,
  verticalSectionAzimuth: null,
  isDefinitive: false,
  comments: null,
  stationCount: 4,
  deepestStation: 8300,
  ...overrides,
})

export const point = (measuredDepth: number, tvd: number, verticalSection: number | null = 0, overrides: Partial<PathPoint> = {}): PathPoint => ({
  measuredDepth,
  tvd,
  north: verticalSection,
  east: verticalSection === null ? null : 0,
  verticalSection,
  inclination: 0,
  isProjected: false,
  ...overrides,
})

/** Straight down to 7,400 ft, level by 8,300 ft at 7,973 ft TVD, and a lateral north to 13,400 ft; projected on to 13,520 ft. */
export const pathPoints = (): PathPoint[] => [
  point(0, 0),
  point(7400, 7400),
  point(7850, 7805.14, 167.82, { inclination: 45 }),
  point(8300, 7972.96, 572.96, { inclination: 90 }),
  point(11220, 7972.96, 3492.96, { inclination: 90 }),
  point(13400, 7972.96, 5672.96, { inclination: 90 }),
  point(13520, 7972.96, 5792.96, { inclination: 90, isProjected: true }),
]

export const summary = () => ({
  deepestStation: 13400,
  tvdThere: 7972.96,
  greatestInclination: 90,
  greatestInclinationDepth: 8300,
  greatestDogleg: 10,
  greatestDoglegDepth: 7500,
  kicksOffAbout: 7500,
  landsAbout: 8300,
  lateralLength: 5100,
})

export const wellPath = (overrides: Partial<WellPath> = {}): WellPath => ({
  surveyId: 'sv-1',
  hasPositions: true,
  fromInclinationOnly: false,
  verticalSectionAzimuth: 0,
  lastStationDepth: 13400,
  tiedInAtSurface: false,
  summary: summary(),
  points: pathPoints(),
  ...overrides,
})

const station = (measuredDepth: number, inclination: number, azimuth: number | null, tvd: number, north: number | null, dogleg: number | null) => ({
  measuredDepth,
  inclination,
  azimuth,
  courseLength: measuredDepth === 0 ? 0 : 100,
  tvd,
  north,
  east: north === null ? null : 0,
  verticalSection: north,
  closureDistance: north,
  closureDirection: north === null ? null : 0,
  doglegSeverity: dogleg,
})

export const surveyDetail = (overrides: Partial<SurveyDetail> = {}): SurveyDetail => ({
  survey: survey('sv-1', { isDefinitive: true }),
  verticalSectionAzimuth: 0,
  verticalSectionAzimuthWasGiven: false,
  hasPositions: true,
  tiedInAtSurface: false,
  summary: summary(),
  stations: [station(0, 0, 0, 0, 0, 0), station(7400, 0, 0, 7400, 0, 0), station(7500, 10, 0, 7499.49, 8.7, 10), station(8300, 90, 355.5, 7972.96, 572.96, 10)],
  points: pathPoints(),
  planPoints: null,
  parentPoints: null,
  ...overrides,
})
