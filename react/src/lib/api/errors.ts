import { ApiError } from './client'

/**
 * The form field a server refusal is about, so its message can be shown beside that field.
 * The message itself comes from the server, already written for the user.
 */
const fieldByCode: Record<string, string> = {
  'WellStrap:Lists:DuplicateName': 'name',
  'WellStrap:Lists:DuplicateCode': 'code',
  'WellStrap:Operators:DuplicateName': 'name',
  'WellStrap:JobCosts:DuplicateName': 'name',
  'WellStrap:Partners:DuplicateName': 'name',
  'WellStrap:Drilling:DuplicateOperationName': 'name',
  'WellStrap:Regulatory:DuplicateCode': 'code',
  'WellStrap:PumpingUnit:TakenOffBeforeSetOn': 'takenOff',
  'WellStrap:PumpingUnit:AnotherUnitStands': 'setOn',
  'WellStrap:PumpingUnit:InspectionsOutside': 'takenOff',
  'WellStrap:PumpingUnit:TooManyStrokes': 'strokes',
  'WellStrap:PumpingUnit:StrokeOutOfRange': 'strokes',
  'WellStrap:PumpingUnit:StrokeNotOffered': 'strokeInUse',
  'WellStrap:PumpingUnit:YearOutOfRange': 'yearBuilt',
  'WellStrap:PumpingUnit:InspectionOutsideUnit': 'date',
  'WellStrap:PumpingUnit:InspectionInFuture': 'date',
  'WellStrap:PumpingUnit:InspectionDateTaken': 'date',
  'WellStrap:PumpingUnit:PercentOutOfRange': 'runTimePercent',
  'WellStrap:Leases:DuplicateName': 'name',
  'WellStrap:Batteries:DuplicateName': 'name',
  'WellStrap:Wells:InvalidApiNumber': 'apiNumber',
  'WellStrap:Wells:DuplicateApiNumber': 'apiNumber',
  'WellStrap:Wells:DuplicateWellNumber': 'wellNumber',
  'WellStrap:Wells:InvalidState': 'state',
  'WellStrap:Wells:CoordinatesIncomplete': 'latitude',
  'WellStrap:Wells:CoordinatesOutOfRange': 'latitude',
  'WellStrap:Wells:PlugBackBelowTotalDepth': 'plugBackDepth',
  'WellStrap:Completions:DuplicateEffectiveDate': 'effectiveDate',
  'WellStrap:Completions:FutureEffectiveDate': 'effectiveDate',
  'WellStrap:Completions:InterestOutOfRange': 'workingInterest',
  'WellStrap:Wellbores:ParentNotInThisWell': 'parentWellboreId',
  'WellStrap:Wellbores:ParentIsItself': 'parentWellboreId',
  'WellStrap:Wellbores:ParentLoop': 'parentWellboreId',
  'WellStrap:Strings:PulledBeforeRun': 'pulledDate',
  'WellStrap:Strings:InsideDiameterNotSmaller': 'insideDiameter',
  'WellStrap:Strings:InvalidQuantity': 'quantity',
  'WellStrap:Strings:InvalidLength': 'length',
  'WellStrap:Strings:InvalidWeight': 'weight',
  'WellStrap:Hole:BottomNotBelowTop': 'bottom',
  'WellStrap:Hole:Overlap': 'top',
  'WellStrap:Cement:BottomNotBelowTop': 'bottom',
  'WellStrap:Cement:StringNotCasing': 'stringId',
  'WellStrap:Perforations:BottomAboveTop': 'bottom',
  'WellStrap:Perforations:ClosedBeforeOpened': 'closedDate',
  'WellStrap:Plugs:BottomAboveTop': 'bottom',
  'WellStrap:Plugs:RemovedBeforeSet': 'removedDate',
  'WellStrap:Formations:Duplicate': 'formationId',
  'WellStrap:Formations:BottomAboveTop': 'bottom',
  'WellStrap:FluidLevels:Duplicate': 'date',
  'WellStrap:Gauging:TankNameInUse': 'name',
  'WellStrap:Gauging:MeterNameInUse': 'name',
  'WellStrap:Gauging:InvalidFactor': 'barrelsPerInch',
  'WellStrap:Gauging:CloseAfterToday': 'closedThrough',
  'WellStrap:WellTests:InvalidHours': 'testHours',
  'WellStrap:WellTests:GasInjectedNeedsHours': 'gasInjected',
}

export function errorField(error: unknown): string | undefined {
  return error instanceof ApiError && error.code ? fieldByCode[error.code] : undefined
}

export function errorText(error: unknown): string {
  return error instanceof Error ? error.message : 'Something went wrong.'
}
