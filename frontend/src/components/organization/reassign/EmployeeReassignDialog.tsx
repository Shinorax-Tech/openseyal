import { GridifyPagination } from '@/components/common/GridifyPagination';
import { useSearchParams } from 'react-router-dom';
import { usePermissions } from '@/hooks/usePermissions';
import { allAccess, employeeTarget } from '@/lib/access/permissions';
import { ProfileAvatar } from '@/components/ui/avatar';
import React, { useState } from 'react';
import {
  Users,
  ArrowRight,
  Loader2,
  AlertCircle,
  Building2,
  Layers,
  Network,
} from '@/components/ui/icons';
import {
  DialogBody,
  Dialog,
  DialogContent,
  DialogHeader,
  DialogTitle,
  DialogFooter,
} from '@/components/ui/dialog';
import { Button } from '@/components/ui/button';
import { Label } from '@/components/ui/label';
import { Alert, AlertDescription } from '@/components/ui/alert';
import {
  Select,
  SelectTrigger,
  SelectValue,
  SelectContent,
  SelectItem,
} from '@/components/ui/select';
import { useSeyalFeaturesCoreHREmployeesGetEmployeesEndpoint } from '@/api/endpoints/core-hr/core-hr';
import { createResourceQueryBuilder, ConditionalOperator } from '@/lib/gridify';

export type ReassignEntityType = 'branch' | 'department' | 'designation';

interface EmployeeReassignDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  entityType: ReassignEntityType;
  sourceEntityId: string;
  sourceEntityName: string;
  availableTargets: Array<{ id?: string; name?: string; title?: string }>;
  onSuccess: () => void;
}

export const EmployeeReassignDialog: React.FC<EmployeeReassignDialogProps> = ({
  open,
  onOpenChange,
  entityType,
  sourceEntityId,
  sourceEntityName,
  availableTargets,
}) => {
  const { can, check, profile } = usePermissions();
  const [searchParams, setSearchParams] = useSearchParams();
  const pageKey = `reassignPage-${sourceEntityId}`;
  const page = Math.max(1, Number(searchParams.get(pageKey)) || 1);
  const [targetId, setTargetId] = useState('');

  const filterKey =
    entityType === 'branch'
      ? 'branchId'
      : entityType === 'department'
        ? 'departmentId'
        : 'designationId';
  const employeeFilter = createResourceQueryBuilder('Employees')
    .addResourceCondition(filterKey, ConditionalOperator.Equal, sourceEntityId)
    .build().filter;

  const { data: employeesData, isLoading: isLoadingEmployees } =
    useSeyalFeaturesCoreHREmployeesGetEmployeesEndpoint(
      {
        page,
        pageSize: 20,
        includeDeleted: false,
        filter: employeeFilter,
      },
      {
        query: {
          enabled: open && Boolean(sourceEntityId) && can('employees.read'),
        },
      },
    );

  const employeeCount = employeesData?.count ?? 0;
  const employees = employeesData?.data ?? [];
  const access = allAccess(
    employees.map((employee) =>
      check('employees.manage', employeeTarget(employee, profile?.employeeId)),
    ),
  );

  const getEntityIcon = () => {
    switch (entityType) {
      case 'branch':
        return <Building2 className="h-4 w-4 text-primary" />;
      case 'department':
        return <Layers className="h-4 w-4 text-primary" />;
      case 'designation':
        return <Network className="h-4 w-4 text-primary" />;
    }
  };

  const entityLabel =
    entityType === 'branch'
      ? 'Branch Location'
      : entityType === 'department'
        ? 'Department'
        : 'Job Designation';

  const filteredTargets = availableTargets.filter((t) => t.id && t.id !== sourceEntityId);
  const selectedTarget = filteredTargets.find((target) => target.id === targetId);

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent layout="one-column">
        <DialogHeader
          icon={<Users />}
          className="shrink-0 border-b border-border bg-card p-6 pr-14"
        >
          <DialogTitle>Reassign Active Employees</DialogTitle>
        </DialogHeader>

        <DialogBody>
          <div className="min-h-0 flex-1 space-y-5 overflow-y-auto p-6">
            <Alert>
              <AlertCircle className="size-4" />
              <AlertDescription>
                Bulk reassignment is unavailable. Transfer employees individually from their
                profiles.
              </AlertDescription>
            </Alert>

            {/* Transfer Source & Destination Visualization */}
            <div className="space-y-3 rounded-xl border border-border bg-muted/30 p-4">
              <div className="flex items-center justify-between text-xs">
                <span className="text-[10px] font-semibold text-muted-foreground uppercase">
                  Source ({entityLabel})
                </span>
                <span className="text-[10px] font-semibold text-muted-foreground uppercase">
                  Destination Target
                </span>
              </div>

              <div className="flex items-center gap-2">
                <div className="flex-1 rounded-lg border border-border bg-card p-2.5">
                  <div className="flex items-center gap-2">
                    {getEntityIcon()}
                    <span className="truncate text-xs font-bold text-foreground">
                      {sourceEntityName}
                    </span>
                  </div>
                  <p className="mt-0.5 text-[10px] text-muted-foreground">
                    {isLoadingEmployees
                      ? 'Loading...'
                      : `${employeeCount} employee${employeeCount === 1 ? '' : 's'}`}
                  </p>
                </div>

                <ArrowRight className="h-4 w-4 shrink-0 text-muted-foreground" />

                <div className="flex-1">
                  <Select disabled value={targetId} onValueChange={(val) => setTargetId(val || '')}>
                    <SelectTrigger className="h-10 w-full text-xs">
                      <SelectValue placeholder={`Select new ${entityLabel.toLowerCase()}...`}>
                        {selectedTarget
                          ? selectedTarget.name || selectedTarget.title || 'Untitled'
                          : undefined}
                      </SelectValue>
                    </SelectTrigger>
                    <SelectContent>
                      {filteredTargets.map((t) => (
                        <SelectItem key={t.id} value={t.id!} className="text-xs">
                          {t.name || t.title || 'Untitled'}
                        </SelectItem>
                      ))}
                    </SelectContent>
                  </Select>
                </div>
              </div>
            </div>

            {/* Affected Employees Roster Preview */}
            <div className="space-y-2">
              <div className="flex items-center justify-between">
                <Label className="text-xs font-semibold text-foreground">
                  Assigned Employees ({employeeCount})
                </Label>
              </div>

              {isLoadingEmployees ? (
                <div className="flex flex-col items-center justify-center gap-2 py-8 text-muted-foreground">
                  <Loader2 className="h-5 w-5 animate-spin text-primary" />
                  <p className="text-xs">Fetching assigned employee records...</p>
                </div>
              ) : employees.length === 0 ? (
                <div className="rounded-lg border border-dashed border-border p-4 text-center text-xs text-muted-foreground">
                  No active employees are currently assigned to this record.
                </div>
              ) : (
                <div className="max-h-56 divide-y divide-border overflow-y-auto rounded-lg border border-border bg-card">
                  {employees.map((emp) => (
                    <div key={emp.id} className="flex items-center justify-between p-2.5 text-xs">
                      <div className="flex items-center gap-2.5">
                        <ProfileAvatar
                          fallback="user"
                          src={emp.profileImageUrl}
                          className="size-6"
                        />
                        <div>
                          <p className="leading-tight font-semibold text-foreground">
                            {emp.firstName} {emp.lastName}
                          </p>
                          <p className="font-mono text-[10px] text-muted-foreground">
                            {emp.employeeCode || emp.id?.slice(0, 8)}
                          </p>
                        </div>
                      </div>
                    </div>
                  ))}
                </div>
              )}
            </div>
          </div>

          <GridifyPagination
            page={page}
            pageSize={20}
            totalCount={employeeCount}
            onPageChange={(value) =>
              setSearchParams((previous) => {
                const next = new URLSearchParams(previous);
                next.set(pageKey, String(value));
                return next;
              })
            }
          />
        </DialogBody>
        <DialogFooter className="m-0 shrink-0 flex-row items-center justify-between rounded-none border-t border-border bg-card p-4 sm:justify-between">
          <Button
            type="button"
            variant="outline"
            size="sm"
            onClick={() => onOpenChange(false)}
            className="cursor-pointer text-xs"
          >
            Cancel
          </Button>
          <Button
            type="button"
            size="sm"
            disabled
            access={access}
            className="cursor-pointer gap-1.5 text-xs font-semibold shadow-xs"
          >
            <Users className="h-3.5 w-3.5" />
            <span>Bulk Reassignment Unavailable</span>
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
};
