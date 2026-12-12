import { useParams } from '@tanstack/react-router'
import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { ConfirmDialog } from '@/components/ui/confirm-dialog'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { barrels } from '@/features/gauging/format'
import { completionPart, useDeleteWellTest, useWellTests, type WellTest } from '@/features/gauging/testsApi'
import { describeSource } from '@/features/gauging/testRates'
import { formatDate } from '../format'
import { num } from './format'
import { RowActions } from './RecordDialog'
import { Section, TabState } from './Section'
import { TestDialog } from './TestDialog'
import { TestsChart } from './TestsChart'

type Open = { kind: 'edit'; test?: WellTest } | { kind: 'delete'; test: WellTest }

/** A well's tests, newest first: the daily rates, and where they came from. */
export function TestsTab() {
  const { wellId } = useParams({ strict: false }) as { wellId: string }
  const [open, setOpen] = useState<Open | null>(null)
  const close = () => setOpen(null)
  const query = useWellTests(wellId)

  if (!query.data) {
    return <TabState isPending={query.isPending} error={query.error} />
  }

  const { completions, tests, canEnter } = query.data
  const several = completions.length > 1
  const actions = tests.some((x) => x.canChange)

  return (
    <div className="space-y-6">
      <TestsChart completions={completions} tests={tests} />
      <Section
        title="Tests"
        actions={
          canEnter &&
          completions.length > 0 && (
            <Button size="sm" onClick={() => setOpen({ kind: 'edit' })}>
              Add a test
            </Button>
          )
        }
      >
        {tests.length === 0 ? (
          <p className="text-sm text-slate-600">No tests are recorded for this well yet.</p>
        ) : (
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>Date</TableHead>
                {several && <TableHead>Completion</TableHead>}
                <TableHead className="text-right">Oil (bbl/d)</TableHead>
                <TableHead className="text-right">Water (bbl/d)</TableHead>
                <TableHead className="text-right">Gas (MCF/d)</TableHead>
                <TableHead>From</TableHead>
                <TableHead className="text-right">Tbg</TableHead>
                <TableHead className="text-right">Csg</TableHead>
                <TableHead className="text-right">Line</TableHead>
                <TableHead>Choke</TableHead>
                <TableHead>Allocation</TableHead>
                <TableHead>Comments</TableHead>
                {actions && <TableHead className="text-right">Actions</TableHead>}
              </TableRow>
            </TableHeader>
            <TableBody>
              {tests.map((test) => (
                <TableRow key={test.id} className={test.useForAllocation ? undefined : 'text-slate-500'}>
                  <TableCell className="font-medium whitespace-nowrap">{formatDate(test.date)}</TableCell>
                  {several && <TableCell>{completionPart(test.completionName)}</TableCell>}
                  <TableCell className="text-right tabular-nums">{barrels(test.oilRate)}</TableCell>
                  <TableCell className="text-right tabular-nums">{barrels(test.waterRate)}</TableCell>
                  <TableCell className="text-right tabular-nums">{barrels(test.gasRate)}</TableCell>
                  <TableCell className="text-slate-600">{describeSource(test)}</TableCell>
                  <TableCell className="text-right tabular-nums">{num(test.tubingPressure)}</TableCell>
                  <TableCell className="text-right tabular-nums">{num(test.casingPressure)}</TableCell>
                  <TableCell className="text-right tabular-nums">{num(test.linePressure)}</TableCell>
                  <TableCell>{test.choke}</TableCell>
                  <TableCell>{test.useForAllocation ? 'Used' : 'Not used'}</TableCell>
                  <TableCell>{test.comments}</TableCell>
                  {actions && (
                    <TableCell className="text-right">
                      <RowActions
                        what={`test of ${formatDate(test.date)}`}
                        canEdit={test.canChange}
                        canDelete={test.canChange}
                        onEdit={() => setOpen({ kind: 'edit', test })}
                        onDelete={() => setOpen({ kind: 'delete', test })}
                      />
                    </TableCell>
                  )}
                </TableRow>
              ))}
            </TableBody>
          </Table>
        )}
      </Section>

      {open?.kind === 'edit' && <TestDialog completions={completions} test={open.test} onClose={close} />}
      {open?.kind === 'delete' && <DeleteTestDialog test={open.test} onClose={close} />}
    </div>
  )
}

function DeleteTestDialog({ test, onClose }: { test: WellTest; onClose: () => void }) {
  const remove = useDeleteWellTest()
  return (
    <ConfirmDialog
      title={`Delete the test of ${formatDate(test.date)}?`}
      description="It is removed from the well's record. This cannot be undone from the screen."
      confirmLabel="Delete"
      error={remove.error}
      busy={remove.isPending}
      onConfirm={() => remove.mutate({ completionId: test.completionId, date: test.date }, { onSuccess: onClose })}
      onClose={onClose}
    />
  )
}
