import { Link, useParams } from '@tanstack/react-router'
import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { ConfirmDialog } from '@/components/ui/confirm-dialog'
import { ErrorMessage } from '@/components/ui/error-message'
import { FieldError, FormError } from '@/components/ui/field-error'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import {
  meterCountsLabels,
  meterProductLabels,
  tankProductLabels,
  useBatteryEquipment,
  useCloseBattery,
  useRecalculateBattery,
  type BatteryEquipment,
  type Meter,
  type Tank,
} from '@/features/gauging/api'
import { formatDate, todayIso } from '@/features/wells/format'
import { Section } from '@/features/wells/detail/Section'
import { usePermission } from '@/lib/permissions'
import { useOperators } from './api'
import { BatteryDialog } from './BatteryDialog'
import { MeterDialog } from './MeterDialog'
import { StrapTableDialog } from './StrapTableDialog'
import { TankDialog } from './TankDialog'

/** Where a tank's barrels come from today: its strap table, or its barrels per inch. */
function volumeSource(tank: Tank, today: string): string {
  if (!tank.usesStrapTable) {
    return 'Barrels per inch'
  }

  const inForce = tank.strapTables.filter((x) => x.effectiveDate <= today).pop()
  if (!inForce) {
    return tank.strapTables.length > 0 ? 'Barrels per inch until its strap table starts' : 'Barrels per inch (no strap table yet)'
  }

  const count = tank.strapTables.length
  return `Strap table of ${formatDate(inForce.effectiveDate)}${count > 1 ? ` (${count} tables)` : ''}`
}

/** A battery's tanks, strap tables and meters, and the date its entries are closed through. */
export function BatteryEquipmentPage() {
  const { batteryId } = useParams({ strict: false }) as { batteryId: string }
  const equipment = useBatteryEquipment(batteryId)
  const operators = useOperators()
  const canSetup = usePermission('WellStrap.Setup')
  const canClose = usePermission('WellStrap.Gauging.Close')
  const [editingBattery, setEditingBattery] = useState(false)
  const [tank, setTank] = useState<Tank | 'new' | null>(null)
  const [meter, setMeter] = useState<Meter | 'new' | null>(null)
  const [strapTankId, setStrapTankId] = useState<string | null>(null)

  const battery = equipment.data
  if (!battery) {
    return (
      <div>
        <BackLink />
        <ErrorMessage error={equipment.error} />
        {equipment.isPending && <p role="status" className="text-sm text-slate-500">Loading the battery…</p>}
      </div>
    )
  }

  const today = todayIso()
  const strapTank = battery.tanks.find((x) => x.id === strapTankId)
  const nextOrder = (items: { sortOrder: number }[]) => Math.max(0, ...items.map((x) => x.sortOrder)) + 10

  return (
    <div className="space-y-6">
      <div>
        <BackLink />
        <div className="mt-2 flex flex-wrap items-start justify-between gap-4">
          <div>
            <h1 className="text-2xl font-semibold">{battery.name}</h1>
            <p className="text-sm text-slate-600">
              {[battery.operatorName, battery.routeName ?? 'No route', battery.isActive ? 'Active' : 'Inactive'].join(' · ')}
            </p>
            {battery.comments && <p className="mt-1 text-sm text-slate-600">{battery.comments}</p>}
          </div>
          {canSetup && (
            <Button variant="outline" onClick={() => setEditingBattery(true)} disabled={!operators.data}>
              Edit battery
            </Button>
          )}
        </div>
      </div>

      <Section title="Tanks" actions={canSetup && <Button size="sm" onClick={() => setTank('new')}>Add a tank</Button>}>
        {battery.tanks.length === 0 ? (
          <p className="text-sm text-slate-600">
            No tanks. A battery without tanks is entered by typing its oil, water and gas for the day.
          </p>
        ) : (
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>Name</TableHead>
                <TableHead>Holds</TableHead>
                <TableHead className="text-right">Capacity (bbl)</TableHead>
                <TableHead className="text-right">Barrels per inch</TableHead>
                <TableHead>Volume from</TableHead>
                <TableHead>Status</TableHead>
                <TableHead className="text-right">Actions</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {battery.tanks.map((x) => (
                <TableRow key={x.id} className={x.isActive ? undefined : 'text-slate-500'}>
                  <TableCell className="font-medium">{x.name}</TableCell>
                  <TableCell>{tankProductLabels[x.product]}</TableCell>
                  <TableCell className="text-right tabular-nums">{x.nominalCapacity ?? ''}</TableCell>
                  <TableCell className="text-right tabular-nums">{x.barrelsPerInch}</TableCell>
                  <TableCell>{volumeSource(x, today)}</TableCell>
                  <TableCell>{x.isActive ? 'Active' : 'Inactive'}</TableCell>
                  <TableCell className="space-x-2 text-right">
                    {canSetup && (
                      <>
                        <Button variant="outline" size="sm" aria-label={`Strap tables of tank ${x.name}`} onClick={() => setStrapTankId(x.id)}>
                          Strap tables
                        </Button>
                        <Button variant="outline" size="sm" aria-label={`Edit tank ${x.name}`} onClick={() => setTank(x)}>
                          Edit
                        </Button>
                      </>
                    )}
                  </TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        )}
      </Section>

      <Section title="Meters" actions={canSetup && <Button size="sm" onClick={() => setMeter('new')}>Add a meter</Button>}>
        {battery.meters.length === 0 ? (
          <p className="text-sm text-slate-600">No meters.</p>
        ) : (
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>Name</TableHead>
                <TableHead>Measures</TableHead>
                <TableHead>Toward the battery&apos;s production</TableHead>
                <TableHead>Type</TableHead>
                <TableHead>Status</TableHead>
                <TableHead className="text-right">Actions</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {battery.meters.map((x) => (
                <TableRow key={x.id} className={x.isActive ? undefined : 'text-slate-500'}>
                  <TableCell className="font-medium">{x.name}</TableCell>
                  <TableCell>{meterProductLabels[x.product]}</TableCell>
                  <TableCell>{meterCountsLabels[x.counts]}</TableCell>
                  <TableCell>{x.meterTypeName ?? ''}</TableCell>
                  <TableCell>{x.isActive ? 'Active' : 'Inactive'}</TableCell>
                  <TableCell className="text-right">
                    {canSetup && (
                      <Button variant="outline" size="sm" aria-label={`Edit ${x.name}`} onClick={() => setMeter(x)}>
                        Edit
                      </Button>
                    )}
                  </TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        )}
      </Section>

      <Closing key={battery.closedThrough ?? 'open'} battery={battery} canClose={canClose} />

      {editingBattery && operators.data && (
        <BatteryDialog battery={battery} operators={operators.data} onClose={() => setEditingBattery(false)} />
      )}
      {tank !== null && (
        <TankDialog
          key={tank === 'new' ? 'new' : tank.id}
          batteryId={battery.id}
          batteryName={battery.name}
          tank={tank === 'new' ? undefined : tank}
          nextOrder={nextOrder(battery.tanks)}
          onClose={() => setTank(null)}
        />
      )}
      {meter !== null && (
        <MeterDialog
          key={meter === 'new' ? 'new' : meter.id}
          batteryId={battery.id}
          batteryName={battery.name}
          meter={meter === 'new' ? undefined : meter}
          nextOrder={nextOrder(battery.meters)}
          onClose={() => setMeter(null)}
        />
      )}
      {strapTank && (
        <StrapTableDialog batteryId={battery.id} batteryName={battery.name} tank={strapTank} onClose={() => setStrapTankId(null)} />
      )}
    </div>
  )
}

function BackLink() {
  return (
    <Link to="/setup/batteries" className="text-sm text-brand-700 underline-offset-2 hover:underline">
      ← Batteries
    </Link>
  )
}

/** The date the battery's entries are closed through, and the rebuild of its stored daily figures. */
function Closing({ battery, canClose }: { battery: BatteryEquipment; canClose: boolean }) {
  const [date, setDate] = useState(battery.closedThrough ?? '')
  const [asking, setAsking] = useState<'close' | 'recalculate' | null>(null)
  const [recalculated, setRecalculated] = useState<number | null>(null)
  const close = useCloseBattery(battery.id)
  const recalculate = useRecalculateBattery(battery.id)
  const closedText = battery.closedThrough ? `Closed through ${formatDate(battery.closedThrough)}.` : 'Not closed.'

  if (!canClose) {
    return (
      <Section title="Closing">
        <p className="text-sm text-slate-600">
          {closedText} {battery.closedThrough && 'Entries on or before that date cannot be changed.'}
        </p>
      </Section>
    )
  }

  const changed = date !== (battery.closedThrough ?? '')
  return (
    <Section title="Closing">
      <div className="flex flex-wrap items-end gap-3">
        <div>
          <Label htmlFor="closed-through">Closed through</Label>
          <Input id="closed-through" type="date" max={todayIso()} value={date} onChange={(e) => setDate(e.target.value)} className="w-44" />
        </div>
        <Button variant="outline" disabled={!changed || close.isPending} onClick={() => (date ? setAsking('close') : close.mutate(null))}>
          {date || !battery.closedThrough ? 'Save' : 'Open the battery again'}
        </Button>
        <Button variant="outline" disabled={recalculate.isPending} onClick={() => setAsking('recalculate')}>
          Recalculate this battery
        </Button>
      </div>
      <FieldError error={close.error} field="closedThrough" />
      <FormError error={close.error ?? recalculate.error} fields={['closedThrough']} />
      <p className="mt-2 text-xs text-slate-500">
        {closedText} Entries on or before the date cannot be changed without the &quot;close periods&quot; permission.
        Recalculating works out every daily figure again from the entries, leaving closed days alone; it changes nothing when
        all is well.
      </p>
      {recalculated !== null && (
        <p role="status" className="mt-2 text-sm text-slate-700">
          {recalculated === 0
            ? 'Recalculated. Nothing needed changing.'
            : `Recalculated. ${recalculated} stored daily ${recalculated === 1 ? 'figure was' : 'figures were'} put right.`}
        </p>
      )}

      {asking === 'close' && (
        <ConfirmDialog
          title={`Close through ${formatDate(date)}?`}
          description={`Entries for ${battery.name} on or before that date will no longer change without the "close periods" permission. You can move the date back later.`}
          confirmLabel="Close the period"
          busy={close.isPending}
          onConfirm={() => {
            setAsking(null)
            close.mutate(date)
          }}
          onClose={() => setAsking(null)}
        />
      )}
      {asking === 'recalculate' && (
        <ConfirmDialog
          title={`Recalculate ${battery.name}?`}
          description="Every stored daily figure of this battery that is not closed is worked out again from its entries. The entries themselves are not changed."
          confirmLabel="Recalculate"
          busy={recalculate.isPending}
          onConfirm={() => {
            setAsking(null)
            setRecalculated(null)
            recalculate.mutate(undefined, { onSuccess: (result) => setRecalculated((result as { rowsChanged: number }).rowsChanged) })
          }}
          onClose={() => setAsking(null)}
        />
      )}
    </Section>
  )
}
