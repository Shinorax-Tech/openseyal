import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { usePermissions } from '@/hooks/usePermissions';
import { employeeTarget } from '@/lib/access/permissions';
import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import { useSeyalFeaturesIdentityProfileGetMeEndpoint } from '@/api/endpoints/identity-access/identity-access';
import { loadOnboardingReferenceOptions, useOnboardingOptions } from './onboarding/options';
import { OptionSelect } from './onboarding/OptionSelect';
import { useEffect, useState } from 'react';
import { isAxiosError } from 'axios';
import { format } from 'date-fns';
import {
  AlertCircle,
  Building2,
  Briefcase,
  CalendarDays,
  Clock,
  MapPin,
} from '@/components/ui/icons';
import { useQueryClient } from '@tanstack/react-query';
import {
  DialogBody,
  DialogGrid,
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { Button } from '@/components/ui/button';
import { Label } from '@/components/ui/label';
import { SearchSelect } from '@/components/common/SearchSelect';
import {
  useSeyalFeaturesCoreHROrganizationsGetOrganizationEndpoint,
  useSeyalFeaturesCoreHREmployeesCreateEmployeeTransferEndpoint,
  useSeyalFeaturesCoreHREmployeesGetEmployeeAssignmentsEndpoint,
  useSeyalFeaturesCoreHREmployeesUpdateInitialEmployeeAssignmentEndpoint,
  seyalFeaturesCoreHREmployeesCancelEmployeeTransferEndpoint,
} from '@/api/endpoints/core-hr/core-hr';
import { getErrorMessage } from '@/lib/errorUtils';
import { GridifyQueryBuilder, ConditionalOperator } from '@/lib/gridify';
import { toast } from '@/components/ui/toast';
import type { SeyalFeaturesCoreHREmployeesEmployeeResponse } from '@/api/models/seyalFeaturesCoreHREmployeesEmployeeResponse';

import { DatePicker } from '@/components/common/DatePicker';

const { loadBranchOptions, loadDepartmentOptions } = createLookupLoaders(
  LookupContext.EmployeeTarget,
);

interface EmployeeTransferModalProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  employee: SeyalFeaturesCoreHREmployeesEmployeeResponse | null;
  onSuccess?: () => void;
}

export function EmployeeTransferModal({
  open,
  onOpenChange,
  employee,
  onSuccess,
}: EmployeeTransferModalProps) {
  const permissions = usePermissions();
  const access = employee
    ? permissions.check(
        'employees.manage',
        employeeTarget(employee, permissions.profile?.employeeId),
      )
    : permissions.check('employees.manage', {});

  const queryClient = useQueryClient();
  const profile = useSeyalFeaturesIdentityProfileGetMeEndpoint();
  const organization = useSeyalFeaturesCoreHROrganizationsGetOrganizationEndpoint(
    profile.data?.organizationId || '',
    {
      query: { enabled: open && Boolean(profile.data?.organizationId) },
    },
  );
  const today = organization.data?.timezone
    ? new Intl.DateTimeFormat('en-CA', {
        timeZone: organization.data.timezone,
        year: 'numeric',
        month: '2-digit',
        day: '2-digit',
      }).format(new Date())
    : null;
  const canCorrectDate = Boolean(today && employee?.joinedAt && employee.joinedAt >= today);

  const [mode, setMode] = useState<'transfer' | 'initial'>('transfer');
  const [cancellingId, setCancellingId] = useState<string | null>(null);
  const [branchId, setBranchId] = useState<string | null>(null);
  const [departmentId, setDepartmentId] = useState<string | null>(null);
  const [designationId, setDesignationId] = useState<string | null>(null);
  const [shiftId, setShiftId] = useState<string | null>(null);
  const [workWeekProfileId, setWorkWeekProfileId] = useState<string | null>(null);
  const [effectiveFrom, setEffectiveFrom] = useState('');
  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const assignments = useSeyalFeaturesCoreHREmployeesGetEmployeeAssignmentsEndpoint(
    employee?.id ?? '',
    { page: 1, pageSize: 50, orderBy: 'effectiveFrom desc' },
    { query: { enabled: open && Boolean(employee?.id) } },
  );
  const initialAssignment = useSeyalFeaturesCoreHREmployeesGetEmployeeAssignmentsEndpoint(
    employee?.id ?? '',
    new GridifyQueryBuilder()
      .addCondition('isInitial', ConditionalOperator.Equal, true)
      .and()
      .addCondition('cancelledAt', ConditionalOperator.Equal, '')
      .setPage(1)
      .setPageSize(1)
      .build(),
    { query: { enabled: open && Boolean(employee?.id) } },
  );
  const initial = initialAssignment.data?.data?.[0];
  const placement = mode === 'initial' ? initial : employee;
  const transferMutation = useSeyalFeaturesCoreHREmployeesCreateEmployeeTransferEndpoint({
    request: {
      headers: {
        'If-Match':
          assignments.data?.data?.[0]?.employeeConcurrencyToken ?? employee?.concurrencyToken,
      },
    },
  });
  const initialMutation = useSeyalFeaturesCoreHREmployeesUpdateInitialEmployeeAssignmentEndpoint({
    request: {
      headers: { 'If-Match': initial?.employeeConcurrencyToken ?? employee?.concurrencyToken },
    },
  });
  const isSaving = transferMutation.isPending || initialMutation.isPending;
  const correctionOptions = useOnboardingOptions(
    branchId || '',
    departmentId || '',
    effectiveFrom,
    open && mode === 'initial',
    { departmentId, designationId, shiftId, workWeekProfileId },
  );

  const refresh = () => {
    void queryClient.invalidateQueries({ queryKey: ['/api/v1/employees'] });
    void queryClient.invalidateQueries({ queryKey: [`/api/v1/employees/${employee?.id}`] });
    void queryClient.invalidateQueries({
      queryKey: [`/api/v1/employees/${employee?.id}/assignments`],
    });
    void queryClient.invalidateQueries({ queryKey: ['/api/v1/me'] });
  };

  useEffect(() => {
    if (open) setMode('transfer');
  }, [open, employee?.id]);

  useEffect(() => {
    setErrorMessage(null);
  }, [open, employee?.id, mode]);

  const initialEffectiveFrom =
    mode === 'initial' ? initial?.effectiveFrom || employee?.joinedAt || '' : '';

  useEffect(() => {
    if (!open || !employee) return;
    setBranchId(placement?.branchId || null);
    setDepartmentId(placement?.departmentId || null);
    setDesignationId(placement?.designationId || null);
    setShiftId(placement?.shiftId || null);
    setWorkWeekProfileId(placement?.workWeekProfileId || null);
    setEffectiveFrom(initialEffectiveFrom);
  }, [open, employee, mode, placement, initialEffectiveFrom]);

  const handleBranchChange = (value: string | null) => {
    if (value !== branchId) {
      setBranchId(value);
      setDepartmentId(null);
      setDesignationId(null);
      setShiftId(null);
      setWorkWeekProfileId(null);
    }
  };

  const handleDepartmentChange = (value: string | null) => {
    if (value !== departmentId) {
      setDepartmentId(value);
      setDesignationId(null);
    }
  };

  const handleSubmit = async (event: React.FormEvent) => {
    event.preventDefault();
    if (!access.allowed) return;
    if (!employee?.id) return;
    if (!branchId) {
      setErrorMessage('Select a branch before saving.');
      return;
    }
    if (
      mode === 'initial' &&
      (!canCorrectDate ||
        !effectiveFrom ||
        (today && effectiveFrom < today) ||
        !departmentId ||
        !designationId ||
        !shiftId ||
        !workWeekProfileId)
    ) {
      setErrorMessage(
        'Corrections need a joining date of today or later and a complete initial assignment.',
      );
      return;
    }

    setErrorMessage(null);
    try {
      const data = { branchId, departmentId, designationId, shiftId, workWeekProfileId };
      if (mode === 'initial') {
        await initialMutation.mutateAsync({
          id: employee.id,
          data: { ...data, joinedAt: effectiveFrom },
        });
      } else {
        await transferMutation.mutateAsync({
          id: employee.id,
          data: { ...data, ...(effectiveFrom ? { effectiveFrom } : {}) },
        });
      }
      refresh();
      toast.add({
        title: mode === 'initial' ? 'Initial assignment updated' : 'Transfer saved',
        type: 'success',
      });
      onSuccess?.();
      onOpenChange(false);
    } catch (error: unknown) {
      if (isAxiosError(error) && error.response?.status === 412) {
        refresh();
        setErrorMessage('This record was modified by another administrator. Please refresh.');
      } else {
        setErrorMessage(getErrorMessage(error, 'Could not save the assignment.'));
      }
    }
  };

  const fullName =
    [employee?.firstName, employee?.lastName].filter(Boolean).join(' ') || 'Employee';

  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty:
      mode !== 'transfer' ||
      branchId !== (placement?.branchId || null) ||
      departmentId !== (placement?.departmentId || null) ||
      designationId !== (placement?.designationId || null) ||
      shiftId !== (placement?.shiftId || null) ||
      workWeekProfileId !== (placement?.workWeekProfileId || null) ||
      effectiveFrom !== initialEffectiveFrom,
    disabled: isSaving,
    onClose: () => onOpenChange(false),
    active: open,
  });
  return (
    <Dialog open={open} onOpenChange={handleOpenChange}>
      <DialogContent layout="two-column">
        <DialogHeader>
          <DialogTitle>
            {mode === 'initial' ? 'Edit initial assignment' : 'Transfer Employee'}
          </DialogTitle>
          <DialogDescription>
            {mode === 'initial'
              ? `Correct joining details for ${fullName} before their first workday. Only employees with no recorded work history are eligible.`
              : `Schedule a placement and schedule change for ${fullName}.`}
          </DialogDescription>
        </DialogHeader>
        <DialogBody>
          <div className="flex gap-2">
            <Button
              access={access}
              type="button"
              variant={mode === 'transfer' ? 'secondary' : 'outline'}
              disabled={isSaving || Boolean(cancellingId)}
              onClick={() => setMode('transfer')}
            >
              New transfer
            </Button>
            <Button
              type="button"
              variant={mode === 'initial' ? 'secondary' : 'outline'}
              disabled={
                isSaving ||
                Boolean(cancellingId) ||
                initialAssignment.isFetching ||
                initialAssignment.isError ||
                !canCorrectDate
              }
              onClick={() => setMode('initial')}
            >
              Correct joining details
            </Button>
          </div>
          <p className="text-xs text-muted-foreground">
            Joining details can be corrected on or before the start date, only while there is no
            attendance, leave, timesheet, or payroll history. Use a transfer for later changes.
          </p>
          {initialAssignment.isError && (
            <p className="text-xs text-destructive">
              Could not load the initial assignment.{' '}
              <button type="button" onClick={() => void initialAssignment.refetch()}>
                Retry
              </button>
            </p>
          )}
          {errorMessage && (
            <div className="flex items-start gap-2 rounded-lg border border-destructive/20 bg-destructive/10 p-3 text-xs text-destructive">
              <AlertCircle className="size-4 shrink-0" />
              <span>{errorMessage}</span>
            </div>
          )}

          <form id="employee-transfer-form" onSubmit={handleSubmit} className="space-y-4">
            <div className="flex flex-col gap-1.5">
              <Label className="text-xs font-semibold">
                {mode === 'initial' ? 'Joining date' : 'Effective date'}
              </Label>
              <DatePicker
                value={effectiveFrom}
                onChange={(value) => setEffectiveFrom(value || '')}
                placeholder={mode === 'initial' ? 'Select joining date' : 'Today'}
                clearable={mode !== 'initial'}
              />
            </div>
            <div className="flex flex-col gap-1.5">
              <Label className="text-xs font-semibold">Office Location / Branch</Label>
              <SearchSelect
                value={branchId}
                onValueChange={handleBranchChange}
                loadOptions={loadBranchOptions}
                initialOption={
                  placement?.branchId
                    ? {
                        value: placement.branchId,
                        label: placement.branchName || 'Selected branch',
                      }
                    : null
                }
                placeholder="Select an office branch..."
                icon={MapPin}
                clearable={false}
              />
            </div>
            {mode === 'initial' ? (
              <>
                {correctionOptions.isFetching && (
                  <p className="text-xs text-muted-foreground">Loading eligible assignments…</p>
                )}
                {correctionOptions.isError && (
                  <p role="alert" className="text-xs text-destructive">
                    {getErrorMessage(
                      correctionOptions.error,
                      'Could not load eligible assignments.',
                    )}{' '}
                    <Button
                      type="button"
                      variant="link"
                      onClick={() => void correctionOptions.refetch()}
                    >
                      Retry
                    </Button>
                  </p>
                )}
                <DialogGrid columns={2} className="gap-4">
                  {(
                    [
                      ['Department', departmentId, setDepartmentId, 'departments'],
                      ['Designation', designationId, setDesignationId, 'designations'],
                      ['Shift', shiftId, setShiftId, 'shifts'],
                      [
                        'Work week profile',
                        workWeekProfileId,
                        setWorkWeekProfileId,
                        'workWeekProfiles',
                      ],
                    ] as const
                  ).map(([label, value, setter, collection]) => (
                    <OptionSelect
                      key={collection}
                      label={label}
                      value={value || ''}
                      onChange={(next) => {
                        setter(next);
                        if (collection === 'departments') setDesignationId(null);
                      }}
                      loadOptions={(search, signal) =>
                        loadOnboardingReferenceOptions(
                          collection,
                          { branchId: branchId || '', departmentId },
                          search,
                          signal,
                        )
                      }
                      options={(correctionOptions.data?.[collection]?.data ?? []).map((item) => ({
                        value: item.id!,
                        label: item.name || label,
                      }))}
                      disabled={
                        isSaving ||
                        correctionOptions.isFetching ||
                        correctionOptions.isError ||
                        !branchId ||
                        (collection === 'designations' && !departmentId)
                      }
                    />
                  ))}
                </DialogGrid>
              </>
            ) : (
              <>
                <DialogGrid columns={2} className="gap-4">
                  <div className="flex flex-col gap-1.5">
                    <Label className="text-xs font-semibold">Department</Label>
                    <SearchSelect
                      value={departmentId}
                      onValueChange={handleDepartmentChange}
                      loadOptions={(query, signal) =>
                        loadDepartmentOptions(query, signal, branchId)
                      }
                      initialOption={
                        placement?.departmentId
                          ? {
                              value: placement.departmentId,
                              label: placement.departmentName || 'Selected department',
                            }
                          : null
                      }
                      disabled={!branchId}
                      placeholder={branchId ? 'Unassigned Department' : 'Select branch first'}
                      defaultOption={{ value: null, label: 'Unassigned Department' }}
                      searchPlaceholder="Search departments in this branch..."
                      icon={Building2}
                    />
                  </div>
                  <div className="flex flex-col gap-1.5">
                    <Label className="text-xs font-semibold">Designation / Job Title</Label>
                    <SearchSelect
                      value={designationId}
                      onValueChange={setDesignationId}
                      loadOptions={(query, signal) =>
                        loadOnboardingReferenceOptions(
                          'designations',
                          { branchId: branchId || '', departmentId, joinedAt: employee?.joinedAt },
                          query,
                          signal,
                        )
                      }
                      initialOption={
                        placement?.designationId
                          ? {
                              value: placement.designationId,
                              label: placement.designationTitle || 'Selected designation',
                            }
                          : null
                      }
                      disabled={!departmentId}
                      placeholder={
                        departmentId ? 'Unassigned Designation' : 'Select department first'
                      }
                      defaultOption={{ value: null, label: 'Unassigned Designation' }}
                      searchPlaceholder="Search roles in this department..."
                      icon={Briefcase}
                    />
                  </div>
                </DialogGrid>
                <div className="flex flex-col gap-1.5">
                  <Label className="text-xs font-semibold">Assigned Shift Schedule</Label>
                  <SearchSelect
                    value={shiftId}
                    onValueChange={setShiftId}
                    disabled={!branchId}
                    loadOptions={(query, signal) =>
                      loadOnboardingReferenceOptions(
                        'shifts',
                        { branchId: branchId || '', departmentId, joinedAt: employee?.joinedAt },
                        query,
                        signal,
                      )
                    }
                    initialOption={
                      placement?.shiftId
                        ? {
                            value: placement.shiftId,
                            label: placement.shiftName || 'Selected shift',
                          }
                        : null
                    }
                    placeholder="Standard Shift"
                    searchPlaceholder="Search shifts..."
                    icon={Clock}
                  />
                </div>
                <div className="flex flex-col gap-1.5">
                  <Label className="text-xs font-semibold">Work-week Profile</Label>
                  <SearchSelect
                    value={workWeekProfileId}
                    onValueChange={setWorkWeekProfileId}
                    disabled={!branchId}
                    loadOptions={(query, signal) =>
                      loadOnboardingReferenceOptions(
                        'workWeekProfiles',
                        { branchId: branchId || '', departmentId, joinedAt: employee?.joinedAt },
                        query,
                        signal,
                      )
                    }
                    initialOption={
                      placement?.workWeekProfileId
                        ? {
                            value: placement.workWeekProfileId,
                            label: placement.workWeekProfileName || 'Assigned work-week profile',
                          }
                        : null
                    }
                    placeholder="Select work-week profile"
                    defaultOption={{ value: null, label: 'Use branch work-week profile' }}
                    searchPlaceholder="Search work-week profiles..."
                    icon={CalendarDays}
                  />
                </div>
              </>
            )}
          </form>

          <section className="space-y-2 border-t pt-4">
            <h3 className="text-sm font-semibold">Assignment history</h3>
            {(assignments.data?.data ?? []).map((assignment) => {
              const isFuture = Boolean(
                assignment.effectiveFrom &&
                assignment.effectiveFrom > format(new Date(), 'yyyy-MM-dd') &&
                !assignment.cancelledAt,
              );
              return (
                <div
                  key={assignment.id}
                  className="flex items-center justify-between gap-3 rounded-md border p-3 text-sm"
                >
                  <div>
                    <p className="font-medium">
                      {assignment.branchName} · {assignment.departmentName || 'No department'} ·{' '}
                      {assignment.designationTitle || 'No designation'}
                    </p>
                    <p className="text-xs text-muted-foreground">
                      {assignment.effectiveFrom} –{' '}
                      {assignment.effectiveTo || (isFuture ? 'Scheduled' : 'Current')}
                      {assignment.cancelledAt ? ' · Cancelled' : ''}
                      {assignment.isInitial ? ' · Initial assignment' : ''}
                    </p>
                  </div>
                  {assignment.canCancel && assignment.id ? (
                    <Button
                      access={access}
                      type="button"
                      variant="outline"
                      size="sm"
                      disabled={isSaving || Boolean(cancellingId)}
                      onClick={async () => {
                        setCancellingId(assignment.id!);
                        setErrorMessage(null);
                        try {
                          await seyalFeaturesCoreHREmployeesCancelEmployeeTransferEndpoint(
                            employee!.id!,
                            assignment.id!,
                            {
                              headers: {
                                'Idempotency-Key': crypto.randomUUID(),
                                'If-Match': assignment.employeeConcurrencyToken,
                              },
                            },
                          );
                          refresh();
                          toast.add({ title: 'Scheduled transfer cancelled', type: 'success' });
                        } catch (error) {
                          setErrorMessage(getErrorMessage(error, 'Could not cancel transfer.'));
                          if (isAxiosError(error) && error.response?.status === 412) refresh();
                        } finally {
                          setCancellingId(null);
                        }
                      }}
                    >
                      Cancel scheduled transfer
                    </Button>
                  ) : null}
                </div>
              );
            })}
            {!assignments.data?.data?.length ? (
              <p className="text-xs text-muted-foreground">No assignment history found.</p>
            ) : null}
          </section>
        </DialogBody>
        <DialogFooter>
          <Button type="button" variant="outline" onClick={requestClose}>
            Cancel
          </Button>
          <Button
            access={access}
            type="submit"
            form="employee-transfer-form"
            disabled={
              isSaving ||
              Boolean(cancellingId) ||
              (mode === 'initial' &&
                (!canCorrectDate ||
                  !departmentId ||
                  !designationId ||
                  !shiftId ||
                  !workWeekProfileId ||
                  correctionOptions.isFetching ||
                  correctionOptions.isError ||
                  initialAssignment.isFetching ||
                  initialAssignment.isError))
            }
          >
            {isSaving
              ? 'Saving…'
              : mode === 'initial'
                ? 'Save initial assignment'
                : 'Save Transfer'}
          </Button>
        </DialogFooter>
        {discardDialog}
      </DialogContent>
    </Dialog>
  );
}
