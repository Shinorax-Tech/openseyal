import { PageHeaderButton } from '@/components/common/PageHeaderButton';
import { GridifyPagination } from '@/components/common/GridifyPagination';
import {
  SeyalDomainEnumsLocationTrackingMode,
  SeyalDomainEnumsLocationPingInterval,
  SeyalDomainEnumsPublicHolidayType,
} from '@/api/models';
import { getErrorStatus } from '@/lib/errorUtils';
import { usePermissions } from '@/hooks/usePermissions';
import { useTabState } from '@/hooks/useTabState';
import { usePageSelection } from '@/hooks/usePageSelection';
import { AttendanceBulkActions } from './AttendanceBulkActions';
import { AttendancePolicyDialog } from './AttendancePolicyDialog';
import { AttendancePoliciesPanel } from './AttendancePoliciesPanel';
import { ShiftsPanel } from './ShiftsPanel';
import { PublicHolidaysPanel } from './PublicHolidaysPanel';
import { WorkWeeksPanel } from './WorkWeeksPanel';
import { AttendanceShiftDialog } from './AttendanceShiftDialog';
import { WorkWeekEditorDialog } from './WorkWeekEditorDialog';
import { PublicHolidayDialog } from './PublicHolidayDialog';
import React, { useState, useMemo, useEffect, useCallback } from 'react';
import { useSearchParams } from 'react-router-dom';
import { Plus, LayoutGrid, List } from '@/components/ui/icons';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { useQueryClient } from '@tanstack/react-query';
import {
  getSeyalFeaturesAttendancePoliciesGetAttendancePolicyEndpointQueryOptions,
  getSeyalFeaturesAttendancePublicHolidaysGetPublicHolidayEndpointQueryOptions,
  useSeyalFeaturesAttendancePoliciesGetAttendancePoliciesEndpoint,
  useSeyalFeaturesAttendancePoliciesCreateAttendancePolicyEndpoint,
  useSeyalFeaturesAttendancePoliciesUpdateAttendancePolicyEndpoint,
  useSeyalFeaturesAttendancePoliciesDeleteAttendancePolicyEndpoint,
  useSeyalFeaturesAttendancePoliciesRestoreAttendancePolicyEndpoint,
  getSeyalFeaturesAttendancePoliciesGetAttendancePoliciesEndpointQueryKey,
  useSeyalFeaturesAttendanceShiftsGetShiftsEndpoint,
  useSeyalFeaturesAttendanceShiftsCreateShiftEndpoint,
  useSeyalFeaturesAttendanceShiftsUpdateShiftEndpoint,
  useSeyalFeaturesAttendanceShiftsDeleteShiftEndpoint,
  useSeyalFeaturesAttendanceShiftsRestoreShiftEndpoint,
  getSeyalFeaturesAttendanceShiftsGetShiftsEndpointQueryKey,
  useSeyalFeaturesAttendanceWorkWeekProfilesGetWorkWeekProfilesEndpoint,
  useSeyalFeaturesAttendanceWorkWeekProfilesDeleteWorkWeekProfileEndpoint,
  useSeyalFeaturesAttendanceWorkWeekProfilesRestoreWorkWeekProfileEndpoint,
  useSeyalFeaturesAttendanceWorkWeekProfilesBatchDeleteWorkWeekProfileEndpoint,
  getSeyalFeaturesAttendanceWorkWeekProfilesGetWorkWeekProfilesEndpointQueryKey,
  useSeyalFeaturesAttendancePublicHolidaysGetPublicHolidaysEndpoint,
  useSeyalFeaturesAttendancePublicHolidaysCreatePublicHolidayEndpoint,
  useSeyalFeaturesAttendancePublicHolidaysUpdatePublicHolidayEndpoint,
  useSeyalFeaturesAttendancePublicHolidaysDeletePublicHolidayEndpoint,
  useSeyalFeaturesAttendancePublicHolidaysRestorePublicHolidayEndpoint,
  getSeyalFeaturesAttendancePublicHolidaysGetPublicHolidaysEndpointQueryKey,
} from '@/api/endpoints/attendance-shifts/attendance-shifts';
import { getFieldOptions } from '@/schema';
import { setConcurrencyToken } from '@/api/axios-client';
import { useDebounce } from '@/hooks/useDebounce';
import { ConfirmDialog } from '@/components/common/ConfirmDialog';
import { toast } from '@/components/ui/toast';
import { getErrorMessage } from '@/lib/errorUtils';
import { createResourceQueryBuilder, ConditionalOperator } from '@/lib/gridify';
import { FilterBar, IncludeDeletedToggle } from '@/components/common/filters';
import { WfhPoliciesTab } from './WfhPoliciesTab';
import { PageTabs } from '@/components/common/PageTabs';
import { PageHeader } from '@/components/common/PageHeader';
import { PageHeaderActionsProvider } from '@/components/common/PageHeaderActions';
import { ViewModeToggle } from '@/components/common/ViewModeToggle';
import { useAppStore } from '@/store';
import type {
  SeyalFeaturesAttendancePoliciesAttendancePolicyResponse,
  SeyalFeaturesAttendancePublicHolidaysPublicHolidayResponse,
  SeyalFeaturesAttendanceShiftsShiftResponse,
  SeyalFeaturesAttendanceWorkWeekProfilesWorkWeekProfileResponse,
} from '@/api/models';

type SubTabType = 'policies' | 'shifts' | 'work-weeks' | 'holidays' | 'wfh-policies';

export const PoliciesAndSchedulesTab: React.FC = () => {
  const queryClient = useQueryClient();
  const { canAny, check } = usePermissions();
  const canReadPolicies = canAny(['attendance.read', 'attendance.manage']);
  const canReadWfh = canAny(['attendance.read']);
  const canReadHolidays = canAny(['attendance.read', 'public_holidays.manage']);
  const [wfhActionsTarget, setWfhActionsTarget] = useState<HTMLDivElement | null>(null);
  const [searchParams, setSearchParams] = useSearchParams();
  const setViewMode = useAppStore((state) => state.setViewMode);
  const holidayViewMode = useAppStore(
    (state) => state.viewModes['attendance.public-holidays'] ?? 'list',
  );

  // Read subtab and filters from URL query params
  const subTab = useTabState<SubTabType>({
    storageKey: 'attendance-policies',
    tabs: canReadPolicies
      ? [
          'policies',
          'shifts',
          'work-weeks',
          ...(canReadHolidays ? ['holidays' as const] : []),
          ...(canReadWfh ? ['wfh-policies' as const] : []),
        ]
      : ['holidays'],
    defaultTab: canReadPolicies ? 'policies' : 'holidays',
  });

  const holidayBranchFilter = searchParams.get('branch') || 'all';
  const holidayPage = Math.max(1, Number(searchParams.get('holidayPage')) || 1);
  const holidayYear = searchParams.get('year') || String(new Date().getFullYear());
  const includeDeleted = searchParams.get('includeDeleted') === 'true';
  const shiftSearch = searchParams.get('shiftSearch') || '';
  const shiftBranchFilter = searchParams.get('shiftBranch') || 'all';
  const shiftPage = Number(searchParams.get('shiftPage') || '1');
  const shiftPageSize = Number(searchParams.get('shiftPageSize') || '20');
  const shiftOrderBy = searchParams.get('shiftOrderBy') || 'startTime asc';
  const [shiftSortField, shiftSortDirection] = shiftOrderBy.split(/\s+/);
  const workWeekSearch = searchParams.get('workWeekSearch') || '';
  const workWeekBranchFilter = searchParams.get('workWeekBranch') || 'all';
  const workWeekPage = Number(searchParams.get('workWeekPage') || '1');
  const workWeekPageSize = Number(searchParams.get('workWeekPageSize') || '20');

  // Debounced shift and work week search
  const [shiftSearchInput, setShiftSearchInput] = useState(shiftSearch);
  const debouncedShiftSearch = useDebounce(shiftSearchInput, 300);

  const updateParam = useCallback(
    (key: string, value: string | null) => {
      setSearchParams((prev) => {
        const next = new URLSearchParams(prev);
        if (['branch', 'year', 'includeDeleted'].includes(key)) next.delete('holidayPage');
        if (value && value !== 'all') {
          next.set(key, value);
        } else {
          next.delete(key);
        }
        return next;
      });
    },
    [setSearchParams],
  );

  useEffect(() => {
    setShiftSearchInput(shiftSearch);
  }, [shiftSearch]);

  useEffect(() => {
    if (debouncedShiftSearch !== shiftSearch) {
      updateParam('shiftSearch', debouncedShiftSearch || null);
      updateParam('shiftPage', '1');
    }
  }, [debouncedShiftSearch, shiftSearch, updateParam]);

  const [workWeekSearchInput, setWorkWeekSearchInput] = useState(workWeekSearch);
  const debouncedWorkWeekSearch = useDebounce(workWeekSearchInput, 300);

  useEffect(() => {
    setWorkWeekSearchInput(workWeekSearch);
  }, [workWeekSearch]);

  useEffect(() => {
    if (debouncedWorkWeekSearch !== workWeekSearch) {
      updateParam('workWeekSearch', debouncedWorkWeekSearch || null);
      updateParam('workWeekPage', '1');
    }
  }, [debouncedWorkWeekSearch, workWeekSearch, updateParam]);

  const setSubTab = (newTab: SubTabType) => {
    setSearchParams((prev) => {
      const next = new URLSearchParams(prev);
      next.set('tab', newTab);
      return next;
    });
  };

  const setHolidayBranchFilter = (branchId: string) => {
    updateParam('branch', branchId);
  };

  const setShiftBranchFilter = (branchId: string | null) => {
    setSearchParams((previous) => {
      const next = new URLSearchParams(previous);
      if (branchId && branchId !== 'all') next.set('shiftBranch', branchId);
      else next.delete('shiftBranch');
      next.set('shiftPage', '1');
      return next;
    });
  };

  const sortShifts = (field: string) => {
    setSearchParams((previous) => {
      const next = new URLSearchParams(previous);
      next.set(
        'shiftOrderBy',
        `${field} ${shiftSortField === field && shiftSortDirection === 'asc' ? 'desc' : 'asc'}`,
      );
      next.set('shiftPage', '1');
      return next;
    });
  };

  const setWorkWeekBranchFilter = (branchId: string | null) => {
    setSearchParams((previous) => {
      const next = new URLSearchParams(previous);
      if (branchId && branchId !== 'all') next.set('workWeekBranch', branchId);
      else next.delete('workWeekBranch');
      next.set('workWeekPage', '1');
      return next;
    });
  };

  // Schema options
  const trackingModeOptions = useMemo(
    () => getFieldOptions('AttendancePolicies', 'trackingMode'),
    [],
  );
  const pingIntervalOptions = useMemo(
    () => getFieldOptions('AttendancePolicies', 'pingInterval'),
    [],
  );
  const holidayTypeOptions = useMemo(() => getFieldOptions('PublicHolidays', 'type'), []);
  const defaultTrackingMode = trackingModeOptions[0]?.value || 'None';
  const defaultPingInterval = pingIntervalOptions[2]?.value || 'FifteenMinutes';

  // ==========================================
  // 1. POLICIES
  // ==========================================
  const { data: policiesData } = useSeyalFeaturesAttendancePoliciesGetAttendancePoliciesEndpoint(
    {
      page: 1,
      pageSize: 50,
      includeDeleted,
    },
    { query: { enabled: canReadPolicies && subTab === 'policies' } },
  );
  const createPolicyMutation = useSeyalFeaturesAttendancePoliciesCreateAttendancePolicyEndpoint();
  const updatePolicyMutation = useSeyalFeaturesAttendancePoliciesUpdateAttendancePolicyEndpoint();
  const deletePolicyMutation = useSeyalFeaturesAttendancePoliciesDeleteAttendancePolicyEndpoint();
  const restorePolicyMutation = useSeyalFeaturesAttendancePoliciesRestoreAttendancePolicyEndpoint();

  const handleRestorePolicy = async (
    policy: SeyalFeaturesAttendancePoliciesAttendancePolicyResponse,
  ) => {
    if (
      !check('attendance.manage', { branchId: policy.branchId, global: !policy.branchId }).allowed
    )
      return;
    if (!policy.id) return;
    if (policy.concurrencyToken) {
      setConcurrencyToken(policy.id, policy.concurrencyToken);
    }
    try {
      await restorePolicyMutation.mutateAsync({ id: policy.id });
      queryClient.invalidateQueries({
        queryKey: getSeyalFeaturesAttendancePoliciesGetAttendancePoliciesEndpointQueryKey(),
      });
      toast.add({ title: 'Success', description: 'Attendance policy restored.', type: 'success' });
    } catch (err: unknown) {
      toast.add({
        title: 'Restore failed',
        description: getErrorMessage(err, 'Failed to restore policy.'),
        type: 'error',
      });
    }
  };

  const [isPolicyModalOpen, setIsPolicyModalOpen] = useState(false);
  const [editingPolicy, setEditingPolicy] =
    useState<SeyalFeaturesAttendancePoliciesAttendancePolicyResponse | null>(null);
  const [policyBranchId, setPolicyBranchId] = useState<string>('');
  const [policyFullDayHours, setPolicyFullDayHours] = useState<number>(8);
  const [policyHalfDayHours, setPolicyHalfDayHours] = useState<number>(4);
  const [policyTrackingMode, setPolicyTrackingMode] = useState<string>(defaultTrackingMode);
  const [policyPingInterval, setPolicyPingInterval] = useState<string>(defaultPingInterval);
  const [policyAutoCheckout, setPolicyAutoCheckout] = useState<boolean>(false);
  const [policyError, setPolicyError] = useState<string | null>(null);
  const [operationError, setOperationError] = useState<string | null>(null);

  useEffect(() => {
    if (isPolicyModalOpen) {
      setPolicyBranchId(editingPolicy?.branchId || '');
      setPolicyFullDayHours(editingPolicy?.fullDayHours ?? 8);
      setPolicyHalfDayHours(editingPolicy?.halfDayHours ?? 4);
      setPolicyTrackingMode(editingPolicy?.trackingMode || defaultTrackingMode);
      setPolicyPingInterval(editingPolicy?.pingInterval || defaultPingInterval);
      setPolicyAutoCheckout(editingPolicy?.autoCheckoutOnMissingPings ?? false);
      setPolicyError(null);
    }
  }, [defaultPingInterval, defaultTrackingMode, isPolicyModalOpen, editingPolicy]);

  const handleTrackingModeChange = (mode: string) => {
    setPolicyTrackingMode(mode);
    if (mode !== 'Continuous') {
      setPolicyAutoCheckout(false);
    } else {
      setPolicyAutoCheckout(true);
    }
  };

  const policies = policiesData?.data || [];
  const defaultPolicy = policies.find((p) => p.isDefault || !p.branchId);
  const branchPolicies = policies.filter((p) => p.branchId && !p.isDefault);
  const handleDeletePolicy = async (
    policy: SeyalFeaturesAttendancePoliciesAttendancePolicyResponse,
  ) => {
    if (
      !check('attendance.manage', { branchId: policy.branchId, global: !policy.branchId }).allowed
    )
      return;
    if (!policy.id) return;
    if (policy.concurrencyToken) setConcurrencyToken(policy.id, policy.concurrencyToken);
    try {
      await deletePolicyMutation.mutateAsync({ id: policy.id });
      await queryClient.invalidateQueries({
        queryKey: getSeyalFeaturesAttendancePoliciesGetAttendancePoliciesEndpointQueryKey(),
      });
    } catch (err: unknown) {
      if (getErrorStatus(err) === 412) {
        await queryClient.invalidateQueries({
          queryKey: getSeyalFeaturesAttendancePoliciesGetAttendancePoliciesEndpointQueryKey(),
        });
        toast.add({
          title: 'Delete conflict',
          description: 'Policy was modified by another administrator. The list has been refreshed.',
          type: 'error',
        });
      } else
        toast.add({
          title: 'Delete failed',
          description: getErrorMessage(err, 'Failed to delete policy.'),
          type: 'error',
        });
    }
  };

  const handleCreatePolicy = async (e: React.SyntheticEvent<HTMLFormElement>) => {
    e.preventDefault();
    if (
      !check('attendance.manage', { branchId: policyBranchId || null, global: !policyBranchId })
        .allowed
    )
      return;
    setPolicyError(null);
    if (policyHalfDayHours >= policyFullDayHours) {
      setPolicyError('Half day hours must be strictly less than full day hours.');
      return;
    }

    const trackingMode = Object.values(SeyalDomainEnumsLocationTrackingMode).find(
      (value) => value === policyTrackingMode,
    );
    const isContinuous = trackingMode === 'Continuous';
    const pingInterval = isContinuous
      ? Object.values(SeyalDomainEnumsLocationPingInterval).find(
          (value) => value === policyPingInterval,
        )
      : null;
    if (!trackingMode || (isContinuous && !pingInterval)) {
      setPolicyError('Choose a valid tracking mode and update frequency.');
      return;
    }

    try {
      const data = {
        branchId: policyBranchId ? policyBranchId : null,
        fullDayHours: Number(policyFullDayHours),
        halfDayHours: Number(policyHalfDayHours),
        trackingMode,
        pingInterval,
        autoCheckoutOnMissingPings: isContinuous ? policyAutoCheckout : false,
        allowedPunchMethods:
          editingPolicy?.allowedPunchMethods ??
          // The API uses comma-separated flags; its generated enum lists individual values.
          (getFieldOptions('AttendancePolicies', 'allowedPunchMethods')
            .map((option) => option.value)
            .join(
              ', ',
            ) as SeyalFeaturesAttendancePoliciesAttendancePolicyResponse['allowedPunchMethods']),
        requireLocationVerification:
          editingPolicy?.requireLocationVerification ?? policyTrackingMode !== 'None',
        allowEmployeeRegularization: editingPolicy?.allowEmployeeRegularization ?? true,
      };
      if (editingPolicy?.id) {
        if (editingPolicy.concurrencyToken)
          setConcurrencyToken(editingPolicy.id, editingPolicy.concurrencyToken);
        await updatePolicyMutation.mutateAsync({ id: editingPolicy.id, data });
      } else await createPolicyMutation.mutateAsync({ data });

      queryClient.invalidateQueries({
        queryKey: getSeyalFeaturesAttendancePoliciesGetAttendancePoliciesEndpointQueryKey(),
      });
      setIsPolicyModalOpen(false);
      setEditingPolicy(null);
      toast.add({
        title: 'Success',
        description: `Attendance policy ${editingPolicy ? 'updated' : 'saved'}.`,
        type: 'success',
      });
    } catch (err: unknown) {
      if (getErrorStatus(err) === 412) {
        await queryClient.invalidateQueries({
          queryKey: getSeyalFeaturesAttendancePoliciesGetAttendancePoliciesEndpointQueryKey(),
        });
        setPolicyError(
          'Policy was modified by another administrator. The list has been refreshed; close and reopen this editor.',
        );
      } else setPolicyError(getErrorMessage(err, 'Failed to save attendance policy.'));
    }
  };

  // ==========================================
  // 2. SHIFTS
  // ==========================================
  const shiftsFilter = useMemo(() => {
    const builder = createResourceQueryBuilder('Shifts');
    let hasCondition = false;

    if (shiftSearch.trim()) {
      builder.addResourceCondition('name', ConditionalOperator.Contains, shiftSearch.trim(), false);
      hasCondition = true;
    }
    if (shiftBranchFilter !== 'all') {
      if (hasCondition) builder.and();
      builder.addResourceCondition('branchId', ConditionalOperator.Equal, shiftBranchFilter);
      hasCondition = true;
    }

    return hasCondition ? builder.build().filter : undefined;
  }, [shiftSearch, shiftBranchFilter]);

  const { data: shiftsData } = useSeyalFeaturesAttendanceShiftsGetShiftsEndpoint(
    {
      page: shiftPage,
      pageSize: shiftPageSize,
      filter: shiftsFilter,
      orderBy: shiftOrderBy,
      includeDeleted,
    },
    { query: { enabled: canReadPolicies && subTab === 'shifts' } },
  );
  const createShiftMutation = useSeyalFeaturesAttendanceShiftsCreateShiftEndpoint();
  const updateShiftMutation = useSeyalFeaturesAttendanceShiftsUpdateShiftEndpoint();
  const deleteShiftMutation = useSeyalFeaturesAttendanceShiftsDeleteShiftEndpoint();
  const restoreShiftMutation = useSeyalFeaturesAttendanceShiftsRestoreShiftEndpoint();

  const handleRestoreShift = async (shift: SeyalFeaturesAttendanceShiftsShiftResponse) => {
    if (!check('attendance.manage', { branchId: shift.branchId, global: !shift.branchId }).allowed)
      return;
    if (!shift.id) return;
    if (shift.concurrencyToken) {
      setConcurrencyToken(shift.id, shift.concurrencyToken);
    }
    try {
      await restoreShiftMutation.mutateAsync({ id: shift.id });
      queryClient.invalidateQueries({
        queryKey: getSeyalFeaturesAttendanceShiftsGetShiftsEndpointQueryKey(),
      });
      toast.add({ title: 'Success', description: 'Shift restored.', type: 'success' });
    } catch (err: unknown) {
      toast.add({
        title: 'Restore failed',
        description: getErrorMessage(err, 'Failed to restore shift.'),
        type: 'error',
      });
    }
  };

  const [isShiftModalOpen, setIsShiftModalOpen] = useState(false);
  const [editingShift, setEditingShift] =
    useState<SeyalFeaturesAttendanceShiftsShiftResponse | null>(null);
  const [shiftName, setShiftName] = useState('');
  const [shiftBranchId, setShiftBranchId] = useState('');
  const [shiftStart, setShiftStart] = useState('09:00:00');
  const [shiftEnd, setShiftEnd] = useState('18:00:00');
  const [shiftGrace, setShiftGrace] = useState(15);
  const [shiftFlexible, setShiftFlexible] = useState(false);
  const [shiftRemote, setShiftRemote] = useState(false);
  const [shiftError, setShiftError] = useState<string | null>(null);
  const [targetDeleteShift, setTargetDeleteShift] =
    useState<SeyalFeaturesAttendanceShiftsShiftResponse | null>(null);
  const [targetDeleteRecord, setTargetDeleteRecord] = useState<
    | { kind: 'policy'; item: SeyalFeaturesAttendancePoliciesAttendancePolicyResponse }
    | { kind: 'work-week'; item: SeyalFeaturesAttendanceWorkWeekProfilesWorkWeekProfileResponse }
    | { kind: 'holiday'; item: SeyalFeaturesAttendancePublicHolidaysPublicHolidayResponse }
    | null
  >(null);

  const shifts = shiftsData?.data || [];
  const shiftCount = shiftsData?.count || 0;

  const handleCreateShift = async (e: React.SyntheticEvent<HTMLFormElement>) => {
    e.preventDefault();
    if (
      !check('attendance.manage', { branchId: shiftBranchId || null, global: !shiftBranchId })
        .allowed
    )
      return;
    setShiftError(null);
    if (!shiftName.trim()) {
      setShiftError('Shift name is required.');
      return;
    }
    if (shiftGrace < 0 || shiftGrace > 120) {
      setShiftError('Grace period must be between 0 and 120 minutes.');
      return;
    }

    try {
      const data = {
        name: shiftName.trim(),
        branchId: shiftBranchId || null,
        startTime: shiftStart,
        endTime: shiftEnd,
        workingPeriods: shiftFlexible ? [] : (editingShift?.workingPeriods ?? []),
        expectedMinutes: editingShift?.expectedMinutes,
        checkoutGraceMinutes: editingShift?.checkoutGraceMinutes,
        maximumOpenMinutes: editingShift?.maximumOpenMinutes,
        gracePeriodMinutes: Number(shiftGrace),
        isFlexibleHours: shiftFlexible,
        isRemoteAllowed: shiftRemote,
      };
      if (editingShift?.id) {
        if (editingShift.concurrencyToken)
          setConcurrencyToken(editingShift.id, editingShift.concurrencyToken);
        await updateShiftMutation.mutateAsync({ id: editingShift.id, data });
      } else await createShiftMutation.mutateAsync({ data });

      queryClient.invalidateQueries({
        queryKey: getSeyalFeaturesAttendanceShiftsGetShiftsEndpointQueryKey(),
      });
      setIsShiftModalOpen(false);
      setShiftName('');
      setShiftBranchId('');
      setEditingShift(null);
      toast.add({
        title: 'Success',
        description: `Shift ${editingShift ? 'updated' : 'created'}.`,
        type: 'success',
      });
    } catch (err: unknown) {
      if (getErrorStatus(err) === 412) {
        await queryClient.invalidateQueries({
          queryKey: getSeyalFeaturesAttendanceShiftsGetShiftsEndpointQueryKey(),
        });
        setShiftError(
          'Shift was modified by another administrator. The list has been refreshed; close and reopen this editor.',
        );
      } else setShiftError(getErrorMessage(err, 'Failed to save shift.'));
    }
  };

  const handleDeleteShift = async (
    shiftId: string,
    employeeCount?: number,
    concurrencyToken?: string,
  ) => {
    if (employeeCount && employeeCount > 0) {
      setOperationError(
        `Cannot delete shift: ${employeeCount} active employee(s) are currently assigned.`,
      );
      return;
    }

    try {
      if (concurrencyToken) setConcurrencyToken(shiftId, concurrencyToken);
      await deleteShiftMutation.mutateAsync({ id: shiftId });
      queryClient.invalidateQueries({
        queryKey: getSeyalFeaturesAttendanceShiftsGetShiftsEndpointQueryKey(),
      });
      toast.add({ title: 'Success', description: 'Shift deleted.', type: 'success' });
    } catch (err: unknown) {
      if (getErrorStatus(err) === 412) {
        await queryClient.invalidateQueries({
          queryKey: getSeyalFeaturesAttendanceShiftsGetShiftsEndpointQueryKey(),
        });
        toast.add({
          title: 'Update conflict',
          description: 'Shift was modified by another administrator. The list has been refreshed.',
          type: 'error',
        });
        return;
      }
      toast.add({
        title: 'Delete failed',
        description: getErrorMessage(err, 'Failed to delete shift.'),
        type: 'error',
      });
    }
  };

  // ==========================================
  // 3. WORK WEEK PROFILES
  // ==========================================
  const workWeeksFilter = useMemo(() => {
    const builder = createResourceQueryBuilder('WorkWeekProfiles');
    let hasCondition = false;

    if (workWeekSearch.trim()) {
      builder.addResourceCondition(
        'name',
        ConditionalOperator.Contains,
        workWeekSearch.trim(),
        false,
      );
      hasCondition = true;
    }
    if (workWeekBranchFilter !== 'all') {
      if (hasCondition) builder.and();
      builder.addResourceCondition('branchId', ConditionalOperator.Equal, workWeekBranchFilter);
      hasCondition = true;
    }

    return hasCondition ? builder.build().filter : undefined;
  }, [workWeekSearch, workWeekBranchFilter]);

  const { data: workWeeksData } =
    useSeyalFeaturesAttendanceWorkWeekProfilesGetWorkWeekProfilesEndpoint(
      {
        page: workWeekPage,
        pageSize: workWeekPageSize,
        filter: workWeeksFilter,
        orderBy: 'name asc',
        includeDeleted,
      },
      { query: { enabled: canReadPolicies && subTab === 'work-weeks' } },
    );
  const deleteWorkWeekMutation =
    useSeyalFeaturesAttendanceWorkWeekProfilesDeleteWorkWeekProfileEndpoint();
  const restoreWorkWeekMutation =
    useSeyalFeaturesAttendanceWorkWeekProfilesRestoreWorkWeekProfileEndpoint();
  const batchDeleteWorkWeekMutation =
    useSeyalFeaturesAttendanceWorkWeekProfilesBatchDeleteWorkWeekProfileEndpoint();
  const workWeekSelection = usePageSelection(
    workWeeksData?.data ?? [],
    (profile) =>
      !profile.deletedAt &&
      Boolean(profile.concurrencyToken) &&
      check('attendance.manage', { branchId: profile.branchId, global: !profile.branchId }).allowed,
    JSON.stringify([subTab, workWeekPage, workWeekPageSize, workWeeksFilter, includeDeleted]),
  );
  const { selectedIds: selectedWorkWeekIds, setSelectedIds: setSelectedWorkWeekIds } =
    workWeekSelection;
  const [isBatchDeleteOpen, setIsBatchDeleteOpen] = useState(false);

  const handleRestoreWorkWeek = async (
    profile: SeyalFeaturesAttendanceWorkWeekProfilesWorkWeekProfileResponse,
  ) => {
    if (
      !check('attendance.manage', { branchId: profile.branchId, global: !profile.branchId }).allowed
    )
      return;
    if (!profile.id) return;
    if (profile.concurrencyToken) {
      setConcurrencyToken(profile.id, profile.concurrencyToken);
    }
    try {
      await restoreWorkWeekMutation.mutateAsync({ id: profile.id });
      queryClient.invalidateQueries({
        queryKey: getSeyalFeaturesAttendanceWorkWeekProfilesGetWorkWeekProfilesEndpointQueryKey(),
      });
      toast.add({ title: 'Success', description: 'Work week profile restored.', type: 'success' });
    } catch (err: unknown) {
      if (getErrorStatus(err) === 412) {
        await queryClient.invalidateQueries({
          queryKey: getSeyalFeaturesAttendanceWorkWeekProfilesGetWorkWeekProfilesEndpointQueryKey(),
        });
        toast.add({
          title: 'Update conflict',
          description:
            'Profile was modified by another administrator. The list has been refreshed.',
          type: 'error',
        });
        return;
      }
      toast.add({
        title: 'Restore failed',
        description: getErrorMessage(err, 'Failed to restore work week profile.'),
        type: 'error',
      });
    }
  };

  const handleDeleteWorkWeek = async (
    profile: SeyalFeaturesAttendanceWorkWeekProfilesWorkWeekProfileResponse,
  ) => {
    if (
      !check('attendance.manage', { branchId: profile.branchId, global: !profile.branchId }).allowed
    )
      return;
    if (!profile.id) return;
    if (profile.concurrencyToken) setConcurrencyToken(profile.id, profile.concurrencyToken);
    try {
      await deleteWorkWeekMutation.mutateAsync({ id: profile.id });
      await queryClient.invalidateQueries({
        queryKey: getSeyalFeaturesAttendanceWorkWeekProfilesGetWorkWeekProfilesEndpointQueryKey(),
      });
    } catch (err: unknown) {
      if (getErrorStatus(err) === 412)
        await queryClient.invalidateQueries({
          queryKey: getSeyalFeaturesAttendanceWorkWeekProfilesGetWorkWeekProfilesEndpointQueryKey(),
        });
      toast.add({
        title: 'Delete failed',
        description:
          getErrorStatus(err) === 412
            ? 'Profile was modified by another administrator. The list has been refreshed.'
            : getErrorMessage(err, 'Failed to delete profile.'),
        type: 'error',
      });
    }
  };

  const invalidateWorkWeekProfiles = () =>
    queryClient.invalidateQueries({
      queryKey: getSeyalFeaturesAttendanceWorkWeekProfilesGetWorkWeekProfilesEndpointQueryKey(),
    });

  const handleBatchDeleteWorkWeeks = async () => {
    const ids = [...selectedWorkWeekIds];
    const profiles = workWeekSelection.selectedRows;
    const items = ids.flatMap((id) => {
      const profile = profiles.find((item) => item.id === id);
      return profile?.concurrencyToken ? [{ id, ifMatch: profile.concurrencyToken }] : [];
    });
    if (items.length !== ids.length) {
      toast.add({
        title: 'Profiles need refreshing',
        description: 'Reload the work week profiles and select them again.',
        type: 'error',
      });
      await invalidateWorkWeekProfiles();
      return;
    }
    try {
      const result = await batchDeleteWorkWeekMutation.mutateAsync({
        data: { items },
      });
      await invalidateWorkWeekProfiles();
      const failed = result.failed?.length ?? 0;
      const failedIds = new Set(
        result.failed
          ?.map((failure) => ids[failure.index ?? -1])
          .filter((id): id is string => Boolean(id)) ?? [],
      );
      setSelectedWorkWeekIds(failedIds);
      toast.add({
        title: failed ? 'Profiles deleted with issues' : 'Profiles deleted',
        description: failed
          ? `${result.successful?.length ?? 0} deleted; ${failed} could not be deleted.`
          : `${ids.length} profiles deleted.`,
        type: failed ? 'error' : 'success',
      });
    } catch (error: unknown) {
      toast.add({
        title: 'Could not delete profiles',
        description: getErrorMessage(error),
        type: 'error',
      });
    }
  };

  const [isWorkWeekModalOpen, setIsWorkWeekModalOpen] = useState(false);

  // ==========================================
  // 4. PUBLIC HOLIDAYS
  // ==========================================
  const holidaysFilter = useMemo(() => {
    const builder = createResourceQueryBuilder('PublicHolidays');
    let hasCondition = false;
    const and = () => {
      if (hasCondition) builder.and();
      hasCondition = true;
    };
    if (holidayBranchFilter === 'organization') {
      builder.addResourceCondition('branchId', ConditionalOperator.Equal, 'null');
      hasCondition = true;
    } else if (holidayBranchFilter && holidayBranchFilter !== 'all') {
      builder.addResourceCondition('branchId', ConditionalOperator.Equal, holidayBranchFilter);
      hasCondition = true;
    }
    and();
    builder
      .startGroup()
      .addResourceCondition('date', ConditionalOperator.GreaterThanOrEqual, `${holidayYear}-01-01`)
      .and()
      .addResourceCondition('date', ConditionalOperator.LessThanOrEqual, `${holidayYear}-12-31`)
      .endGroup();
    return builder.build().filter;
  }, [holidayBranchFilter, holidayYear]);

  const { data: holidaysData } = useSeyalFeaturesAttendancePublicHolidaysGetPublicHolidaysEndpoint(
    {
      page: holidayPage,
      pageSize: 20,
      filter: holidaysFilter,
      orderBy: 'date asc',
      includeDeleted,
    },
    { query: { enabled: canReadHolidays && subTab === 'holidays' } },
  );
  const createHolidayMutation =
    useSeyalFeaturesAttendancePublicHolidaysCreatePublicHolidayEndpoint();
  const updateHolidayMutation =
    useSeyalFeaturesAttendancePublicHolidaysUpdatePublicHolidayEndpoint();
  const deleteHolidayMutation =
    useSeyalFeaturesAttendancePublicHolidaysDeletePublicHolidayEndpoint();
  const restoreHolidayMutation =
    useSeyalFeaturesAttendancePublicHolidaysRestorePublicHolidayEndpoint();

  const handleRestoreHoliday = async (
    holiday: SeyalFeaturesAttendancePublicHolidaysPublicHolidayResponse,
  ) => {
    if (
      !check('public_holidays.manage', { branchId: holiday.branchId, global: !holiday.branchId })
        .allowed
    )
      return;
    if (!holiday.id) return;
    if (holiday.concurrencyToken) {
      setConcurrencyToken(holiday.id, holiday.concurrencyToken);
    }
    try {
      await restoreHolidayMutation.mutateAsync({ id: holiday.id });
      queryClient.invalidateQueries({
        queryKey: getSeyalFeaturesAttendancePublicHolidaysGetPublicHolidaysEndpointQueryKey(),
      });
      toast.add({ title: 'Success', description: 'Public holiday restored.', type: 'success' });
    } catch (err: unknown) {
      if (getErrorStatus(err) === 412) {
        await queryClient.invalidateQueries({
          queryKey: getSeyalFeaturesAttendancePublicHolidaysGetPublicHolidaysEndpointQueryKey(),
        });
        toast.add({
          title: 'Update conflict',
          description:
            'Holiday was modified by another administrator. The list has been refreshed.',
          type: 'error',
        });
        return;
      }
      toast.add({
        title: 'Restore failed',
        description: getErrorMessage(err, 'Failed to restore public holiday.'),
        type: 'error',
      });
    }
  };

  const handleDeleteHoliday = async (
    holiday: SeyalFeaturesAttendancePublicHolidaysPublicHolidayResponse,
  ) => {
    if (
      !check('public_holidays.manage', { branchId: holiday.branchId, global: !holiday.branchId })
        .allowed
    )
      return;
    if (!holiday.id) return;
    if (holiday.concurrencyToken) setConcurrencyToken(holiday.id, holiday.concurrencyToken);
    try {
      await deleteHolidayMutation.mutateAsync({ id: holiday.id });
      await queryClient.invalidateQueries({
        queryKey: getSeyalFeaturesAttendancePublicHolidaysGetPublicHolidaysEndpointQueryKey(),
      });
    } catch (err: unknown) {
      if (getErrorStatus(err) === 412)
        await queryClient.invalidateQueries({
          queryKey: getSeyalFeaturesAttendancePublicHolidaysGetPublicHolidaysEndpointQueryKey(),
        });
      toast.add({
        title: 'Delete failed',
        description:
          getErrorStatus(err) === 412
            ? 'Holiday was modified by another administrator. The list has been refreshed.'
            : getErrorMessage(err, 'Failed to delete holiday.'),
        type: 'error',
      });
    }
  };

  const [isHolidayModalOpen, setIsHolidayModalOpen] = useState(false);
  const [editingHoliday, setEditingHoliday] =
    useState<SeyalFeaturesAttendancePublicHolidaysPublicHolidayResponse | null>(null);
  const [holidayName, setHolidayName] = useState('');
  const [defaultHolidayDate, setDefaultHolidayDate] = useState(() =>
    new Date().toISOString().slice(0, 10),
  );
  const [holidayDate, setHolidayDate] = useState(defaultHolidayDate);
  const [holidayType, setHolidayType] = useState<string>('Mandatory');
  const [holidayBranchId, setHolidayBranchId] = useState<string>('');

  const filteredHolidays = holidaysData?.data || [];

  const handleCreateHoliday = async (e: React.SyntheticEvent<HTMLFormElement>) => {
    e.preventDefault();
    if (
      !check('public_holidays.manage', {
        branchId: holidayBranchId || null,
        global: !holidayBranchId,
      }).allowed
    )
      return;
    if (!holidayName.trim() || !holidayDate) return;
    const type = Object.values(SeyalDomainEnumsPublicHolidayType).find(
      (value) => value === holidayType,
    );
    if (!type) {
      toast.add({ title: 'Choose a valid holiday type.', type: 'error' });
      return;
    }

    try {
      const data = {
        name: holidayName.trim(),
        date: holidayDate,
        type,
        branchId: holidayBranchId ? holidayBranchId : null,
      };
      if (editingHoliday?.id) {
        if (editingHoliday.concurrencyToken)
          setConcurrencyToken(editingHoliday.id, editingHoliday.concurrencyToken);
        await updateHolidayMutation.mutateAsync({ id: editingHoliday.id, data });
      } else await createHolidayMutation.mutateAsync({ data });

      queryClient.invalidateQueries({
        queryKey: getSeyalFeaturesAttendancePublicHolidaysGetPublicHolidaysEndpointQueryKey(),
      });
      setIsHolidayModalOpen(false);
      setHolidayName('');
      setEditingHoliday(null);
      toast.add({
        title: 'Success',
        description: `Public holiday ${editingHoliday ? 'updated' : 'added'}.`,
        type: 'success',
      });
    } catch (err: unknown) {
      if (getErrorStatus(err) === 412) {
        await queryClient.invalidateQueries({
          queryKey: getSeyalFeaturesAttendancePublicHolidaysGetPublicHolidaysEndpointQueryKey(),
        });
        toast.add({
          title: 'Update conflict',
          description:
            'Holiday was modified by another administrator. The list has been refreshed.',
          type: 'error',
        });
        return;
      }
      toast.add({
        title: 'Save failed',
        description: getErrorMessage(err, 'Failed to add public holiday.'),
        type: 'error',
      });
    }
  };

  const [loadingDetail, setLoadingDetail] = useState(false);
  const editPolicy = async (policy: SeyalFeaturesAttendancePoliciesAttendancePolicyResponse) => {
    if (!policy.id || loadingDetail) return;
    setLoadingDetail(true);
    try {
      const latest = await queryClient.fetchQuery(
        getSeyalFeaturesAttendancePoliciesGetAttendancePolicyEndpointQueryOptions(
          policy.id,
          { includeDeleted: false },
          { query: { staleTime: 0 } },
        ),
      );
      setEditingPolicy(latest);
      setIsPolicyModalOpen(true);
    } catch (error) {
      toast.add({
        title: 'Could not load policy',
        description: getErrorMessage(error),
        type: 'error',
      });
    } finally {
      setLoadingDetail(false);
    }
  };
  const editHoliday = async (
    holiday: SeyalFeaturesAttendancePublicHolidaysPublicHolidayResponse,
  ) => {
    if (!holiday.id || loadingDetail) return;
    setLoadingDetail(true);
    try {
      const latest = await queryClient.fetchQuery(
        getSeyalFeaturesAttendancePublicHolidaysGetPublicHolidayEndpointQueryOptions(holiday.id, {
          query: { staleTime: 0 },
        }),
      );
      setEditingHoliday(latest);
      setHolidayName(latest.name || '');
      setHolidayDate(latest.date || '');
      setHolidayType(latest.type || holidayTypeOptions[0]?.value || '');
      setHolidayBranchId(latest.branchId || '');
      setIsHolidayModalOpen(true);
    } catch (error) {
      toast.add({
        title: 'Could not load holiday',
        description: getErrorMessage(error),
        type: 'error',
      });
    } finally {
      setLoadingDetail(false);
    }
  };

  const navigation = (
    <PageTabs
      className="w-full"
      value={subTab}
      onValueChange={(value) => setSubTab(value as SubTabType)}
      tabs={[
        ...(canReadPolicies
          ? [
              { value: 'policies', label: 'Attendance Policies' },
              { value: 'shifts', label: 'Shift Schedules' },
              { value: 'work-weeks', label: 'Work Weeks' },
              ...(canReadHolidays
                ? [{ value: 'holidays', label: 'Public & Regional Holidays' }]
                : []),
              ...(canReadWfh ? [{ value: 'wfh-policies', label: 'WFH Policies' }] : []),
            ]
          : [{ value: 'holidays', label: 'Public & Regional Holidays' }]),
      ]}
    />
  );

  return (
    <div className="flex animate-in flex-col gap-6 duration-200 fade-in">
      <PageHeader
        title={
          {
            policies: 'Attendance Policies',
            shifts: 'Shift Schedules',
            'work-weeks': 'Work Weeks',
            holidays: 'Public & Regional Holidays',
            'wfh-policies': 'WFH Policies',
          }[subTab]
        }
        actions={
          <>
            {subTab === 'holidays' && (
              <ViewModeToggle
                value={holidayViewMode}
                onChange={(mode) => setViewMode('attendance.public-holidays', mode)}
                options={[
                  { value: 'list', label: 'List', icon: List },
                  { value: 'cards', label: 'Cards', icon: LayoutGrid },
                ]}
              />
            )}
            {(subTab === 'policies' || subTab === 'shifts' || subTab === 'holidays') && (
              <AttendanceBulkActions
                key={subTab}
                resource={
                  subTab === 'policies'
                    ? 'AttendancePolicies'
                    : subTab === 'shifts'
                      ? 'Shifts'
                      : 'PublicHolidays'
                }
                records={
                  subTab === 'policies' ? policies : subTab === 'shifts' ? shifts : filteredHolidays
                }
              />
            )}
            {subTab === 'policies' && (
              <PageHeaderButton
                permission="attendance.manage"
                onClick={() => {
                  setEditingPolicy(null);
                  setIsPolicyModalOpen(true);
                }}
              >
                <Plus />
                Add Policy Override
              </PageHeaderButton>
            )}
            {subTab === 'shifts' && (
              <PageHeaderButton
                permission="attendance.manage"
                onClick={() => {
                  setEditingShift(null);
                  setShiftName('');
                  setShiftBranchId('');
                  setShiftStart('09:00:00');
                  setShiftEnd('18:00:00');
                  setShiftGrace(15);
                  setShiftFlexible(false);
                  setShiftRemote(false);
                  setIsShiftModalOpen(true);
                }}
              >
                <Plus />
                Create Shift
              </PageHeaderButton>
            )}
            {subTab === 'work-weeks' && (
              <PageHeaderButton
                permission="attendance.manage"
                type="button"
                onClick={() => setIsWorkWeekModalOpen(true)}
              >
                <Plus /> Create profile
              </PageHeaderButton>
            )}
            {subTab === 'holidays' && (
              <PageHeaderButton
                permission="public_holidays.manage"
                onClick={() => {
                  setEditingHoliday(null);
                  setHolidayName('');
                  const today = new Date().toISOString().slice(0, 10);
                  setDefaultHolidayDate(today);
                  setHolidayDate(today);
                  setHolidayType(holidayTypeOptions[0]?.value || 'Mandatory');
                  setHolidayBranchId('');
                  setIsHolidayModalOpen(true);
                }}
              >
                <Plus />
                Add Holiday
              </PageHeaderButton>
            )}
            <div ref={setWfhActionsTarget} />
          </>
        }
      />
      {navigation}

      {operationError && (
        <Alert variant="destructive" className="py-2.5">
          <AlertDescription>{operationError}</AlertDescription>
        </Alert>
      )}
      {subTab === 'policies' && (
        <FilterBar
          actions={
            <IncludeDeletedToggle
              id="show-deleted-attendance-policies"
              checked={includeDeleted}
              onCheckedChange={(checked) => updateParam('includeDeleted', checked ? 'true' : null)}
            />
          }
        >
          {null}
        </FilterBar>
      )}

      {/* ========================================================= */}
      {/* 1. ATTENDANCE POLICIES CONTENT */}
      {/* ========================================================= */}
      {subTab === 'policies' && (
        <AttendancePoliciesPanel
          defaultPolicy={defaultPolicy}
          branchPolicies={branchPolicies}
          loadingDetail={loadingDetail}
          onEditPolicy={(policy) => void editPolicy(policy)}
          onRestorePolicy={(policy) => void handleRestorePolicy(policy)}
          onDeletePolicy={(policy) => setTargetDeleteRecord({ kind: 'policy', item: policy })}
        />
      )}

      {/* ========================================================= */}
      {/* 2. SHIFTS CONTENT */}
      {/* ========================================================= */}
      {subTab === 'shifts' && (
        <ShiftsPanel
          shifts={shifts}
          search={shiftSearchInput}
          onSearchChange={setShiftSearchInput}
          branchId={shiftBranchFilter}
          includeDeleted={includeDeleted}
          onBranchChange={setShiftBranchFilter}
          onIncludeDeletedChange={(checked) =>
            updateParam('includeDeleted', checked ? 'true' : null)
          }
          sortField={shiftSortField ?? null}
          sortDirection={shiftSortDirection === 'desc' ? 'desc' : 'asc'}
          onSort={sortShifts}
          onRestore={(shift) => void handleRestoreShift(shift)}
          onEdit={(shift) => {
            setEditingShift(shift);
            setShiftName(shift.name || '');
            setShiftBranchId(shift.branchId || '');
            setShiftStart(shift.startTime || '09:00:00');
            setShiftEnd(shift.endTime || '18:00:00');
            setShiftGrace(shift.gracePeriodMinutes ?? 15);
            setShiftFlexible(Boolean(shift.isFlexibleHours));
            setShiftRemote(Boolean(shift.isRemoteAllowed));
            setIsShiftModalOpen(true);
          }}
          onDelete={(shift) => {
            if (shift.employeeCount) {
              setOperationError(
                `Cannot delete shift: ${shift.employeeCount} active employee(s) are currently assigned.`,
              );
            } else setTargetDeleteShift(shift);
          }}
          page={shiftPage}
          pageSize={shiftPageSize}
          totalCount={shiftCount}
          onPageChange={(nextPage) => updateParam('shiftPage', String(nextPage))}
          onPageSizeChange={(nextSize) => {
            updateParam('shiftPageSize', String(nextSize));
            updateParam('shiftPage', '1');
          }}
        />
      )}

      {/* ========================================================= */}
      {/* 3. WORK WEEK MATRIX CONTENT */}
      {/* ========================================================= */}
      {subTab === 'work-weeks' && (
        <WorkWeeksPanel
          profiles={workWeeksData?.data || []}
          count={workWeeksData?.count ?? 0}
          includeDeleted={includeDeleted}
          onIncludeDeletedChange={(checked) =>
            updateParam('includeDeleted', checked ? 'true' : null)
          }
          search={workWeekSearchInput}
          onSearchChange={setWorkWeekSearchInput}
          branchId={workWeekBranchFilter}
          onBranchChange={setWorkWeekBranchFilter}
          selection={workWeekSelection}
          selectedIds={selectedWorkWeekIds}
          onRestore={(profile) => void handleRestoreWorkWeek(profile)}
          onDeleteProfile={(profile) => setTargetDeleteRecord({ kind: 'work-week', item: profile })}
          page={workWeekPage}
          pageSize={workWeekPageSize}
          onPageChange={(nextPage) => updateParam('workWeekPage', String(nextPage))}
          onPageSizeChange={(nextSize) => {
            updateParam('workWeekPageSize', String(nextSize));
            updateParam('workWeekPage', '1');
          }}
          batchDeleteOpen={isBatchDeleteOpen}
          onBatchDeleteOpenChange={setIsBatchDeleteOpen}
          batchDeletePending={batchDeleteWorkWeekMutation.isPending}
          onBatchDelete={handleBatchDeleteWorkWeeks}
        />
      )}

      {/* ========================================================= */}
      {/* 4. PUBLIC HOLIDAYS CONTENT */}
      {/* ========================================================= */}
      {subTab === 'holidays' && (
        <>
          <PublicHolidaysPanel
            holidays={filteredHolidays}
            includeDeleted={includeDeleted}
            onIncludeDeletedChange={(checked) =>
              updateParam('includeDeleted', checked ? 'true' : null)
            }
            branchFilter={holidayBranchFilter}
            onBranchFilterChange={setHolidayBranchFilter}
            year={holidayYear}
            onYearChange={(value) => updateParam('year', value || null)}
            viewMode={holidayViewMode}
            loadingDetail={loadingDetail}
            onRestore={(holiday) => void handleRestoreHoliday(holiday)}
            onEdit={(holiday) => void editHoliday(holiday)}
            onDelete={(holiday) => setTargetDeleteRecord({ kind: 'holiday', item: holiday })}
          />
          <GridifyPagination
            page={holidayPage}
            pageSize={20}
            totalCount={holidaysData?.count ?? 0}
            onPageChange={(value) => updateParam('holidayPage', String(value))}
          />
        </>
      )}

      {subTab === 'wfh-policies' && (
        <PageHeaderActionsProvider value={wfhActionsTarget}>
          <WfhPoliciesTab />
        </PageHeaderActionsProvider>
      )}

      <AttendancePolicyDialog
        open={isPolicyModalOpen}
        onOpenChange={setIsPolicyModalOpen}
        onClearEditing={setEditingPolicy}
        editingPolicy={editingPolicy}
        branchId={policyBranchId}
        onBranchChange={setPolicyBranchId}
        fullDayHours={policyFullDayHours}
        onFullDayHoursChange={setPolicyFullDayHours}
        halfDayHours={policyHalfDayHours}
        onHalfDayHoursChange={setPolicyHalfDayHours}
        trackingMode={policyTrackingMode}
        onTrackingModeChange={handleTrackingModeChange}
        pingInterval={policyPingInterval}
        onPingIntervalChange={setPolicyPingInterval}
        autoCheckout={policyAutoCheckout}
        onAutoCheckoutChange={setPolicyAutoCheckout}
        error={policyError}
        trackingModeOptions={trackingModeOptions}
        pingIntervalOptions={pingIntervalOptions}
        creating={createPolicyMutation.isPending}
        updating={updatePolicyMutation.isPending}
        onSubmit={handleCreatePolicy}
      />
      <AttendanceShiftDialog
        open={isShiftModalOpen}
        onOpenChange={setIsShiftModalOpen}
        onClearEditing={setEditingShift}
        editingShift={editingShift}
        shifts={shifts}
        name={shiftName}
        onNameChange={setShiftName}
        branchId={shiftBranchId}
        onBranchChange={setShiftBranchId}
        start={shiftStart}
        onStartChange={setShiftStart}
        end={shiftEnd}
        onEndChange={setShiftEnd}
        grace={shiftGrace}
        onGraceChange={setShiftGrace}
        flexible={shiftFlexible}
        onFlexibleChange={setShiftFlexible}
        remote={shiftRemote}
        onRemoteChange={setShiftRemote}
        error={shiftError}
        creating={createShiftMutation.isPending}
        updating={updateShiftMutation.isPending}
        onSubmit={handleCreateShift}
      />
      {isWorkWeekModalOpen && (
        <WorkWeekEditorDialog onClose={() => setIsWorkWeekModalOpen(false)} />
      )}
      <PublicHolidayDialog
        open={isHolidayModalOpen}
        onOpenChange={setIsHolidayModalOpen}
        onClearEditing={setEditingHoliday}
        editingHoliday={editingHoliday}
        onSubmit={handleCreateHoliday}
        name={holidayName}
        onNameChange={setHolidayName}
        date={holidayDate}
        defaultDate={defaultHolidayDate}
        onDateChange={(value) => setHolidayDate(value || '')}
        type={holidayType}
        onTypeChange={setHolidayType}
        typeOptions={holidayTypeOptions}
        branchId={holidayBranchId}
        onBranchChange={setHolidayBranchId}
        creating={createHolidayMutation.isPending}
        updating={updateHolidayMutation.isPending}
      />
      <ConfirmDialog
        open={Boolean(targetDeleteShift)}
        onOpenChange={(open) => !open && setTargetDeleteShift(null)}
        title="Delete Shift"
        description={
          <>
            Are you sure you want to delete the <strong>{targetDeleteShift?.name}</strong> shift?
          </>
        }
        confirmLabel="Delete Shift"
        onConfirm={async () => {
          if (targetDeleteShift?.id) {
            await handleDeleteShift(
              targetDeleteShift.id,
              targetDeleteShift.employeeCount,
              targetDeleteShift.concurrencyToken,
            );
            setTargetDeleteShift(null);
          }
        }}
      />
      <ConfirmDialog
        open={Boolean(targetDeleteRecord)}
        onOpenChange={(open) => !open && setTargetDeleteRecord(null)}
        title={`Delete ${targetDeleteRecord?.kind === 'policy' ? 'Attendance Policy' : targetDeleteRecord?.kind === 'work-week' ? 'Work-Week Profile' : 'Public Holiday'}`}
        description={`Are you sure you want to delete ${(targetDeleteRecord?.kind === 'policy' ? targetDeleteRecord.item.branchName : targetDeleteRecord?.item.name) || targetDeleteRecord?.item.branchName || 'this record'}?`}
        confirmLabel="Delete"
        onConfirm={async () => {
          if (!targetDeleteRecord) return;
          if (targetDeleteRecord.kind === 'policy')
            await handleDeletePolicy(targetDeleteRecord.item);
          else if (targetDeleteRecord.kind === 'work-week')
            await handleDeleteWorkWeek(targetDeleteRecord.item);
          else await handleDeleteHoliday(targetDeleteRecord.item);
          setTargetDeleteRecord(null);
        }}
      />
    </div>
  );
};
