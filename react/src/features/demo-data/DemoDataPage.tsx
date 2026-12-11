import { Link } from '@tanstack/react-router'
import { Button } from '@/components/ui/button'
import { ErrorMessage } from '@/components/ui/error-message'
import { showcase, useAddDemoAllocations, useAddDemoDetail, useAddDemoGauging, useAddDemoEvents, useAddDemoCosts, useAddDemoDrilling, useAddDemoPumpingUnits, useAddDemoRegulatory, useAddDemoPartners,
  useAddDemoSurveys, useAddDemoTests, useDemoDataStatus, useLoadDemoData, useShowcaseWell } from './api'

/** Fills an empty tenant with a fictional operator's wells, for showing and trying the product. */
export function DemoDataPage() {
  const status = useDemoDataStatus()
  const load = useLoadDemoData()
  const addDetail = useAddDemoDetail()
  const showcaseWell = useShowcaseWell(addDetail.isSuccess || load.isSuccess)
  // Offered to a tenant whose demo wells were loaded before wells had downhole records.
  const canAddDetail = !load.isSuccess && !addDetail.isSuccess && status.data?.canAddDetail === true
  const addGauging = useAddDemoGauging()
  // Offered to a tenant whose demo batteries were loaded before batteries had tanks and gauging.
  const canAddGauging = !load.isSuccess && !addGauging.isSuccess && status.data?.canAddGauging === true
  const addTests = useAddDemoTests()
  // Offered to a tenant whose demo wells were loaded before wells had tests and injection readings.
  const canAddTests = !load.isSuccess && !addTests.isSuccess && status.data?.canAddTests === true
  const addAllocations = useAddDemoAllocations()
  // Offered once tests are in: allocation shares production by the wells' tests, so the tests are added first.
  const canAddAllocations =
    !load.isSuccess && !addAllocations.isSuccess && !canAddTests && !addTests.isPending && status.data?.canAddAllocations === true
  const addSurveys = useAddDemoSurveys()
  // Offered once the well detail is in: a survey belongs to a wellbore, and the detail is what gives the demo wells theirs.
  const canAddSurveys =
    !load.isSuccess && !addSurveys.isSuccess && !canAddDetail && !addDetail.isPending && status.data?.canAddSurveys === true
  const addEvents = useAddDemoEvents()
  // Offered to a tenant whose demo wells were loaded before wells had events.
  const canAddEvents = !load.isSuccess && !addEvents.isSuccess && status.data?.canAddEvents === true
  const addPartners = useAddDemoPartners()
  // Offered to a tenant whose demo wells were loaded before wells had partners and targets.
  const canAddPartners = !load.isSuccess && !addPartners.isSuccess && status.data?.canAddPartners === true
  const addDrilling = useAddDemoDrilling()
  // Offered to a tenant whose demo wells were loaded before wells had drilling jobs.
  const canAddDrilling = !load.isSuccess && !addDrilling.isSuccess && status.data?.canAddDrilling === true
  const addUnits = useAddDemoPumpingUnits()
  // Offered to a tenant whose demo wells were loaded before pumping units existed.
  const canAddUnits = !load.isSuccess && !addUnits.isSuccess && status.data?.canAddPumpingUnits === true
  const addRegulatory = useAddDemoRegulatory()
  // Offered to a tenant whose demo wells were loaded before the monthly regulatory statement existed.
  const canAddRegulatory = !load.isSuccess && !addRegulatory.isSuccess && status.data?.canAddRegulatory === true
  const addCosts = useAddDemoCosts()
  // Offered to a tenant whose demo events were loaded before jobs had costs. The server offers it only once there are rig jobs.
  const canAddCosts = !load.isSuccess && !addCosts.isSuccess && !addEvents.isPending && status.data?.canAddCosts === true

  return (
    <div className="max-w-2xl">
      <h1 className="mb-2 text-2xl font-semibold">Demo data</h1>
      <p className="mb-6 text-sm text-slate-600">
        Demo data is a fictional operator, Caprock Ridge Energy, with about 40 leases, 12 batteries and 300 wells, most of them with
        casing, tubing, rods, cement and perforations, ninety days of tank gauges, meter readings and run tickets at the batteries, a
        year of well tests, and ninety days of injection readings. Each gauged day&rsquo;s production is shared among the wells.
        Every well&rsquo;s comments begin &ldquo;Demo data.&rdquo; Nothing in it
        describes a real well.
      </p>

      <ErrorMessage error={status.error ?? load.error ?? addDetail.error ?? addGauging.error ?? addTests.error ?? addAllocations.error ?? addEvents.error ?? addCosts.error ?? addPartners.error ?? addDrilling.error ?? addRegulatory.error ?? addUnits.error ?? addSurveys.error} />
      {status.isPending && <p role="status" className="text-sm text-slate-500">Checking…</p>}

      {load.isSuccess && (
        <div className="rounded-md border border-emerald-200 bg-emerald-50 px-4 py-3 text-sm text-emerald-900">
          <p role="status">Demo data is loaded.</p>
          <Link to="/wells" className="font-medium underline">
            Open the well list
          </Link>{' '}
          ·{' '}
          <Link to="/gauging" className="font-medium underline">
            Open the gauging list
          </Link>
        </div>
      )}

      {addGauging.isSuccess && (
        <div className="mb-6 rounded-md border border-emerald-200 bg-emerald-50 px-4 py-3 text-sm text-emerald-900">
          <p role="status">The demo batteries now have tanks, meters and ninety days of gauging.</p>
          <Link to="/gauging" className="font-medium underline">
            Open the gauging list
          </Link>
        </div>
      )}

      {canAddGauging && (
        <div className="mb-6 space-y-3 rounded-md border border-slate-200 bg-white px-4 py-4">
          <p className="text-sm text-slate-700">
            These demo batteries were loaded before batteries had tanks and gauging. You can add tanks, meters and ninety days of
            gauges, readings and run tickets to them now. Only the demo batteries are touched; wells are left as they are.
          </p>
          <Button onClick={() => addGauging.mutate()} disabled={addGauging.isPending}>
            {addGauging.isPending ? 'Adding demo gauging…' : 'Add demo gauging'}
          </Button>
          {addGauging.isPending && (
            <p role="status" className="text-sm text-slate-600">
              Adding tanks, meters and entries to the demo batteries. This can take up to a minute; stay on this page.
            </p>
          )}
        </div>
      )}

      {addAllocations.isSuccess && (
        <div className="mb-6 rounded-md border border-emerald-200 bg-emerald-50 px-4 py-3 text-sm text-emerald-900">
          <p role="status">Every gauged day&apos;s production is now shared among the wells.</p>
          <Link to="/production" className="font-medium underline">
            Open Production
          </Link>
        </div>
      )}

      {canAddAllocations && (
        <div className="mb-6 space-y-3 rounded-md border border-slate-200 bg-white px-4 py-4">
          <p className="text-sm text-slate-700">
            The batteries were gauged before production was shared among wells. You can share every gauged day&apos;s production among
            the wells now, closed days included. Nothing that was entered is changed.
          </p>
          <Button onClick={() => addAllocations.mutate()} disabled={addAllocations.isPending}>
            {addAllocations.isPending ? 'Adding demo allocations…' : 'Add demo allocations'}
          </Button>
          {addAllocations.isPending && (
            <p role="status" className="text-sm text-slate-600">
              Sharing each gauged day&apos;s production among the wells. This can take up to a minute; stay on this page.
            </p>
          )}
        </div>
      )}

      {addEvents.isSuccess && (
        <div className="mb-6 rounded-md border border-emerald-200 bg-emerald-50 px-4 py-3 text-sm text-emerald-900">
          <p role="status">
            The demo wells now have two years of events, and six wells are down now. The days their downtime covers have been
            allocated again.
          </p>
          <Link to="/events" className="font-medium underline">
            Open Events
          </Link>
        </div>
      )}

      {canAddEvents && (
        <div className="mb-6 space-y-3 rounded-md border border-slate-200 bg-white px-4 py-4">
          <p className="text-sm text-slate-700">
            These demo wells were loaded before wells had events. You can add two years of them now: short outages, rig jobs with a
            daily log, a few part-day outages in the last month, and six wells that are down now. Only the demo wells are touched,
            and the open days their downtime covers are allocated again.
          </p>
          <Button onClick={() => addEvents.mutate()} disabled={addEvents.isPending}>
            {addEvents.isPending ? 'Adding demo events…' : 'Add demo events'}
          </Button>
          {addEvents.isPending && (
            <p role="status" className="text-sm text-slate-600">
              Adding events to the demo wells. This can take up to a minute; stay on this page.
            </p>
          )}
        </div>
      )}

      {addPartners.isSuccess && (
        <div className="mb-6 rounded-md border border-emerald-200 bg-emerald-50 px-4 py-3 text-sm text-emerald-900">
          <p role="status">
            Every demo well now lists its partners on its Overview; two wells add up to more than 100%, to show the warning. About a
            fifth of the producing wells have quarterly targets on their Production tab.
          </p>
          <Link to="/reports/$key" params={{ key: 'production-against-target' }} className="font-medium underline">
            Open production against target
          </Link>
        </div>
      )}

      {canAddPartners && (
        <div className="mb-6 space-y-3 rounded-md border border-slate-200 bg-white px-4 py-4">
          <p className="text-sm text-slate-700">
            These demo wells were loaded before wells had partners and targets. You can add them now: a dozen partners, one to three
            in each demo well, and quarterly targets on about a fifth of the producing wells. Only the demo wells are touched.
          </p>
          <Button onClick={() => addPartners.mutate()} disabled={addPartners.isPending}>
            {addPartners.isPending ? 'Adding demo partners and targets…' : 'Add demo partners and targets'}
          </Button>
          {addPartners.isPending && (
            <p role="status" className="text-sm text-slate-600">
              Adding partners and targets to the demo wells. This can take up to a minute; stay on this page.
            </p>
          )}
        </div>
      )}

      {addDrilling.isSuccess && (
        <div className="mb-6 rounded-md border border-emerald-200 bg-emerald-50 px-4 py-3 text-sm text-emerald-900">
          <p role="status">
            Two demo wells now have a drilling job on their Events tab: a daily report for each day with a time log, a mud check and
            the bits that ran, and costs by drilling class if you keep expense items.
          </p>
          <Link to="/reports/$key" params={{ key: 'drilling-days' }} className="font-medium underline">
            Open the drilling days report
          </Link>
        </div>
      )}

      {canAddDrilling && (
        <div className="mb-6 space-y-3 rounded-md border border-slate-200 bg-white px-4 py-4">
          <p className="text-sm text-slate-700">
            These demo wells were loaded before wells had drilling jobs. You can add two now: nine to twelve daily drilling reports
            each, with time logs, bits and, if you keep expense items, costs and an AFE. Only two demo wells are touched.
          </p>
          <Button onClick={() => addDrilling.mutate()} disabled={addDrilling.isPending}>
            {addDrilling.isPending ? 'Adding demo drilling jobs…' : 'Add demo drilling jobs'}
          </Button>
          {addDrilling.isPending && (
            <p role="status" className="text-sm text-slate-600">
              Adding drilling jobs to two demo wells. This can take up to a minute; stay on this page.
            </p>
          )}
        </div>
      )}

      {addUnits.isSuccess && (
        <div className="mb-6 rounded-md border border-emerald-200 bg-emerald-50 px-4 py-3 text-sm text-emerald-900">
          <p role="status">
            Every third demo well now has a pumping unit and motor, most with one to three inspections. A few have a part found Fair or Poor, and a few are
            due.
          </p>
          <Link to="/reports/$key" params={{ key: 'pumping-units' }} className="font-medium underline">
            Open the pumping units report
          </Link>
        </div>
      )}

      {canAddUnits && (
        <div className="mb-6 space-y-3 rounded-md border border-slate-200 bg-white px-4 py-4">
          <p className="text-sm text-slate-700">
            These demo wells were loaded before pumping units. You can add them now: a made-up unit and motor on every third demo well, with up to three
            inspections each. Makers and sizes are invented.
          </p>
          <Button onClick={() => addUnits.mutate()} disabled={addUnits.isPending}>
            {addUnits.isPending ? 'Adding demo pumping units…' : 'Add demo pumping units'}
          </Button>
        </div>
      )}

      {addRegulatory.isSuccess && (
        <div className="mb-6 rounded-md border border-emerald-200 bg-emerald-50 px-4 py-3 text-sm text-emerald-900">
          <p role="status">
            The demo wells are ready for the monthly regulatory statement: the demo meter types and run ticket dispositions have disposition codes,
            and the demo leases a made-up district and regulatory ID.
          </p>
          <Link to="/reports/regulatory" className="font-medium underline">
            Open the regulatory month
          </Link>
        </div>
      )}

      {canAddRegulatory && (
        <div className="mb-6 space-y-3 rounded-md border border-slate-200 bg-white px-4 py-4">
          <p className="text-sm text-slate-700">
            These demo wells were loaded before the monthly regulatory statement. You can make them ready for it now: disposition codes on the demo meter
            types and run ticket dispositions, and a made-up district, regulatory ID and commingle permit where a demo lease or battery has none. Nothing
            you have set yourself is changed.
          </p>
          <Button onClick={() => addRegulatory.mutate()} disabled={addRegulatory.isPending}>
            {addRegulatory.isPending ? 'Adding demo regulatory setup…' : 'Add demo regulatory setup'}
          </Button>
        </div>
      )}

      {addCosts.isSuccess && (
        <div className="mb-6 rounded-md border border-emerald-200 bg-emerald-50 px-4 py-3 text-sm text-emerald-900">
          <p role="status">
            The demo rig jobs now have costs, about a dozen of them an AFE, two of them overspent. Open a job from a well&rsquo;s
            Events tab to see its costs; you need the Job costs permission.
          </p>
          <Link to="/reports/$key" params={{ key: 'job-cost-summary' }} className="font-medium underline">
            Open the job cost summary
          </Link>
        </div>
      )}

      {canAddCosts && (
        <div className="mb-6 space-y-3 rounded-md border border-slate-200 bg-white px-4 py-4">
          <p className="text-sm text-slate-700">
            These demo wells were loaded before jobs had costs. You can add them now: three to six cost lines on each day of every
            rig job, about a dozen AFEs of which two are overspent, and three service companies. Only the demo wells&rsquo; events
            are touched.
          </p>
          <Button onClick={() => addCosts.mutate()} disabled={addCosts.isPending}>
            {addCosts.isPending ? 'Adding demo job costs…' : 'Add demo job costs'}
          </Button>
          {addCosts.isPending && (
            <p role="status" className="text-sm text-slate-600">
              Adding costs to the demo rig jobs. This can take up to a minute; stay on this page.
            </p>
          )}
        </div>
      )}

      {addSurveys.isSuccess && (
        <div className="mb-6 rounded-md border border-emerald-200 bg-emerald-50 px-4 py-3 text-sm text-emerald-900">
          <p role="status">
            A few demo wells now have directional surveys. Start with Mesa Verde Unit # 2H: its Surveys tab, and &ldquo;Along the
            path&rdquo; on its Schematic tab.
          </p>
          <Link to="/wells" className="font-medium underline">
            Open the well list
          </Link>
        </div>
      )}

      {canAddSurveys && (
        <div className="mb-6 space-y-3 rounded-md border border-slate-200 bg-white px-4 py-4">
          <p className="text-sm text-slate-700">
            These demo wells were loaded before wells had directional surveys. You can add surveys to a few of them now: two
            horizontal wells, a sidetrack, a deviated well and one surveyed for inclination only. Only the demo wells are touched.
          </p>
          <Button onClick={() => addSurveys.mutate()} disabled={addSurveys.isPending}>
            {addSurveys.isPending ? 'Adding demo surveys…' : 'Add demo surveys'}
          </Button>
          {addSurveys.isPending && (
            <p role="status" className="text-sm text-slate-600">
              Adding surveys to the demo wells. This takes a few seconds; stay on this page.
            </p>
          )}
        </div>
      )}

      {addTests.isSuccess && (
        <div className="mb-6 rounded-md border border-emerald-200 bg-emerald-50 px-4 py-3 text-sm text-emerald-900">
          <p role="status">The demo wells now have a year of well tests and ninety days of injection readings.</p>
          <Link to="/gauging/tests" className="font-medium underline">
            Open well tests
          </Link>{' '}
          ·{' '}
          <Link to="/gauging/injection" className="font-medium underline">
            Open the injection sheet
          </Link>
        </div>
      )}

      {canAddTests && (
        <div className="mb-6 space-y-3 rounded-md border border-slate-200 bg-white px-4 py-4">
          <p className="text-sm text-slate-700">
            These demo wells were loaded before wells had tests and injection readings. You can add a year of monthly well tests to the
            producing wells and ninety days of meter readings to the injection wells now. Only the demo wells are touched.
          </p>
          <Button onClick={() => addTests.mutate()} disabled={addTests.isPending}>
            {addTests.isPending ? 'Adding demo tests and injection…' : 'Add demo tests and injection'}
          </Button>
          {addTests.isPending && (
            <p role="status" className="text-sm text-slate-600">
              Adding a year of well tests and ninety days of injection readings to the demo wells. This can take up to a minute; stay
              on this page.
            </p>
          )}
        </div>
      )}

      {addDetail.isSuccess && (
        <div className="rounded-md border border-emerald-200 bg-emerald-50 px-4 py-3 text-sm text-emerald-900">
          <p role="status">The demo wells now have downhole records.</p>
          {showcaseWell.data ? (
            <Link to="/wells/$wellId/strings" params={{ wellId: showcaseWell.data }} className="font-medium underline">
              Open {showcase.lease} # {showcase.wellNumber} on its Strings tab
            </Link>
          ) : (
            <Link to="/wells" className="font-medium underline">
              Open the well list
            </Link>
          )}
        </div>
      )}

      {canAddDetail && (
        <div className="mb-6 space-y-3 rounded-md border border-slate-200 bg-white px-4 py-4">
          <p className="text-sm text-slate-700">
            These demo wells were loaded before wells had downhole records. You can add casing, tubing, rods, cement, perforations
            and plugs to them now. Only the demo wells are touched.
          </p>
          <Button onClick={() => addDetail.mutate()} disabled={addDetail.isPending}>
            {addDetail.isPending ? 'Adding demo well detail…' : 'Add demo well detail'}
          </Button>
          {addDetail.isPending && (
            <p role="status" className="text-sm text-slate-600">
              Adding downhole records to the demo wells. This can take up to a minute; stay on this page.
            </p>
          )}
        </div>
      )}

      {!load.isSuccess && status.data?.canLoad && (
        <div className="space-y-3">
          <Button onClick={() => load.mutate()} disabled={load.isPending}>
            {load.isPending ? 'Loading demo data…' : 'Load demo data'}
          </Button>
          {load.isPending && (
            <p role="status" className="text-sm text-slate-600">
              Creating 300 wells, their downhole records, the batteries&rsquo; gauging, well tests and injection. This can take a few
              minutes; stay on this page.
            </p>
          )}
        </div>
      )}

      {!load.isSuccess && !addDetail.isSuccess && status.data && !status.data.canLoad && (
        <p className="rounded-md border border-slate-200 bg-white px-4 py-3 text-sm text-slate-700">
          This tenant already has {status.data.wellCount.toLocaleString('en-US')} {status.data.wellCount === 1 ? 'well' : 'wells'}. Demo
          data can only be loaded while there are none, so that it never mixes with real records.
        </p>
      )}
    </div>
  )
}
