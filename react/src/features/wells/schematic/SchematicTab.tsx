import { Link, useNavigate, useParams, useSearch } from '@tanstack/react-router'
import { useMemo, useRef, useState } from 'react'
import { Button } from '@/components/ui/button'
import { CheckField, SelectField, TextField } from '@/components/ui/form-fields'
import { depthReferences, useWell } from '../api'
import { useWellDetail, type WellboreDetail } from '../detail/api'
import { feet, ownerTitle } from '../detail/format'
import { TabState } from '../detail/Section'
import { formatDate, todayIso } from '../format'
import type { PathPoint } from '../surveys/api'
import { tvdText } from '../surveys/Tvd'
import { DetailsPanel } from './DetailsPanel'
import { downloadText, schematicFileName, serializeSvg } from './exportSvg'
import { ItemList } from './ItemList'
import { layoutSchematic, type SchematicItem } from './layout'
import { PathDrawing } from './PathDrawing'
import { layoutAlongPath, pointAt } from './pathLayout'
import { depthRange, resolveWindow } from './scale'
import { SchematicDrawing } from './SchematicDrawing'
import { parseSchematicSearch, type SchematicSearch } from './search'

/** The drawing's size in its own units; the page scales it to fit. */
export const drawingSize = { width: 820, height: 1100 }

const hasRecords = (bore: WellboreDetail) =>
  bore.totalDepth !== null ||
  bore.strings.length + bore.holeSections.length + bore.cementJobs.length + bore.plugs.length + bore.formationTops.length > 0 ||
  bore.completions.some((x) => x.strings.length + x.perforations.length + x.fluidLevels.length > 0)

const hasEquipment = (bore: WellboreDetail) =>
  bore.strings.some((x) => x.isInHole) ||
  bore.plugs.some((x) => x.isInHole) ||
  bore.completions.some((x) => x.strings.some((s) => s.isInHole) || x.perforations.some((p) => p.isOpen))

const angleFormat = new Intl.NumberFormat('en-US', { maximumFractionDigits: 1 })

/** An item with where the survey puts it added to what is recorded about it. */
function withPathFacts(item: SchematicItem, points: PathPoint[]): SchematicItem {
  const [top, bottom] = [pointAt(points, item.top), pointAt(points, item.bottom)]
  return {
    ...item,
    facts: [
      ...item.facts,
      { label: 'True vertical depth', value: `${tvdText(top.y, bottom.y)} ft${bottom.projected ? ' (projected)' : ''}` },
      { label: 'Inclination there', value: `${angleFormat.format(top.inclination)}°` },
    ],
  }
}

/** One wellbore drawn from its records, as it stands today or stood on an earlier date. Nothing here changes data. */
export function SchematicTab() {
  const { wellId } = useParams({ strict: false }) as { wellId: string }
  const search = parseSchematicSearch(useSearch({ strict: false }) as Record<string, unknown>)
  const navigate = useNavigate()
  const well = useWell(wellId)
  const query = useWellDetail(wellId, search.asOf)
  const [selectedKey, setSelectedKey] = useState<string | null>(null)
  const [asList, setAsList] = useState(false)
  const [fromText, setFromText] = useState<string | null>(null)
  const [toText, setToText] = useState<string | null>(null)
  const svg = useRef<SVGSVGElement>(null)

  /** The view lives in the address, so it can be bookmarked or sent to someone. */
  function go(change: Partial<SchematicSearch>) {
    const next: SchematicSearch = { ...search, ...change }
    for (const key of Object.keys(next) as (keyof SchematicSearch)[]) {
      if (next[key] === undefined) {
        delete next[key]
      }
    }
    void navigate({ to: '/wells/$wellId/schematic' as never, params: { wellId } as never, search: next as never, replace: true })
  }

  const detail = query.data
  const bore = detail?.wellbores.find((x) => x.id === search.wellbore) ?? detail?.wellbores[0]
  const showClosed = search.closed !== false
  const layout = useMemo(
    () =>
      detail && bore
        ? layoutSchematic(detail, bore.id, { ...drawingSize, from: search.from, to: search.to, showClosedPerforations: showClosed })
        : null,
    [detail, bore, search.from, search.to, showClosed],
  )
  // The bent view needs somewhere to put things: a definitive survey that measured direction.
  const path = bore?.path?.hasPositions && bore.path.points.length > 1 ? bore.path : null
  const alongPath = search.view === 'path' && path !== null
  const pathLayout = useMemo(() => (layout && path && alongPath ? layoutAlongPath(layout, path.points, drawingSize) : null), [layout, path, alongPath])

  if (!detail || !bore || !layout) {
    return <TabState isPending={query.isPending} error={query.error} />
  }

  const title = `${ownerTitle('Wellbore', bore.number, bore.name)}${pathLayout ? ', along the path' : ''}`
  const range = depthRange(detail, bore.id)
  const chosen = layout.items.find((x) => x.key === selectedKey) ?? null
  const selected = chosen && path && alongPath ? withPathFacts(chosen, path.points) : chosen
  // "Kelly bushing (KB)" in the lists; just "kelly bushing" in a sentence.
  const reference = depthReferences.find((x) => x.value === bore.depthReference)?.label.replace(/ \(.*\)$/, '')
  const today = todayIso()

  function commitDepths() {
    const parse = (text: string | null, current: number | undefined) => (text === null ? current : text.trim() === '' ? undefined : Number(text))
    const [from, to] = [parse(fromText, search.from), parse(toText, search.to)]
    setFromText(null)
    setToText(null)
    go({ from: Number.isFinite(from) ? from : undefined, to: Number.isFinite(to) ? to : undefined })
  }

  /** Zooms about a point on the drawing, or moves the view, and never past the ends of the wellbore. */
  function zoom(factor: number, at: number) {
    if (!range) {
      return
    }
    const view = layout!.window
    const pivot = view.top + (view.bottom - view.top) * at
    const next = resolveWindow(range, pivot - (pivot - view.top) * factor, pivot + (view.bottom - pivot) * factor)
    const whole = next.top <= range.top && next.bottom >= range.bottom
    go({ from: whole ? undefined : Math.round(next.top), to: whole ? undefined : Math.round(next.bottom) })
  }
  function pan(fraction: number) {
    if (!range) {
      return
    }
    const view = layout!.window
    const span = view.bottom - view.top
    const top = Math.min(Math.max(view.top + span * fraction, range.top), range.bottom - span)
    go({ from: Math.round(top), to: Math.round(top + span) })
  }

  const wellName = well.data ? `${well.data.lease.name} # ${well.data.wellNumber}` : ''

  return (
    <div className="space-y-4">
      {/* Only on paper, under the well's name: which wellbore, as of when. */}
      <div className="hidden print:block" data-testid="print-header">
        <p className="text-sm font-semibold">{title}</p>
        <p className="text-sm">
          Shown as of {formatDate(detail.asOf)} · Printed {formatDate(today)}
        </p>
      </div>

      <div className="flex flex-wrap items-end gap-4 print:hidden">
        {detail.wellbores.length > 1 && (
          <div className="w-56">
            <SelectField
              id="schematic-wellbore"
              label="Wellbore"
              value={bore.id}
              onChange={(wellbore) => {
                setSelectedKey(null)
                go({ wellbore, from: undefined, to: undefined })
              }}
            >
              {detail.wellbores.map((x) => (
                <option key={x.id} value={x.id}>
                  {ownerTitle('Wellbore', x.number, x.name)}
                </option>
              ))}
            </SelectField>
          </div>
        )}
        {path && (
          <div role="group" aria-label="View" className="flex flex-col gap-1.5">
            <span className="text-sm font-medium text-slate-700">View</span>
            <div className="inline-flex overflow-hidden rounded-md border border-slate-300">
              {[
                { label: 'Straight', on: !alongPath, view: undefined },
                { label: 'Along the path', on: alongPath, view: 'path' as const },
              ].map((choice) => (
                <button
                  key={choice.label}
                  type="button"
                  aria-pressed={choice.on}
                  className={`px-3 py-2 text-sm font-medium ${choice.on ? 'bg-slate-900 text-white' : 'bg-white text-slate-700 hover:bg-slate-50'}`}
                  onClick={() => go({ view: choice.view })}
                >
                  {choice.label}
                </button>
              ))}
            </div>
          </div>
        )}
        <div className="w-44">
          <TextField
            id="schematic-as-of"
            label="As of"
            type="date"
            max={today}
            value={search.asOf ?? today}
            onChange={(value) => {
              // A blank date or one after today is not acted on.
              if (value !== '' && value <= today) {
                setSelectedKey(null)
                go({ asOf: value === today ? undefined : value })
              }
            }}
          />
        </div>
        <div className="w-28">
          <TextField
            id="schematic-from"
            label="From (ft)"
            type="number"
            min={0}
            step="any"
            value={fromText ?? (search.from !== undefined ? String(search.from) : '')}
            onChange={setFromText}
            onBlur={commitDepths}
            onKeyDown={(event) => event.key === 'Enter' && commitDepths()}
          />
        </div>
        <div className="w-28">
          <TextField
            id="schematic-to"
            label="To (ft)"
            type="number"
            min={0}
            step="any"
            value={toText ?? (search.to !== undefined ? String(search.to) : '')}
            onChange={setToText}
            onBlur={commitDepths}
            onKeyDown={(event) => event.key === 'Enter' && commitDepths()}
          />
        </div>
        <Button variant="outline" disabled={search.from === undefined && search.to === undefined} onClick={() => go({ from: undefined, to: undefined })}>
          Fit
        </Button>
        <div className="pb-2">
          <CheckField label="Show closed perforations" checked={showClosed} onChange={(value) => go({ closed: value ? undefined : false })} />
        </div>
        <div className="pb-2">
          <CheckField label="Show as a list" checked={asList} onChange={setAsList} />
        </div>
        <div className="ml-auto flex gap-2">
          <Button variant="outline" disabled={!hasRecords(bore)} onClick={() => window.print()}>
            Print
          </Button>
          <Button
            variant="outline"
            disabled={!hasRecords(bore) || asList || !well.data}
            onClick={() => {
              if (svg.current && well.data) {
                downloadText(
                  schematicFileName(well.data.lease.name, well.data.wellNumber, detail.asOf),
                  serializeSvg(svg.current, `${wellName}, ${title}, as of ${detail.asOf}`),
                  'image/svg+xml',
                )
              }
            }}
          >
            Download SVG
          </Button>
        </div>
      </div>

      {search.asOf && (
        <p role="status" className="rounded-md border border-sky-200 bg-sky-50 px-4 py-2 text-sm text-sky-900 print:hidden">
          Showing the well as of {formatDate(search.asOf)}.{' '}
          <button type="button" className="font-medium underline" onClick={() => go({ asOf: undefined })}>
            Back to today
          </button>
        </p>
      )}

      {!hasRecords(bore) ? (
        <div className="rounded-xl border border-slate-200 bg-white p-6 text-sm text-slate-700">
          <p>Nothing is recorded for this wellbore yet, so there is nothing to draw.</p>
          <p className="mt-2">
            Start on the{' '}
            <Link to="/wells/$wellId/strings" params={{ wellId }} className="font-medium text-brand-700 underline">
              Strings
            </Link>{' '}
            tab with the casing, or on the{' '}
            <Link to="/wells/$wellId/hole" params={{ wellId }} className="font-medium text-brand-700 underline">
              Hole and cement
            </Link>{' '}
            tab with the hole sizes.
          </p>
        </div>
      ) : (
        <>
          {!hasEquipment(bore) && (
            <p role="status" className="text-sm text-slate-700">
              No strings, plugs or open perforations were in the hole on {formatDate(detail.asOf)}.
            </p>
          )}
          <p className="text-sm text-slate-600">
            {[
              `Depths are measured depths in feet${reference ? ` from ${reference.toLowerCase()}` : ''}, as recorded.`,
              bore.kellyBushingHeight !== null ? `Kelly bushing ${feet(bore.kellyBushingHeight)} above ground.` : null,
              pathLayout
                ? 'The same items as the straight view, laid along the definitive survey in its section view. Depth and distance are to one scale, so the curve is its true shape; widths are not to that scale. Point at anything for its name, or show the list.'
                : 'The well is drawn straight; widths are in proportion to diameter.',
            ]
              .filter(Boolean)
              .join(' ')}
          </p>

          <div className="grid gap-4 lg:grid-cols-[minmax(0,1fr)_20rem] print:block">
            <div className="rounded-xl border border-slate-200 bg-white p-2 print:border-0 print:p-0">
              {asList ? (
                <ItemList layout={layout} selectedKey={selectedKey} onSelect={setSelectedKey} />
              ) : pathLayout && path ? (
                <PathDrawing
                  ref={svg}
                  title={title}
                  layout={pathLayout}
                  sectionAzimuth={path.verticalSectionAzimuth}
                  selectedKey={selectedKey}
                  onSelect={setSelectedKey}
                  onZoom={(factor) => zoom(factor, 0.5)}
                />
              ) : (
                <SchematicDrawing ref={svg} title={title} layout={layout} selectedKey={selectedKey} onSelect={setSelectedKey} onZoom={zoom} onPan={pan} />
              )}
            </div>
            <div className="space-y-4">
              <DetailsPanel wellId={wellId} item={selected} />
              {layout.assumed.length > 0 && (
                <section aria-label="Assumed sizes" className="rounded-xl border border-slate-200 bg-white p-4">
                  <h2 className="text-sm font-semibold text-slate-900">Assumed sizes</h2>
                  <p className="mt-1 text-sm text-slate-600">These have no diameter recorded. They are drawn dashed, at a stand-in size.</p>
                  <ul className="mt-2 list-disc space-y-1 pl-5 text-sm text-slate-700">
                    {layout.assumed.map((name) => (
                      <li key={name}>{name}</li>
                    ))}
                  </ul>
                </section>
              )}
            </div>
          </div>
        </>
      )}
    </div>
  )
}
