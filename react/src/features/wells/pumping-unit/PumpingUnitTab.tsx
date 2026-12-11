import { useParams } from '@tanstack/react-router'
import { useState, type ReactNode } from 'react'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { usePermission } from '@/lib/permissions'
import { cn } from '@/lib/utils'
import { formatDate } from '../format'
import { TabState } from '../detail/Section'
import { useWellPumpingUnits, type CompletionUnits, type Inspection, type PumpingUnit, type UnitFields } from './api'
import { counterbalanceLabels, fig, gradeLabels, listOf, motorKindLabels, motorName, rotationLabels, runningLabels, unitName, weightPositions } from './format'
import { InspectionDialog } from './InspectionDialog'
import { TakeOffDialog } from './TakeOffDialog'
import { UnitDialog } from './UnitDialog'

type Open =
  | { kind: 'unit'; completion: CompletionUnits; unit?: PumpingUnit; start?: Partial<UnitFields> }
  | { kind: 'takeOff'; completion: CompletionUnits; unit: PumpingUnit }
  | { kind: 'inspection'; completion: CompletionUnits; unit: PumpingUnit; inspection?: Inspection }

const gradeTone: Record<number, string> = { 1: 'bg-emerald-100 text-emerald-800', 2: 'bg-amber-100 text-amber-800', 3: 'bg-red-100 text-red-800' }

function Grade({ grade }: { grade: number | null }) {
  return grade ? <Badge className={gradeTone[grade]}>{gradeLabels[grade]}</Badge> : null
}

/** A card of named facts. Facts nobody typed are left out. */
function Facts({ title, facts, children }: { title: string; facts: [string, string | null | undefined | false][]; children?: ReactNode }) {
  const known = facts.filter((x): x is [string, string] => Boolean(x[1]))
  return (
    <div role="group" aria-label={title} className="rounded-xl border border-slate-200 bg-white p-5">
      <h3 className="mb-3 text-sm font-semibold text-slate-900">{title}</h3>
      {known.length === 0 ? (
        <p className="text-sm text-slate-500">Nothing recorded.</p>
      ) : (
        <dl className="grid grid-cols-[auto_1fr] gap-x-4 gap-y-1 text-sm">
          {known.map(([name, value]) => (
            <div key={name} className="contents">
              <dt className="text-slate-500">{name}</dt>
              <dd className="tabular-nums">{value}</dd>
            </div>
          ))}
        </dl>
      )}
      {children}
    </div>
  )
}

const labelOf = (value: number | null, labels: Record<number, string>) => (value === null ? null : (labels[value] ?? null))
const withUnit = (value: number | null, unit: string) => (value === null ? null : `${fig(value)} ${unit}`)

function UnitCards({ unit }: { unit: PumpingUnit }) {
  const weights = unit.counterweights.some((x) => x.main || x.auxiliary || x.fromEnd !== null)
  return (
    <div className="grid items-start gap-4 lg:grid-cols-3">
      <Facts
        title="Unit"
        facts={[
          ['Set on', formatDate(unit.setOn)], ['Taken off', unit.takenOff && formatDate(unit.takenOff)], ['Maker', unit.maker], ['Type', unit.type],
          ['Designation', unit.designation], ['Peak torque', withUnit(unit.peakTorque, 'thousand in-lb')], ['Structure', withUnit(unit.structureRating, 'hundred lb')],
          ['Maximum stroke', withUnit(unit.maxStroke, 'in')], ['Gear ratio', fig(unit.gearRatio)], ['Rotation', labelOf(unit.rotation, rotationLabels)],
          ['Counterbalance', labelOf(unit.counterbalance, counterbalanceLabels)], ['Serial no.', unit.serialNumber], ['Gearbox serial', unit.gearboxSerial],
          ['Year built', unit.yearBuilt === null ? null : String(unit.yearBuilt)], ['Comments', unit.comments],
        ]}
      />
      <Facts
        title="Motor and drive"
        facts={[
          ['Kind', labelOf(unit.motorKind, motorKindLabels)], ['Maker', unit.motorMaker], ['Horsepower', fig(unit.horsepower)], ['Speed', withUnit(unit.motorRpm, 'rpm')],
          ['Frame', unit.motorFrame], ['Serial no.', unit.motorSerial], ['Motor sheave', withUnit(unit.motorSheave, 'in')], ['Unit sheave', withUnit(unit.unitSheave, 'in')],
          ['Belts', [unit.beltCount === null ? null : String(unit.beltCount), unit.beltSize].filter(Boolean).join(' × ')],
        ]}
      />
      <div className="rounded-xl border border-slate-200 bg-white p-5">
        <h3 id={`weights-${unit.id}`} className="mb-3 text-sm font-semibold text-slate-900">
          Counterweights
        </h3>
        {!weights ? (
          <p className="text-sm text-slate-500">Nothing recorded.</p>
        ) : (
          <Table aria-labelledby={`weights-${unit.id}`}>
            <TableHeader>
              <TableRow>
                <TableHead>Position</TableHead>
                <TableHead>Main</TableHead>
                <TableHead>Auxiliary</TableHead>
                <TableHead className="text-right">From end (in)</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {weightPositions.map((position, index) => (
                <TableRow key={position}>
                  <TableCell className="whitespace-nowrap">{position}</TableCell>
                  <TableCell>{unit.counterweights[index]?.main}</TableCell>
                  <TableCell>{unit.counterweights[index]?.auxiliary}</TableCell>
                  <TableCell className="text-right tabular-nums">{fig(unit.counterweights[index]?.fromEnd)}</TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        )}
        <p className="mt-2 text-xs text-slate-500">Typed as found. Nothing is worked out from them.</p>
      </div>
    </div>
  )
}

function Speeds({ unit, lastTest }: { unit: PumpingUnit; lastTest: CompletionUnits['lastTest'] }) {
  const last = unit.inspections[0]
  const measured = (spm: number | null, stroke: number | null) => [spm === null ? '—' : `${fig(spm)} spm`, stroke === null ? '' : `${fig(stroke)} in stroke`]
  const items: [string, string, string][] = [
    [
      'Expected from sheaves and gear ratio',
      unit.expectedSpm === null ? '—' : `${fig(unit.expectedSpm)} spm`,
      unit.expectedSpm === null
        ? 'Needs the motor speed, both sheaves and the gear ratio'
        : `${fig(unit.motorRpm)} rpm × ${fig(unit.motorSheave)} in ÷ (${fig(unit.unitSheave)} in × ${fig(unit.gearRatio)})`,
    ],
    last ? [`Last inspected, ${formatDate(last.date)}`, ...measured(last.strokesPerMinute, last.strokeLength)] as [string, string, string] : ['Last inspected', '—', 'Never inspected'],
    lastTest
      ? [`Last well test, ${formatDate(lastTest.date)}`, ...measured(lastTest.strokesPerMinute, lastTest.strokeLength)] as [string, string, string]
      : ['Last well test', '—', 'No test carries a speed or stroke'],
    ['Stroke in use', unit.strokeInUse === null ? '—' : `${fig(unit.strokeInUse)} in`, unit.strokes.length > 0 ? `of ${listOf(unit.strokes)}` : ''],
  ]
  return (
    <ul aria-label="Speed and stroke" className="grid gap-3 sm:grid-cols-2 xl:grid-cols-4">
      {items.map(([label, value, detail]) => (
        <li key={label} className="rounded-lg border border-slate-200 bg-white px-4 py-3">
          <span className="block text-xs text-slate-500">{label}</span>
          <span className="block text-lg font-semibold tabular-nums text-slate-900">{value}</span>
          <span className="block text-xs text-slate-500">{detail}</span>
        </li>
      ))}
    </ul>
  )
}

function Inspections({ unit, onEdit }: { unit: PumpingUnit; onEdit?: (inspection: Inspection) => void }) {
  const heading = `inspections-${unit.id}`
  return (
    <div className="rounded-xl border border-slate-200 bg-white p-5">
      <h3 id={heading} className="mb-3 text-sm font-semibold text-slate-900">
        Inspections
      </h3>
      {unit.inspections.length === 0 ? (
        <p className="text-sm text-slate-600">This unit has not been inspected.</p>
      ) : (
        <Table aria-labelledby={heading}>
          <TableHeader>
            <TableRow>
              <TableHead>Date</TableHead>
              <TableHead>By</TableHead>
              <TableHead className="text-right">spm</TableHead>
              <TableHead className="text-right">Stroke (in)</TableHead>
              <TableHead>Running</TableHead>
              <TableHead>Worst</TableHead>
              <TableHead>Found Fair or Poor</TableHead>
              <TableHead>Comments</TableHead>
              {onEdit && <TableHead className="text-right">Actions</TableHead>}
            </TableRow>
          </TableHeader>
          <TableBody>
            {unit.inspections.map((x) => (
              <TableRow key={x.id}>
                <TableCell className="whitespace-nowrap font-medium">{formatDate(x.date)}</TableCell>
                <TableCell>{[x.inspectedBy, x.company].filter(Boolean).join(', ')}</TableCell>
                <TableCell className="text-right tabular-nums">{fig(x.strokesPerMinute)}</TableCell>
                <TableCell className="text-right tabular-nums">{fig(x.strokeLength)}</TableCell>
                <TableCell className="whitespace-nowrap">
                  {x.running === null ? '' : x.runTimePercent === null ? runningLabels[x.running] : `${runningLabels[x.running]}, ${fig(x.runTimePercent)}%`}
                </TableCell>
                <TableCell>
                  <Grade grade={x.worst} />
                </TableCell>
                <TableCell>{x.found}</TableCell>
                <TableCell>
                  {x.comments}
                  {x.gearOilNeedsChanging && <span className="ml-1 text-amber-800">Gear oil needs changing.</span>}
                </TableCell>
                {onEdit && (
                  <TableCell className="text-right">
                    <Button variant="outline" size="sm" aria-label={`Edit the inspection of ${formatDate(x.date)}`} onClick={() => onEdit(x)}>
                      Edit
                    </Button>
                  </TableCell>
                )}
              </TableRow>
            ))}
          </TableBody>
        </Table>
      )}
    </div>
  )
}

/** When the unit should next be looked at; red once that day has passed. */
function Due({ unit }: { unit: PumpingUnit }) {
  if (!unit.due) {
    return null
  }

  return unit.daysOverdue
    ? <Badge className="bg-red-100 text-red-800">Overdue since {formatDate(unit.due)}</Badge>
    : <Badge className="bg-amber-100 text-amber-800">Due {formatDate(unit.due)}</Badge>
}

/** The pumping unit standing over each completion, its inspections, and the units that stood there before. */
export function PumpingUnitTab() {
  const { wellId } = useParams({ strict: false }) as { wellId: string }
  const canEdit = usePermission('WellStrap.Wells.Edit')
  // An inspection is made at the well, so entering field readings is enough to record one.
  const canInspect = usePermission('WellStrap.Wells.FieldEntry') || canEdit
  const [open, setOpen] = useState<Open | null>(null)
  const [shown, setShown] = useState<string | null>(null)
  const close = () => setOpen(null)
  const query = useWellPumpingUnits(wellId)

  if (!query.data) {
    return <TabState isPending={query.isPending} error={query.error} />
  }

  return (
    <div className="space-y-8">
      {query.data.completions.map((completion) => {
        const unit = completion.current
        const edit = (target: PumpingUnit) => (canInspect ? (inspection: Inspection) => setOpen({ kind: 'inspection', completion, unit: target, inspection }) : undefined)
        return (
          <section key={completion.completionId} aria-label={completion.completionName} className="space-y-4">
            <div className="flex flex-wrap items-center gap-3">
              <h2 className="text-base font-semibold text-slate-900">{completion.completionName}</h2>
              {unit && <Due unit={unit} />}
              <div className="ml-auto flex flex-wrap gap-2">
                {unit && canEdit && (
                  <>
                    <Button variant="outline" size="sm" onClick={() => setOpen({ kind: 'takeOff', completion, unit })}>
                      Take off
                    </Button>
                    <Button variant="outline" size="sm" onClick={() => setOpen({ kind: 'unit', completion, unit })}>
                      Edit unit
                    </Button>
                  </>
                )}
                {unit && canInspect && (
                  <Button size="sm" onClick={() => setOpen({ kind: 'inspection', completion, unit })}>
                    Add an inspection
                  </Button>
                )}
                {!unit && canEdit && (
                  <Button size="sm" onClick={() => setOpen({ kind: 'unit', completion })}>
                    Add a pumping unit
                  </Button>
                )}
              </div>
            </div>

            {!unit && <p className="text-sm text-slate-600">No pumping unit is recorded on this completion.</p>}
            {unit && (
              <>
                <Speeds unit={unit} lastTest={completion.lastTest} />
                <UnitCards unit={unit} />
                <Inspections unit={unit} onEdit={edit(unit)} />
              </>
            )}

            {completion.earlier.length > 0 && (
              <div className="rounded-xl border border-slate-200 bg-white p-5">
                <h3 id={`earlier-${completion.completionId}`} className="mb-3 text-sm font-semibold text-slate-900">
                  Earlier units
                </h3>
                <Table aria-labelledby={`earlier-${completion.completionId}`}>
                  <TableHeader>
                    <TableRow>
                      <TableHead>Set on</TableHead>
                      <TableHead>Taken off</TableHead>
                      <TableHead>Maker and designation</TableHead>
                      <TableHead>Motor</TableHead>
                      <TableHead className="text-right">Inspections</TableHead>
                      <TableHead className="text-right">Actions</TableHead>
                    </TableRow>
                  </TableHeader>
                  <TableBody>
                    {completion.earlier.map((x) => (
                      <TableRow key={x.id} className={cn(shown === x.id && 'bg-slate-50')}>
                        <TableCell>{formatDate(x.setOn)}</TableCell>
                        <TableCell>{x.takenOff && formatDate(x.takenOff)}</TableCell>
                        <TableCell>{unitName(x)}</TableCell>
                        <TableCell>{motorName(x)}</TableCell>
                        <TableCell className="text-right tabular-nums">{x.inspections.length}</TableCell>
                        <TableCell className="space-x-2 whitespace-nowrap text-right">
                          <Button
                            variant="outline"
                            size="sm"
                            aria-expanded={shown === x.id}
                            aria-label={`${shown === x.id ? 'Close' : 'Open'} the unit set on ${formatDate(x.setOn)}`}
                            onClick={() => setShown(shown === x.id ? null : x.id)}
                          >
                            {shown === x.id ? 'Close' : 'Open'}
                          </Button>
                          {canEdit && (
                            <Button variant="outline" size="sm" aria-label={`Edit the unit set on ${formatDate(x.setOn)}`} onClick={() => setOpen({ kind: 'unit', completion, unit: x })}>
                              Edit
                            </Button>
                          )}
                        </TableCell>
                      </TableRow>
                    ))}
                  </TableBody>
                </Table>
                {completion.earlier.filter((x) => x.id === shown).map((x) => (
                  <section key={x.id} aria-label={`${unitName(x)}, ${formatDate(x.setOn)} to ${formatDate(x.takenOff ?? x.setOn)}`} className="mt-4 space-y-4 border-t border-slate-200 pt-4">
                    <UnitCards unit={x} />
                    <Inspections unit={x} onEdit={edit(x)} />
                  </section>
                ))}
              </div>
            )}
          </section>
        )
      })}

      {open?.kind === 'unit' && (
        <UnitDialog wellId={wellId} completionId={open.completion.completionId} completionName={open.completion.completionName} unit={open.unit} start={open.start} onClose={close} />
      )}
      {open?.kind === 'takeOff' && (
        <TakeOffDialog
          wellId={wellId}
          unit={open.unit}
          onClose={close}
          onDone={(start) => (start ? setOpen({ kind: 'unit', completion: open.completion, start }) : close())}
        />
      )}
      {open?.kind === 'inspection' && (
        <InspectionDialog wellId={wellId} unit={open.unit} completionName={open.completion.completionName} inspection={open.inspection} canDelete={canEdit} onClose={close} />
      )}
    </div>
  )
}
