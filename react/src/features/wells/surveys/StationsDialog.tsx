import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { ErrorMessage } from '@/components/ui/error-message'
import { useSaveStations, useSurvey, type PathStation, type Survey } from './api'
import { fixed, surveyTitle } from './labels'
import { checkStations, parseStations, surveyTypes, type Problem, type Station } from './parseStations'

interface Props {
  wellId: string
  survey: Survey
  onClose: () => void
}

interface Row {
  measuredDepth: string
  inclination: string
  azimuth: string
}

/**
 * A survey's stations, entered one of two ways: pasted as a table from a spreadsheet, or typed and
 * fixed row by row on a grid. Either way the whole list is saved at once and replaces what the
 * survey had; while anything in it cannot be read or breaks a rule, nothing is saved.
 */
export function StationsDialog({ wellId, survey, onClose }: Props) {
  const current = useSurvey(wellId, survey.id)

  return (
    <Dialog open onOpenChange={(open) => !open && onClose()}>
      <DialogContent className="max-w-2xl">
        <DialogHeader>
          <DialogTitle>Stations · {surveyTitle(survey)}</DialogTitle>
          <DialogDescription>
            {survey.type === surveyTypes.inclinationOnly
              ? 'Measured depth and inclination for each station.'
              : 'Measured depth, inclination and azimuth for each station.'}
          </DialogDescription>
        </DialogHeader>
        <ErrorMessage error={current.error} />
        {current.isPending && <p role="status" className="text-sm text-slate-500">Loading…</p>}
        {current.data && <StationsForm wellId={wellId} survey={survey} stations={current.data.stations} onClose={onClose} />}
      </DialogContent>
    </Dialog>
  )
}

const plain = (value: number | null) => (value === null ? '' : String(value))
const toRow = (x: PathStation): Row => ({ measuredDepth: plain(x.measuredDepth), inclination: plain(x.inclination), azimuth: plain(x.azimuth) })
const number = /^-?(\d+\.?\d*|\.\d+)$/

/** Reads the grid's rows. A row left wholly empty is passed over. */
function readGrid(rows: Row[]): { stations: (Station & { line: number })[]; problems: Problem[] } {
  const stations: (Station & { line: number })[] = []
  const problems: Problem[] = []
  rows.forEach((row, index) => {
    const line = index + 1
    const cells = [row.measuredDepth, row.inclination, row.azimuth].map((x) => x.trim().replace(/,/g, ''))
    if (cells.every((x) => x === '')) {
      return
    }

    const bad = cells.findIndex((x, i) => !number.test(x) && !(i === 2 && x === ''))
    if (bad >= 0) {
      problems.push({ line, text: `Line ${line}: ${cells[bad] === '' ? 'needs a measured depth and an inclination.' : `"${cells[bad]}" is not a number.`}` })
      return
    }

    stations.push({ line, measuredDepth: Number(cells[0]), inclination: Number(cells[1]), azimuth: cells[2] === '' ? null : Number(cells[2]) })
  })
  return { stations, problems }
}

function StationsForm({ wellId, survey, stations: saved, onClose }: Props & { stations: PathStation[] }) {
  const [mode, setMode] = useState<'paste' | 'grid'>(saved.length > 0 ? 'grid' : 'paste')
  const [pasted, setPasted] = useState('')
  const [rows, setRows] = useState<Row[]>(saved.map(toRow))
  const save = useSaveStations(wellId, survey.id)

  const read = mode === 'paste' ? parseStations(pasted) : { ...readGrid(rows), linesRead: rows.length }
  // On the grid a problem is found by its row; in a paste, by its line.
  const word = mode === 'grid' ? 'Row' : 'Line'
  const problems = [...read.problems, ...checkStations(read.stations, survey.type)]
    .sort((a, b) => (a.line ?? 0) - (b.line ?? 0))
    .map((x) => ({ ...x, text: mode === 'grid' ? x.text.replace(/^Line /, 'Row ').replace(/\(line (\d+)\)/, '(row $1)') : x.text }))
  const stations = [...read.stations].sort((a, b) => a.measuredDepth - b.measuredDepth)
  const nothingPasted = mode === 'paste' && read.linesRead === 0
  const unchanged = mode === 'grid' && rows.length === saved.length && rows.every((x, i) => JSON.stringify(x) === JSON.stringify(toRow(saved[i])))

  const setCell = (index: number, name: keyof Row, value: string) => setRows(rows.map((x, i) => (i === index ? { ...x, [name]: value } : x)))

  return (
    <form
      onSubmit={(event) => {
        event.preventDefault()
        if (problems.length === 0 && !nothingPasted) {
          save.mutate(
            stations.map((x) => ({ measuredDepth: x.measuredDepth, inclination: x.inclination, azimuth: x.azimuth })),
            { onSuccess: onClose },
          )
        }
      }}
      className="space-y-3"
    >
      <div className="inline-flex overflow-hidden rounded-md border border-slate-300">
        {(['paste', 'grid'] as const).map((x) => (
          <button
            key={x}
            type="button"
            aria-pressed={mode === x}
            onClick={() => {
              if (x === 'grid' && mode === 'paste' && read.linesRead > 0 && read.problems.length === 0) {
                // What was pasted carries over to the grid, to be fixed there.
                setRows(stations.map((s) => ({ measuredDepth: String(s.measuredDepth), inclination: String(s.inclination), azimuth: plain(s.azimuth) })))
              }

              setMode(x)
            }}
            className={`px-3 py-1 text-sm ${mode === x ? 'bg-slate-900 text-white' : 'bg-white text-slate-600 hover:bg-slate-50'}`}
          >
            {x === 'paste' ? 'Paste' : 'Grid'}
          </button>
        ))}
      </div>

      {mode === 'paste' ? (
        <>
          <p className="text-sm text-slate-600">
            Paste rows copied from a spreadsheet: measured depth, inclination{survey.type === surveyTypes.inclinationOnly ? '' : ', azimuth'}. A
            heading row and blank lines are ignored.
          </p>
          <textarea
            aria-label="Stations to paste"
            rows={10}
            value={pasted}
            onChange={(e) => setPasted(e.target.value)}
            spellCheck={false}
            className="w-full rounded-md border border-slate-300 p-2 font-mono text-xs shadow-sm focus:border-brand-600 focus:ring-2 focus:ring-brand-600/30 focus:outline-none"
          />
        </>
      ) : (
        <div className="max-h-80 overflow-auto rounded-md border border-slate-200">
          <table className="w-full text-sm">
            <thead className="sticky top-0 bg-white">
              <tr className="border-b border-slate-200 text-left text-xs font-semibold tracking-wide text-slate-500 uppercase">
                <th className="px-2 py-1.5">MD (ft)</th>
                <th className="px-2 py-1.5">Incl (°)</th>
                <th className="px-2 py-1.5">Azim (°)</th>
                <th className="px-2 py-1.5" />
              </tr>
            </thead>
            <tbody>
              {rows.map((row, index) => (
                <tr key={index} className="border-b border-slate-100">
                  {(
                    [
                      ['measuredDepth', 'Measured depth'],
                      ['inclination', 'Inclination'],
                      ['azimuth', 'Azimuth'],
                    ] as const
                  ).map(([name, label]) => (
                    <td key={name} className="px-2 py-1">
                      <input
                        aria-label={`${label}, row ${index + 1}`}
                        inputMode="decimal"
                        value={row[name]}
                        onChange={(e) => setCell(index, name, e.target.value)}
                        className="h-8 w-full rounded border border-slate-300 px-2 text-right tabular-nums focus:border-brand-600 focus:outline-none"
                      />
                    </td>
                  ))}
                  <td className="px-2 py-1 text-right">
                    <Button type="button" variant="outline" size="sm" aria-label={`Remove row ${index + 1}`} onClick={() => setRows(rows.filter((_, i) => i !== index))}>
                      Remove
                    </Button>
                  </td>
                </tr>
              ))}
              {rows.length === 0 && (
                <tr>
                  <td colSpan={4} className="px-2 py-3 text-slate-500">
                    No stations yet.
                  </td>
                </tr>
              )}
            </tbody>
          </table>
        </div>
      )}
      {mode === 'grid' && (
        <Button type="button" variant="outline" size="sm" onClick={() => setRows([...rows, { measuredDepth: '', inclination: '', azimuth: '' }])}>
          Add a station
        </Button>
      )}

      {problems.length > 0 && (
        <div role="alert" className="rounded-md border border-red-200 bg-red-50 px-3 py-2 text-sm text-red-900">
          <p className="font-semibold">
            {read.linesRead} {read.linesRead === 1 ? `${word.toLowerCase()}` : `${word.toLowerCase()}s`} read, {problems.length} {problems.length === 1 ? 'needs' : 'need'}{' '}
            attention. Nothing is saved until they are fixed.
          </p>
          <ul className="mt-1 max-h-32 overflow-auto">
            {problems.map((x, index) => (
              <li key={index}>{x.text}</li>
            ))}
          </ul>
        </div>
      )}
      {problems.length === 0 && !nothingPasted && (
        <p role="status" className="rounded-md border border-indigo-200 bg-indigo-50 px-3 py-2 text-sm text-indigo-900">
          {stations.length === 0
            ? 'No stations. Saving removes the stations this survey has.'
            : `${stations.length} ${stations.length === 1 ? 'station' : 'stations'} from ${fixed(stations[0].measuredDepth)} to ${fixed(stations[stations.length - 1].measuredDepth)} ft.`}
          {mode === 'paste' && saved.length > 0 && stations.length > 0 && ` Saving replaces the ${saved.length} ${saved.length === 1 ? 'station' : 'stations'} this survey has.`}
        </p>
      )}

      <ErrorMessage error={save.error} />
      <DialogFooter>
        <Button type="button" variant="outline" onClick={onClose}>
          Cancel
        </Button>
        <Button type="submit" disabled={save.isPending || problems.length > 0 || nothingPasted || (unchanged && saved.length === 0)}>
          {save.isPending ? 'Saving…' : 'Save stations'}
        </Button>
      </DialogFooter>
    </form>
  )
}
