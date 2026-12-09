import { useParams } from '@tanstack/react-router'
import { useState } from 'react'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { ConfirmDialog } from '@/components/ui/confirm-dialog'
import { ErrorMessage } from '@/components/ui/error-message'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { usePermission } from '@/lib/permissions'
import { useWell } from '../api'
import { useWellDetail, type WellboreDetail } from '../detail/api'
import { ownerTitle } from '../detail/format'
import { Section, TabState } from '../detail/Section'
import { formatDate } from '../format'
import { useDeleteSurvey, useMakeDefinitive, useSurvey, type Survey, type SurveyDetail } from './api'
import { azimuthReferenceLabels, fixed, surveyTitle, surveyTypeLabels } from './labels'
import { surveyTypes } from './parseStations'
import { PathPlot } from './PathPlot'
import { StationsDialog } from './StationsDialog'
import { SurveyDialog } from './SurveyDialog'

type Open =
  | { kind: 'add'; wellboreId: string }
  | { kind: 'header'; survey: Survey }
  | { kind: 'stations'; survey: Survey }
  | { kind: 'delete'; survey: Survey }

/** A well's directional surveys by wellbore, and the one chosen worked out: its summary, its path drawn, and its stations. */
export function SurveysTab() {
  const { wellId } = useParams({ strict: false }) as { wellId: string }
  const canEdit = usePermission('WellStrap.Wells.Edit')
  const canDelete = usePermission('WellStrap.Wells.Delete')
  const [open, setOpen] = useState<Open | null>(null)
  const [picked, setPicked] = useState<string | null>(null)
  const close = () => setOpen(null)
  const query = useWellDetail(wellId)
  const makeDefinitive = useMakeDefinitive(wellId)
  const remove = useDeleteSurvey(wellId)

  const wellbores = query.data?.wellbores ?? []
  const all = wellbores.flatMap((x) => x.surveys ?? [])
  // What is shown: the one picked while it still exists, else the first definitive survey, else the newest.
  const chosen = all.find((x) => x.id === picked) ?? all.find((x) => x.isDefinitive) ?? all[0] ?? null
  const detail = useSurvey(wellId, chosen?.id ?? null)

  if (!query.data) {
    return <TabState isPending={query.isPending} error={query.error} />
  }

  const titles = wellbores.map((x) => ({ id: x.id, title: ownerTitle('Wellbore', x.number, x.name) }))
  const chosenBore = wellbores.find((x) => x.id === chosen?.wellboreId)

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <p className="text-sm text-slate-600">
          {all.length === 0
            ? 'No directional surveys are recorded for this well yet.'
            : "Each wellbore's surveys, newest first. The definitive survey is the wellbore's path."}
        </p>
        {canEdit && wellbores.length > 0 && (
          <Button size="sm" onClick={() => setOpen({ kind: 'add', wellboreId: wellbores[0].id })}>
            Add a survey
          </Button>
        )}
      </div>
      <ErrorMessage error={makeDefinitive.error} />

      {wellbores.map((wellbore) => {
        const surveys = wellbore.surveys ?? []
        return (
          <Section key={wellbore.id} title={ownerTitle('Wellbore', wellbore.number, wellbore.name)}>
            {surveys.length === 0 ? (
              <p className="text-sm text-slate-600">None recorded.</p>
            ) : (
              <Table aria-label={`Surveys of wellbore ${wellbore.number}`}>
                <TableHeader>
                  <TableRow>
                    <TableHead>Date</TableHead>
                    <TableHead>Type</TableHead>
                    <TableHead>Company</TableHead>
                    <TableHead className="text-right">Stations</TableHead>
                    <TableHead className="text-right">Deepest (ft MD)</TableHead>
                    <TableHead />
                    {(canEdit || canDelete) && <TableHead className="text-right">Actions</TableHead>}
                  </TableRow>
                </TableHeader>
                <TableBody>
                  {surveys.map((survey) => (
                    <TableRow key={survey.id} className={survey.id === chosen?.id ? 'bg-slate-100' : undefined}>
                      <TableCell className="font-medium whitespace-nowrap">
                        {survey.id === chosen?.id ? (
                          formatDate(survey.surveyDate)
                        ) : (
                          <button
                            type="button"
                            aria-label={`Show the ${surveyTypeLabels[survey.type]} survey of ${formatDate(survey.surveyDate)}`}
                            onClick={() => setPicked(survey.id)}
                            className="text-brand-700 underline-offset-2 hover:underline"
                          >
                            {formatDate(survey.surveyDate)}
                          </button>
                        )}
                      </TableCell>
                      <TableCell>{surveyTypeLabels[survey.type]}</TableCell>
                      <TableCell>{survey.company ?? ''}</TableCell>
                      <TableCell className="text-right tabular-nums">{survey.stationCount}</TableCell>
                      <TableCell className="text-right tabular-nums">{fixed(survey.deepestStation)}</TableCell>
                      <TableCell>
                        {survey.isDefinitive ? (
                          <Badge variant="success">Definitive</Badge>
                        ) : survey.type === surveyTypes.plan ? (
                          <span className="text-slate-500">drawn dashed</span>
                        ) : null}
                      </TableCell>
                      {(canEdit || canDelete) && (
                        <TableCell className="space-x-2 text-right whitespace-nowrap">
                          {canEdit && !survey.isDefinitive && survey.type !== surveyTypes.plan && (
                            <Button variant="outline" size="sm" disabled={makeDefinitive.isPending} onClick={() => makeDefinitive.mutate(survey.id)}>
                              Make definitive
                            </Button>
                          )}
                          {canEdit && (
                            <>
                              <Button variant="outline" size="sm" onClick={() => setOpen({ kind: 'header', survey })}>
                                Header
                              </Button>
                              <Button variant="outline" size="sm" onClick={() => setOpen({ kind: 'stations', survey })}>
                                Stations
                              </Button>
                            </>
                          )}
                          {canDelete && (
                            <Button variant="outline" size="sm" onClick={() => setOpen({ kind: 'delete', survey })}>
                              Delete
                            </Button>
                          )}
                        </TableCell>
                      )}
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            )}
          </Section>
        )
      })}

      {chosen && (
        <Section title={surveyTitle(chosen)}>
          {detail.data && detail.data.survey.id === chosen.id ? (
            <Worked wellId={wellId} detail={detail.data} wellbore={chosenBore} />
          ) : (
            <TabState isPending={detail.isPending} error={detail.error} />
          )}
        </Section>
      )}

      {open?.kind === 'add' && (
        <SurveyDialog
          wellId={wellId}
          wellbores={titles}
          wellboreId={open.wellboreId}
          existingIds={all.map((x) => x.id)}
          onAdded={(survey) => {
            setPicked(survey.id)
            setOpen({ kind: 'stations', survey })
          }}
          onClose={close}
        />
      )}
      {open?.kind === 'header' && (
        <SurveyDialog wellId={wellId} wellbores={titles} wellboreId={open.survey.wellboreId} existingIds={[]} survey={open.survey} onAdded={close} onClose={close} />
      )}
      {open?.kind === 'stations' && <StationsDialog wellId={wellId} survey={open.survey} onClose={close} />}
      {open?.kind === 'delete' && (
        <ConfirmDialog
          title="Delete this survey?"
          description={`The ${surveyTypeLabels[open.survey.type]} survey of ${formatDate(open.survey.surveyDate)} and its ${open.survey.stationCount} ${
            open.survey.stationCount === 1 ? 'station' : 'stations'
          } will be deleted.${open.survey.isDefinitive ? ' It is the definitive survey: the wellbore will have no path until another is made definitive.' : ''}`}
          confirmLabel="Delete"
          error={remove.error}
          busy={remove.isPending}
          onConfirm={() => remove.mutate(open.survey.id, { onSuccess: close })}
          onClose={() => {
            remove.reset()
            close()
          }}
        />
      )}
    </div>
  )
}

/** One survey worked out: what it comes to in a few figures, its path drawn from the side and from above, and every station. */
function Worked({ wellId, detail, wellbore }: { wellId: string; detail: SurveyDetail; wellbore: WellboreDetail | undefined }) {
  // The kick-off point and end of curve that were entered by hand, to set beside the survey's own.
  const entered = useWell(wellId).data?.wellbores.find((x) => x.id === detail.survey.wellboreId)
  const { survey, summary, stations } = detail

  if (!summary || stations.length === 0) {
    return <p className="text-sm text-slate-600">This survey has no stations yet.</p>
  }

  const totalDepth = wellbore?.totalDepth ?? null
  const beyond = totalDepth !== null && totalDepth > summary.deepestStation ? totalDepth - summary.deepestStation : 0
  const facts: [string, string, string?][] = [
    ['Deepest station', `${fixed(summary.deepestStation)} ft MD`],
    ['TVD there', `${fixed(summary.tvdThere)} ft`],
    ['Greatest inclination', `${fixed(summary.greatestInclination)}° at ${fixed(summary.greatestInclinationDepth)} ft`],
  ]
  if (summary.greatestDogleg !== null) {
    facts.push(['Greatest dogleg', `${fixed(summary.greatestDogleg)}°/100 ft at ${fixed(summary.greatestDoglegDepth)} ft`])
  }

  const beside = (value: number | null | undefined) => (value === null || value === undefined ? undefined : `entered: ${fixed(value)} ft`)
  if (summary.kicksOffAbout !== null) {
    facts.push(['Kicks off about', `${fixed(summary.kicksOffAbout)} ft`, beside(entered?.kickOffPoint)])
  }

  if (summary.landsAbout !== null) {
    facts.push(['Lands about', `${fixed(summary.landsAbout)} ft`, beside(entered?.endOfCurve)])
    facts.push(['Lateral length', `${fixed(summary.lateralLength)} ft`])
  }

  if (detail.hasPositions) {
    facts.push([
      'Vertical section azimuth',
      `${fixed(detail.verticalSectionAzimuth)}°${detail.verticalSectionAzimuthWasGiven ? '' : ' (calculated)'} · ${azimuthReferenceLabels[survey.azimuthReference]}`,
    ])
  }

  const last = stations[stations.length - 1]
  const words = `Deepest station ${fixed(summary.deepestStation)} ft measured depth, ${fixed(summary.tvdThere)} ft true vertical depth`
  const column = 'text-right tabular-nums'
  const worked = `${column} bg-slate-50`

  return (
    <div className="space-y-5">
      <ul aria-label="Summary" className="grid grid-cols-2 gap-x-6 gap-y-3 text-sm md:grid-cols-4">
        {facts.map(([name, value, aside]) => (
          <li key={name}>
            <span className="block text-xs font-semibold tracking-wide text-slate-500 uppercase">{name}</span>
            <span>{value}</span>
            {aside && <span className="block text-xs text-slate-500">{aside}</span>}
          </li>
        ))}
      </ul>
      {detail.tiedInAtSurface && (
        <p className="text-sm font-medium text-amber-700">
          This sidetrack could not be placed on its parent, so its path is worked out from the wellhead. It needs a kick-off point, and its parent
          a definitive survey with azimuths.
        </p>
      )}
      {beyond > 0 && (
        <p className="text-sm text-slate-600">
          Total depth is {fixed(totalDepth)} ft, {fixed(beyond)} ft beyond the last station. Positions below {fixed(summary.deepestStation)} ft are
          projected along the last direction and marked.
        </p>
      )}

      {detail.hasPositions ? (
        <div className="grid gap-4 lg:grid-cols-2">
          <figure className="rounded-lg border border-slate-200 p-3">
            <figcaption className="mb-1 text-sm font-semibold">Section view</figcaption>
            <PathPlot
              kind="section"
              points={detail.points}
              planPoints={detail.planPoints}
              parentPoints={detail.parentPoints}
              label={`Section view. ${words}, ${fixed(last.verticalSection)} ft along the section.`}
            />
          </figure>
          <figure className="rounded-lg border border-slate-200 p-3">
            <figcaption className="mb-1 text-sm font-semibold">Plan view</figcaption>
            <PathPlot
              kind="plan"
              points={detail.points}
              planPoints={detail.planPoints}
              parentPoints={detail.parentPoints}
              label={`Plan view. The last station is ${fixed(last.north)} ft north and ${fixed(last.east)} ft east of the wellhead.`}
            />
          </figure>
          <p className="text-xs text-slate-500 lg:col-span-2">
            Solid: this survey. {detail.planPoints && 'Dashed: the plan. '}
            {detail.parentPoints && 'Grey: the wellbore it was sidetracked from. '}
            Depth and distance are to the same scale; north is up in the plan view.
          </p>
        </div>
      ) : (
        <p className="text-sm text-slate-600">
          This survey measured no direction, so there is no map of the hole to draw. Its true vertical depths are worked out from inclination
          alone, as for a hole that does not turn.
        </p>
      )}

      <div className="max-h-[32rem] overflow-auto">
        <Table aria-label="Stations">
          <TableHeader>
            <TableRow>
              <TableHead className="text-right">MD (ft)</TableHead>
              <TableHead className="text-right">Incl (°)</TableHead>
              {detail.hasPositions && <TableHead className="text-right">Azim (°)</TableHead>}
              <TableHead className="text-right">Course (ft)</TableHead>
              <TableHead className="text-right">TVD (ft)</TableHead>
              {detail.hasPositions && (
                <>
                  <TableHead className="text-right">North (ft)</TableHead>
                  <TableHead className="text-right">East (ft)</TableHead>
                  <TableHead className="text-right">V. section (ft)</TableHead>
                  <TableHead className="text-right">Dogleg (°/100 ft)</TableHead>
                </>
              )}
            </TableRow>
          </TableHeader>
          <TableBody>
            {stations.map((x) => (
              <TableRow key={x.measuredDepth}>
                <TableCell className={column}>{fixed(x.measuredDepth)}</TableCell>
                <TableCell className={column}>{fixed(x.inclination)}</TableCell>
                {detail.hasPositions && <TableCell className={column}>{x.azimuth === null ? '' : fixed(x.azimuth)}</TableCell>}
                <TableCell className={worked}>{fixed(x.courseLength)}</TableCell>
                <TableCell className={worked}>{fixed(x.tvd)}</TableCell>
                {detail.hasPositions && (
                  <>
                    <TableCell className={worked}>{fixed(x.north)}</TableCell>
                    <TableCell className={worked}>{fixed(x.east)}</TableCell>
                    <TableCell className={worked}>{fixed(x.verticalSection)}</TableCell>
                    <TableCell className={worked}>{fixed(x.doglegSeverity)}</TableCell>
                  </>
                )}
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </div>
      <p className="text-xs text-slate-500">
        The shaded columns are worked out by minimum curvature each time the survey is read. Nothing calculated is stored.
      </p>
    </div>
  )
}
