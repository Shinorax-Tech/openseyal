import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { NumberInput } from '@/components/common/NumberInput';
import { usePermissions } from '@/hooks/usePermissions';
import { employeeTarget } from '@/lib/access/permissions';
import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import React, { useState, useEffect, useMemo } from 'react';
import { isAxiosError } from 'axios';
import {
  DialogBody,
  DialogGrid,
  Dialog,
  DialogContent,
  DialogHeader,
  DialogTitle,
  DialogDescription,
  DialogFooter,
} from '@/components/ui/dialog';
import { Button } from '@/components/ui/button';
import { Label } from '@/components/ui/label';
import { Input } from '@/components/ui/input';
import { Switch } from '@/components/ui/switch';
import { DatePicker } from '@/components/common/DatePicker';
import { SearchSelect, SearchSelectOption } from '@/components/common/SearchSelect';
import { UserCheck, Activity, Save, Loader2, AlertCircle } from '@/components/ui/icons';
import { SeyalFeaturesCoreHREmployeesEmployeeResponse } from '@/api/models/seyalFeaturesCoreHREmployeesEmployeeResponse';
import { SeyalFeaturesCoreHREmployeesUpdateEmployeeRequest } from '@/api/models/seyalFeaturesCoreHREmployeesUpdateEmployeeRequest';
import { useSeyalFeaturesCoreHREmployeesUpdateEmployeeEndpoint } from '@/api/endpoints/core-hr/core-hr';
import { seyalFeaturesCoreHREmployeesSupervisorsUpdateSupervisorsEndpoint } from '@/api/endpoints/core-hr/core-hr';
import { useQueryClient } from '@tanstack/react-query';
import { setConcurrencyToken } from '@/api/axios-client';
import { getFieldOptions } from '@/schema';
import { SeyalDomainEnumsEmployeeStatus } from '@/api/models/seyalDomainEnumsEmployeeStatus';

import type { SeyalFeaturesCoreHREmployeesSupervisorsSupervisorInput } from '@/api/models/seyalFeaturesCoreHREmployeesSupervisorsSupervisorInput';
import { Plus, Trash2 } from '@/components/ui/icons';

const { loadEmployeeOptions } = createLookupLoaders(LookupContext.OnboardingTarget);

function getSaveErrorMessage(error: unknown, fallback: string): string {
  if (isAxiosError<unknown>(error)) {
    const data = error.response?.data;
    if (typeof data === 'object' && data !== null) {
      if ('detail' in data && typeof data.detail === 'string' && data.detail.trim()) {
        return data.detail;
      }
      if ('title' in data && typeof data.title === 'string' && data.title.trim()) {
        return data.title;
      }
    }
  }
  return error instanceof Error && error.message.trim() ? error.message : fallback;
}

interface EmployeeEditModalProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  employee: SeyalFeaturesCoreHREmployeesEmployeeResponse | null;
  onSuccess?: () => void;
}

export const EmployeeEditModal: React.FC<EmployeeEditModalProps> = ({
  open,
  onOpenChange,
  employee,
  onSuccess,
}) => {
  const { check, profile } = usePermissions();
  const access = employee
    ? check('employees.manage', employeeTarget(employee, profile?.employeeId))
    : check('employees.manage', {});
  const queryClient = useQueryClient();
  const updateMutation = useSeyalFeaturesCoreHREmployeesUpdateEmployeeEndpoint();

  const [formState, setFormState] = useState<{
    supervisors: SeyalFeaturesCoreHREmployeesSupervisorsSupervisorInput[];
    firstName: string;
    lastName: string;
    employeeCode: string;
    status: SeyalDomainEnumsEmployeeStatus;
    joinedAt: string;
    dateOfBirth: string;
    numberOfChildren: number;
    isSpeciallyAbled: boolean;
  }>({
    supervisors: [],
    firstName: '',
    lastName: '',
    employeeCode: '',
    status: 'Active',
    joinedAt: '',
    dateOfBirth: '',
    numberOfChildren: 0,
    isSpeciallyAbled: false,
  });

  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const [savingSupervisors, setSavingSupervisors] = useState(false);

  const saveSupervisors = async () => {
    if (!access.allowed) return;
    if (!employee?.id) return;
    const assigned = formState.supervisors.filter((supervisor) => supervisor.supervisorId.trim());
    if (
      assigned.length !== formState.supervisors.length ||
      new Set(assigned.map((supervisor) => supervisor.supervisorId)).size !== assigned.length ||
      assigned.filter((supervisor) => supervisor.type === 'Primary').length > 1
    ) {
      setErrorMessage(
        'Choose a different employee for each supervisor and assign at most one primary supervisor.',
      );
      return;
    }
    setSavingSupervisors(true);
    setErrorMessage(null);
    try {
      await seyalFeaturesCoreHREmployeesSupervisorsUpdateSupervisorsEndpoint(
        employee.id,
        { supervisors: assigned },
        employee.concurrencyToken
          ? { headers: { 'If-Match': `"${employee.concurrencyToken.replace(/^"|"$/g, '')}"` } }
          : undefined,
      );
      queryClient.invalidateQueries({ queryKey: ['/api/v1/employees'] });
      queryClient.invalidateQueries({ queryKey: [`/api/v1/employees/${employee.id}`] });
      onSuccess?.();
      onOpenChange(false);
    } catch (error: unknown) {
      if (isAxiosError<unknown>(error) && error.response?.status === 412) {
        queryClient.invalidateQueries({ queryKey: ['/api/v1/employees'] });
        queryClient.invalidateQueries({ queryKey: [`/api/v1/employees/${employee.id}`] });
        setErrorMessage('This record was modified by another administrator. Please refresh.');
      } else {
        setErrorMessage(getSaveErrorMessage(error, 'Failed to update supervisors.'));
      }
    } finally {
      setSavingSupervisors(false);
    }
  };

  const statusOptions: SearchSelectOption[] = useMemo(() => {
    return getFieldOptions('Employees', 'status').map((o) => ({
      value: o.value,
      label: o.label,
    }));
  }, []);

  const [initialFormState, setInitialFormState] = useState(formState);

  // Sync state when modal opens
  useEffect(() => {
    if (employee && open) {
      const initial = {
        supervisors: (employee.supervisors ?? []).map(({ employeeId, type }) => ({
          supervisorId: employeeId,
          type,
        })),
        firstName: employee.firstName ?? '',
        lastName: employee.lastName ?? '',
        employeeCode: employee.employeeCode ?? '',
        status: employee.status || 'Active',
        joinedAt: employee.joinedAt ? String(employee.joinedAt).slice(0, 10) : '',
        dateOfBirth: employee.dateOfBirth ? String(employee.dateOfBirth).slice(0, 10) : '',
        numberOfChildren: employee.numberOfChildren ?? 0,
        isSpeciallyAbled: Boolean(employee.isSpeciallyAbled),
      };
      setInitialFormState(initial);
      setFormState(initial);
      setErrorMessage(null);
    }
  }, [employee, open]);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!access.allowed) return;
    if (!employee?.id) return;

    if (!formState.joinedAt) {
      setErrorMessage('Date of Joining is required.');
      return;
    }

    setErrorMessage(null);

    if (employee.concurrencyToken) {
      setConcurrencyToken(employee.id, employee.concurrencyToken);
    }

    const payload: SeyalFeaturesCoreHREmployeesUpdateEmployeeRequest = {
      firstName: formState.firstName,
      lastName: formState.lastName,
      employeeCode: formState.employeeCode,
      status: formState.status,
      joinedAt: formState.joinedAt,
      dateOfBirth: formState.dateOfBirth ? formState.dateOfBirth : undefined,
      numberOfChildren: Number(formState.numberOfChildren) || 0,
      isSpeciallyAbled: formState.isSpeciallyAbled,
    };

    try {
      await updateMutation.mutateAsync({
        id: employee.id,
        data: payload,
      });

      queryClient.invalidateQueries({ queryKey: ['/api/v1/employees'] });
      queryClient.invalidateQueries({ queryKey: [`/api/v1/employees/${employee.id}`] });

      onSuccess?.();
      onOpenChange(false);
    } catch (err: unknown) {
      if (isAxiosError<unknown>(err) && err.response?.status === 412) {
        queryClient.invalidateQueries({ queryKey: ['/api/v1/employees'] });
        queryClient.invalidateQueries({ queryKey: [`/api/v1/employees/${employee.id}`] });
        setErrorMessage('This record was modified by another administrator. Please refresh.');
      } else {
        setErrorMessage(getSaveErrorMessage(err, 'Failed to update employee details.'));
      }
    }
  };

  const fullName =
    [employee?.firstName, employee?.lastName].filter(Boolean).join(' ') || 'Employee';

  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty: JSON.stringify(formState) !== JSON.stringify(initialFormState),
    disabled: updateMutation.isPending || savingSupervisors,
    onClose: () => onOpenChange(false),
    active: open,
  });
  return (
    <Dialog open={open} onOpenChange={handleOpenChange}>
      <DialogContent layout="three-column">
        <DialogHeader className="text-left">
          <DialogTitle className="font-serif text-base font-bold text-foreground">
            Edit Employee Profile
          </DialogTitle>
          <DialogDescription className="text-xs text-muted-foreground">
            Update profile details for <strong className="text-foreground">{fullName}</strong>
            {employee?.employeeCode && ` (${employee.employeeCode})`}.
          </DialogDescription>
        </DialogHeader>

        <DialogBody>
          {errorMessage && (
            <div className="mb-4 flex items-start gap-2 rounded-lg border border-destructive/20 bg-destructive/10 p-3 text-xs text-destructive">
              <AlertCircle className="mt-0.5 h-4 w-4 shrink-0" />
              <span>{errorMessage}</span>
            </div>
          )}

          <form
            id="edit-employee-form"
            onSubmit={handleSubmit}
            className="flex-1 space-y-4 overflow-y-auto pr-1"
          >
            <DialogGrid columns={2} className="gap-4">
              <div className="flex flex-col gap-1.5">
                <Label htmlFor="employee-code">Employee code</Label>
                <Input
                  id="employee-code"
                  maxLength={64}
                  value={formState.employeeCode}
                  onChange={(e) =>
                    setFormState((prev) => ({ ...prev, employeeCode: e.target.value }))
                  }
                />
              </div>
              <div className="flex flex-col gap-1.5">
                <Label htmlFor="employee-first-name">First name</Label>
                <Input
                  id="employee-first-name"
                  value={formState.firstName}
                  onChange={(e) => setFormState((prev) => ({ ...prev, firstName: e.target.value }))}
                />
              </div>
              <div className="flex flex-col gap-1.5">
                <Label htmlFor="employee-last-name">Last name</Label>
                <Input
                  id="employee-last-name"
                  maxLength={256}
                  value={formState.lastName}
                  onChange={(e) => setFormState((prev) => ({ ...prev, lastName: e.target.value }))}
                />
              </div>
            </DialogGrid>
            {/* Row 1: Joining Date & Status */}
            <DialogGrid columns={2} className="gap-4">
              <div className="flex flex-col gap-1.5">
                <Label className="text-xs font-semibold text-foreground">
                  Date of Joining <span className="text-destructive">*</span>
                </Label>
                <DatePicker
                  value={formState.joinedAt}
                  onChange={(val) => setFormState((prev) => ({ ...prev, joinedAt: val || '' }))}
                  placeholder="Select joining date"
                  clearable={false}
                />
              </div>

              <div className="flex flex-col gap-1.5">
                <Label className="text-xs font-semibold text-foreground">Employment Status</Label>
                <SearchSelect
                  value={formState.status}
                  onValueChange={(val) => {
                    const status = Object.values(SeyalDomainEnumsEmployeeStatus).find(
                      (value) => value === val,
                    );
                    if (status) setFormState((prev) => ({ ...prev, status }));
                  }}
                  options={statusOptions}
                  placeholder="Select status..."
                  icon={Activity}
                  clearable={false}
                />
              </div>
            </DialogGrid>

            <div className="space-y-2">
              <div className="flex items-center justify-between">
                <Label className="text-xs font-semibold text-foreground">Supervisors</Label>
                <Button
                  access={access}
                  type="button"
                  variant="outline"
                  size="xs"
                  onClick={() =>
                    setFormState((prev) => ({
                      ...prev,
                      supervisors: [
                        ...prev.supervisors,
                        {
                          supervisorId: '',
                          type: prev.supervisors.length ? 'Secondary' : 'Primary',
                        },
                      ],
                    }))
                  }
                >
                  <Plus className="mr-1 size-3" /> Add supervisor
                </Button>
              </div>
              {formState.supervisors.map((supervisor, index) => (
                <DialogGrid columns={3} key={`${supervisor.type}-${index}`} className="gap-2">
                  <SearchSelect
                    value={supervisor.supervisorId || null}
                    onValueChange={(value) =>
                      setFormState((prev) => ({
                        ...prev,
                        supervisors: prev.supervisors.map((item, itemIndex) =>
                          itemIndex === index ? { ...item, supervisorId: value || '' } : item,
                        ),
                      }))
                    }
                    loadOptions={loadEmployeeOptions}
                    initialOption={
                      employee?.supervisors?.find(
                        (item) => item.employeeId === supervisor.supervisorId,
                      )
                        ? {
                            value: supervisor.supervisorId,
                            label:
                              employee.supervisors.find(
                                (item) => item.employeeId === supervisor.supervisorId,
                              )?.name || 'Selected employee',
                          }
                        : null
                    }
                    placeholder="Select employee"
                    searchPlaceholder="Search employees..."
                    emptyText="No employee found."
                    icon={UserCheck}
                  />
                  <SearchSelect
                    value={supervisor.type}
                    onValueChange={(value) =>
                      setFormState((prev) => ({
                        ...prev,
                        supervisors: prev.supervisors.map((item, itemIndex) =>
                          itemIndex === index
                            ? { ...item, type: value as 'Primary' | 'Secondary' }
                            : item,
                        ),
                      }))
                    }
                    options={[
                      { value: 'Primary', label: 'Primary' },
                      { value: 'Secondary', label: 'Secondary' },
                    ]}
                    placeholder="Relationship"
                    clearable={false}
                  />
                  <Button
                    type="button"
                    variant="ghost"
                    size="icon-xs"
                    aria-label="Remove supervisor"
                    onClick={() =>
                      setFormState((prev) => ({
                        ...prev,
                        supervisors: prev.supervisors.filter((_, itemIndex) => itemIndex !== index),
                      }))
                    }
                  >
                    <Trash2 className="size-3.5" />
                  </Button>
                </DialogGrid>
              ))}
              <Button
                access={access}
                type="button"
                size="sm"
                variant="secondary"
                onClick={() => void saveSupervisors()}
                disabled={savingSupervisors}
              >
                {savingSupervisors ? 'Saving supervisors…' : 'Save supervisors'}
              </Button>
            </div>

            {/* Row 6: Demographics (DOB, Children, Specially Abled) */}
            <DialogGrid columns={3} className="gap-4 border-t border-border pt-2">
              <div className="flex flex-col gap-1.5">
                <Label className="text-xs font-semibold text-foreground">Date of Birth</Label>
                <DatePicker
                  value={formState.dateOfBirth}
                  onChange={(val) => setFormState((prev) => ({ ...prev, dateOfBirth: val || '' }))}
                  placeholder="Select birth date"
                  fromYear={1930}
                  toYear={new Date().getFullYear()}
                />
              </div>

              <div className="flex flex-col gap-1.5">
                <Label className="text-xs font-semibold text-foreground">Number of Children</Label>
                <NumberInput
                  min="0"
                  max="20"
                  value={formState.numberOfChildren}
                  onChange={(e) =>
                    setFormState((prev) => ({
                      ...prev,
                      numberOfChildren: parseInt(e.target.value, 10) || 0,
                    }))
                  }
                  className="h-9 bg-card text-xs"
                />
              </div>

              <div className="flex flex-col justify-end gap-2 pb-1">
                <Label className="cursor-pointer text-xs font-semibold text-foreground">
                  Specially Abled Status
                </Label>
                <div className="flex items-center gap-2">
                  <Switch
                    checked={formState.isSpeciallyAbled}
                    onCheckedChange={(checked) =>
                      setFormState((prev) => ({ ...prev, isSpeciallyAbled: checked }))
                    }
                  />
                  <span className="text-xs text-muted-foreground">
                    {formState.isSpeciallyAbled ? 'Yes' : 'No'}
                  </span>
                </div>
              </div>
            </DialogGrid>
          </form>
        </DialogBody>

        <DialogFooter>
          <Button
            type="button"
            variant="outline"
            size="sm"
            onClick={requestClose}
            disabled={updateMutation.isPending}
            className="cursor-pointer text-xs"
          >
            Cancel
          </Button>

          <Button
            access={access}
            type="submit"
            form="edit-employee-form"
            size="sm"
            disabled={updateMutation.isPending}
            className="cursor-pointer gap-1.5 px-4 text-xs font-semibold"
          >
            {updateMutation.isPending ? (
              <>
                <Loader2 className="h-3.5 w-3.5 animate-spin" />
                <span>Saving...</span>
              </>
            ) : (
              <>
                <Save className="h-3.5 w-3.5" />
                <span>Save Changes</span>
              </>
            )}
          </Button>
        </DialogFooter>
        {discardDialog}
      </DialogContent>
    </Dialog>
  );
};
