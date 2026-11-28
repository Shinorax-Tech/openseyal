import { employeeTarget, roleAssignmentAccess } from '@/lib/access/permissions';
import { useTabState } from '@/hooks/useTabState';
import { EmployeeAddressEditor } from '@/components/employees/EmployeeAddressEditor';
import { ProfileImageActions } from '@/components/common/ProfileImageActions';
import { EmployeePersonalEditor } from '@/components/employees/EmployeePersonalEditor';
import { RestoreEmployeeButton } from '@/components/employees/RestoreEmployeeButton';
import { WorkforceRoster } from '@/components/entity-inspector/RelationLists';
import { EmployeeAttendance, EmployeeLeaves } from '@/components/entity-inspector/EmployeeActivity';
import React, { useState } from 'react';
import { EntityLink } from '@/components/entity-inspector/EntityLink';
import { usePermissions } from '@/hooks/usePermissions';
import { useEntityInspector } from '@/hooks/useEntityInspector';
import { useQueryClient } from '@tanstack/react-query';
import {
  Phone,
  Calendar,
  CreditCard,
  Clock,
  MapPin,
  Copy,
  Check,
  UserMinus,
  Pencil,
  MoreHorizontal,
  KeyRound,
  UserX,
} from '@/components/ui/icons';
import { QueryContent } from '@/components/entity-inspector/InspectorShared';
import { Tabs, TabsList, TabsTrigger, TabsContent } from '@/components/ui/tabs';
import { Card, CardHeader, CardTitle, CardContent } from '@/components/ui/card';
import { Button } from '@/components/ui/button';
import { Badge } from '@/components/ui/badge';
import { Avatar, AvatarFallback, AvatarImage } from '@/components/ui/avatar';
import { Skeleton } from '@/components/ui/skeleton';
import {
  useSeyalFeaturesCoreHREmployeesGetEmployeeEndpoint,
  seyalFeaturesCoreHREmployeesGetEmployeeEndpoint,
  useSeyalFeaturesCoreHREmployeesTerminateEmployeeEndpoint,
} from '@/api/endpoints/core-hr/core-hr';
import { SeyalFeaturesCoreHREmployeesEmployeeResponse } from '@/api/models/seyalFeaturesCoreHREmployeesEmployeeResponse';
import { SeyalDomainEnumsSeparationType } from '@/api/models/seyalDomainEnumsSeparationType';
import { getFieldOptions } from '@/schema';
import { toast } from '@/components/ui/toast';
import { EmployeeDocumentsSubTab } from '@/components/documents/EmployeeDocumentsTab';
import { EmployeeStatusBadge, TerminateEmployeeDialog } from './EmployeeInspectorDialogs';
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuTrigger,
} from '@/components/ui/dropdown-menu';

interface EmployeeInspectorContentProps {
  employeeId: string;
  onEditEmployee?: (employee: SeyalFeaturesCoreHREmployeesEmployeeResponse) => void;
  onTransferEmployee?: (employee: SeyalFeaturesCoreHREmployeesEmployeeResponse) => void;
  onManageBranchAccess?: (employee: SeyalFeaturesCoreHREmployeesEmployeeResponse) => void;
  onInitiateSeparation?: (employee: SeyalFeaturesCoreHREmployeesEmployeeResponse) => void;
}

export const EmployeeInspectorContent: React.FC<EmployeeInspectorContentProps> = ({
  employeeId,
  onEditEmployee,
  onTransferEmployee,
  onManageBranchAccess,
  onInitiateSeparation,
}) => {
  const permissions = usePermissions();
  const { can, check, profile } = permissions;
  const { setParam } = useEntityInspector();
  const activeTab = useTabState({
    storageKey: 'inspector-employee',
    param: 'inspectTab',
    tabs: [
      'overview',
      'contact',
      'payroll',
      'separation',
      'documents',
      'roles',
      'team',
      ...(can('attendance.read') ? ['attendance'] : []),
      ...(can('leaves.read') ? ['leaves'] : []),
    ],
    defaultTab: 'overview',
  });
  const setActiveTab = (tab: string) => setParam('inspectTab', tab);

  const [addressEditor, setAddressEditor] = useState(false);
  const [personalEditor, setPersonalEditor] = useState<'contact' | 'bank' | null>(null);
  const [copiedField, setCopiedField] = useState<string | null>(null);
  const [isTerminateDialogOpen, setIsTerminateDialogOpen] = useState(false);
  const [separationType, setSeparationType] = useState<SeyalDomainEnumsSeparationType>(
    SeyalDomainEnumsSeparationType.Termination,
  );
  const [lastWorkingDay, setLastWorkingDay] = useState<string | null>(null);
  const [separationReason, setSeparationReason] = useState('');
  const separationTypes = getFieldOptions('EmployeeSeparations', 'separationType');
  const terminateEmployee = useSeyalFeaturesCoreHREmployeesTerminateEmployeeEndpoint();
  const queryClient = useQueryClient();

  const {
    data: employee,
    isLoading,
    isError,
    refetch,
  } = useSeyalFeaturesCoreHREmployeesGetEmployeeEndpoint(employeeId || '', {
    query: {
      enabled: Boolean(employeeId),
    },
  });

  const manageAccess = check(
    'employees.manage',
    employee ? employeeTarget(employee, profile?.employeeId) : {},
  );
  const canManage = manageAccess.allowed;
  const handleCopy = (text: string, fieldName: string) => {
    if (!text) return;
    navigator.clipboard.writeText(text);
    setCopiedField(fieldName);
    setTimeout(() => setCopiedField(null), 2000);
  };

  const handleTerminateEmployee = async () => {
    if (!canManage || !employeeId || !lastWorkingDay) return;
    try {
      await terminateEmployee.mutateAsync({
        id: employeeId,
        data: {
          separationType,
          lastWorkingDay,
          reason: separationReason.trim() || undefined,
        },
      });
      toast.add({
        title: 'Employee terminated',
        description: `${fullName} has been offboarded.`,
        type: 'success',
      });
      setIsTerminateDialogOpen(false);
      setLastWorkingDay(null);
      setSeparationReason('');
      await refetch();
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['/api/v1/employees'] }),
        queryClient.invalidateQueries({ queryKey: ['/api/v1/separations'] }),
      ]);
    } catch {
      toast.add({
        title: 'Termination failed',
        description: 'Could not terminate this employee. Please try again.',
        type: 'error',
      });
    }
  };

  const maskAccountNumber = (acc?: string | null) => {
    if (!acc) return '-';
    if (acc.length <= 4) return acc;
    return `•••• •••• ${acc.slice(-4)}`;
  };

  const fullName =
    [employee?.firstName, employee?.lastName].filter(Boolean).join(' ') || 'Employee Profile';

  const actions = (
    <div className="flex items-center gap-2">
      {employee && onEditEmployee && (
        <Button
          variant="outline"
          size="sm"
          access={manageAccess}
          onClick={() => onEditEmployee(employee)}
          className="h-8 cursor-pointer gap-1.5 text-xs font-medium"
        >
          <Pencil className="h-3.5 w-3.5 text-primary" />
          <span>Edit</span>
        </Button>
      )}

      {employee &&
        (onTransferEmployee ||
          onManageBranchAccess ||
          (canManage && !employee.separationDetails)) && (
          <DropdownMenu>
            <DropdownMenuTrigger
              render={
                <Button
                  variant="ghost"
                  size="icon-sm"
                  className="h-8 w-8 cursor-pointer"
                  aria-label="More employee actions"
                />
              }
            >
              <MoreHorizontal className="h-4 w-4" />
            </DropdownMenuTrigger>
            <DropdownMenuContent align="end">
              {onTransferEmployee && (
                <DropdownMenuItem
                  access={manageAccess}
                  onClick={() => onTransferEmployee(employee)}
                >
                  Transfer employee
                </DropdownMenuItem>
              )}
              {onManageBranchAccess && (
                <DropdownMenuItem
                  access={roleAssignmentAccess(permissions, employee, profile?.employeeId)}
                  onClick={() => onManageBranchAccess(employee)}
                >
                  <KeyRound className="mr-2 h-3.5 w-3.5" />
                  Manage branch access
                </DropdownMenuItem>
              )}
              {canManage && !employee.separationDetails && (
                <DropdownMenuItem
                  className="text-destructive focus:text-destructive"
                  onClick={() => {
                    setSeparationType(SeyalDomainEnumsSeparationType.Termination);
                    setLastWorkingDay(null);
                    setSeparationReason('');
                    setIsTerminateDialogOpen(true);
                  }}
                >
                  <UserX className="mr-2 h-3.5 w-3.5" />
                  Terminate employee
                </DropdownMenuItem>
              )}
            </DropdownMenuContent>
          </DropdownMenu>
        )}

      {employee && !employee.separationDetails && onInitiateSeparation && (
        <Button
          variant="ghost"
          size="sm"
          onClick={() => onInitiateSeparation(employee)}
          className="h-8 cursor-pointer gap-1.5 text-xs font-medium text-destructive hover:bg-destructive-soft hover:text-destructive"
        >
          <UserMinus className="h-3.5 w-3.5" />
          <span>Offboard</span>
        </Button>
      )}
    </div>
  );
  const content = (
    <>
      {/* Content Body */}
      {isLoading ? (
        <div className="flex flex-col gap-6 overflow-y-auto p-6">
          <div className="flex items-start gap-4">
            <Skeleton className="h-16 w-16 shrink-0 rounded-2xl" />
            <div className="flex-1 space-y-2">
              <Skeleton className="h-6 w-48" />
              <Skeleton className="h-4 w-32" />
              <Skeleton className="h-4 w-60" />
            </div>
          </div>
          <Skeleton className="h-9 w-full rounded-lg" />
          <div className="space-y-3">
            <Skeleton className="h-28 w-full rounded-xl" />
            <Skeleton className="h-28 w-full rounded-xl" />
          </div>
        </div>
      ) : isError || !employee ? (
        <QueryContent query={{ isPending: false, isError: true, refetch }}>{null}</QueryContent>
      ) : (
        <div className="flex-1 overflow-y-auto">
          {personalEditor && (
            <EmployeePersonalEditor
              key={`${employee.id}-${personalEditor}`}
              employee={employee}
              type={personalEditor}
              onClose={() => setPersonalEditor(null)}
              onSaved={async () => {
                await refetch();
                await queryClient.invalidateQueries({ queryKey: ['/api/v1/employees'] });
              }}
            />
          )}
          {addressEditor && (
            <EmployeeAddressEditor
              key={employee.id}
              employeeId={employee.id!}
              address={employee.address}
              readAddress={async () =>
                (await seyalFeaturesCoreHREmployeesGetEmployeeEndpoint(employee.id!)).address
              }
              onClose={() => setAddressEditor(false)}
              onSaved={async () => {
                await refetch();
                await queryClient.invalidateQueries({ queryKey: ['/api/v1/employees'] });
              }}
            />
          )}
          {/* Identity Hero Section */}
          <div className="border-b border-border bg-card px-6 py-5">
            <div className="flex items-center gap-4">
              <Avatar className="size-16 rounded-2xl border border-border shadow-xs after:hidden">
                {employee.profileImageUrl && (
                  <AvatarImage
                    src={employee.profileImageUrl}
                    alt={fullName}
                    className="rounded-2xl"
                  />
                )}
                <AvatarFallback
                  variant="user"
                  className="rounded-2xl bg-primary font-serif text-lg font-bold text-primary-foreground"
                />
              </Avatar>

              <div className="min-w-0 flex-1">
                {canManage && <RestoreEmployeeButton employee={employee} onSaved={refetch} />}
                <div className="mb-1 flex flex-wrap items-center gap-2.5">
                  <h2 className="truncate font-serif text-xl font-bold text-foreground">
                    {fullName}
                  </h2>
                  <EmployeeStatusBadge status={employee.status} />
                  <div className="ml-auto">{actions}</div>
                </div>

                <div className="mb-2 flex flex-wrap items-center gap-2 text-sm text-muted-foreground">
                  <EntityLink
                    type="designation"
                    id={employee.designationId}
                    label={employee.designationTitle || 'Unassigned'}
                  />
                  {employee.departmentName && (
                    <>
                      <span aria-hidden>·</span>
                      <EntityLink
                        type="department"
                        id={employee.departmentId}
                        label={employee.departmentName}
                      />
                    </>
                  )}
                </div>

                <div className="flex flex-wrap items-center gap-2 text-xs">
                  {employee.employeeCode && (
                    <Badge
                      variant="outline"
                      className="rounded-md border-border/80 bg-muted/60 px-2 py-0.5 font-mono text-[11px] font-medium text-foreground"
                    >
                      {employee.employeeCode}
                    </Badge>
                  )}
                  {Array.isArray(employee.roleAssignments) &&
                  employee.roleAssignments.length > 0 ? (
                    <div className="flex flex-wrap items-center gap-1">
                      {employee.roleAssignments.map((assignment) => (
                        <Badge
                          key={assignment.id}
                          variant="outline"
                          className="px-1.5 py-0 text-[10px] font-normal"
                        >
                          <EntityLink
                            type="role"
                            id={assignment.roleId}
                            label={assignment.roleName}
                          />{' '}
                          ·{' '}
                          {assignment.directReportsOnly
                            ? 'Direct reports'
                            : assignment.departmentId
                              ? assignment.departmentName || 'Department'
                              : assignment.branchId
                                ? assignment.branchName ||
                                  `Branch ${assignment.branchId.slice(0, 8)}`
                                : 'Global'}
                        </Badge>
                      ))}
                    </div>
                  ) : Array.isArray(employee.roles) && employee.roles.length > 0 ? (
                    <div className="flex items-center gap-1">
                      {employee.roles.map((role) => (
                        <Badge
                          key={role}
                          variant="outline"
                          className="px-1.5 py-0 text-[10px] font-normal"
                        >
                          {role}
                        </Badge>
                      ))}
                    </div>
                  ) : null}
                </div>
              </div>
            </div>
          </div>

          {/* Tabbed Navigation */}
          <div className="p-6">
            {canManage && (
              <div className="mb-4">
                <ProfileImageActions
                  resource="employees"
                  id={employee.id!}
                  imageUrl={employee.profileImageUrl}
                  token={employee.profileImageConcurrencyToken}
                  onSaved={async () => {
                    await refetch();
                  }}
                />
              </div>
            )}
            <Tabs value={activeTab} onValueChange={setActiveTab}>
              <TabsList className="mb-5 flex h-auto w-full flex-wrap rounded-lg border border-border/50 bg-muted/60 p-1">
                <TabsTrigger
                  value="overview"
                  className="h-7 cursor-pointer rounded-md text-xs font-medium text-muted-foreground transition-all select-none hover:text-foreground focus:outline-none focus-visible:ring-0 focus-visible:outline-none data-selected:bg-background data-selected:font-semibold data-selected:text-foreground data-selected:shadow-2xs"
                >
                  Overview
                </TabsTrigger>
                <TabsTrigger
                  value="contact"
                  className="h-7 cursor-pointer rounded-md text-xs font-medium text-muted-foreground transition-all select-none hover:text-foreground focus:outline-none focus-visible:ring-0 focus-visible:outline-none data-selected:bg-background data-selected:font-semibold data-selected:text-foreground data-selected:shadow-2xs"
                >
                  Contact & Bio
                </TabsTrigger>
                <TabsTrigger
                  value="payroll"
                  className="h-7 cursor-pointer rounded-md text-xs font-medium text-muted-foreground transition-all select-none hover:text-foreground focus:outline-none focus-visible:ring-0 focus-visible:outline-none data-selected:bg-background data-selected:font-semibold data-selected:text-foreground data-selected:shadow-2xs"
                >
                  Bank & Payroll
                </TabsTrigger>
                <TabsTrigger
                  value="separation"
                  className="h-7 cursor-pointer rounded-md text-xs font-medium text-muted-foreground transition-all select-none hover:text-foreground focus:outline-none focus-visible:ring-0 focus-visible:outline-none data-selected:bg-background data-selected:font-semibold data-selected:text-foreground data-selected:shadow-2xs"
                >
                  Separation
                </TabsTrigger>
                <TabsTrigger
                  value="documents"
                  className="h-7 cursor-pointer rounded-md text-xs font-medium text-muted-foreground transition-all select-none hover:text-foreground focus:outline-none focus-visible:ring-0 focus-visible:outline-none data-selected:bg-background data-selected:font-semibold data-selected:text-foreground data-selected:shadow-2xs"
                >
                  Documents
                </TabsTrigger>
                {can('attendance.read') && <TabsTrigger value="attendance">Attendance</TabsTrigger>}
                {can('leaves.read') && <TabsTrigger value="leaves">Leaves</TabsTrigger>}
                <TabsTrigger value="roles">Roles</TabsTrigger>
                <TabsTrigger value="team">Team</TabsTrigger>
              </TabsList>

              {can('attendance.read') && (
                <TabsContent value="attendance">
                  {activeTab === 'attendance' && employeeId && (
                    <EmployeeAttendance id={employeeId} />
                  )}
                </TabsContent>
              )}
              {can('leaves.read') && (
                <TabsContent value="leaves">
                  {activeTab === 'leaves' && employeeId && <EmployeeLeaves id={employeeId} />}
                </TabsContent>
              )}
              <TabsContent value="roles">
                <Card>
                  <CardHeader>
                    <CardTitle>Role assignments</CardTitle>
                  </CardHeader>
                  <CardContent>
                    {employee.roleAssignments?.length ? (
                      <ul className="divide-y">
                        {employee.roleAssignments.map((assignment) => (
                          <li key={assignment.id} className="space-y-1 py-3">
                            <p className="text-sm font-medium">
                              <EntityLink
                                type="role"
                                id={assignment.roleId}
                                label={assignment.roleName}
                              />
                            </p>
                            <div className="flex flex-wrap gap-2 text-xs text-muted-foreground">
                              {assignment.branchId && (
                                <EntityLink
                                  type="branch"
                                  id={assignment.branchId}
                                  label={assignment.branchName}
                                />
                              )}
                              {assignment.departmentId && (
                                <EntityLink
                                  type="department"
                                  id={assignment.departmentId}
                                  label={assignment.departmentName}
                                />
                              )}
                              {!assignment.branchId && !assignment.departmentId && (
                                <span>Global</span>
                              )}
                              {assignment.directReportsOnly && <span>Direct reports only</span>}
                            </div>
                          </li>
                        ))}
                      </ul>
                    ) : (
                      <p className="text-sm text-muted-foreground">
                        {employee.roles?.join(', ') || 'No role assignments.'}
                      </p>
                    )}
                  </CardContent>
                </Card>
              </TabsContent>
              <TabsContent value="team">
                {activeTab === 'team' && employeeId && (
                  <WorkforceRoster field="supervisorId" id={employeeId} />
                )}
              </TabsContent>
              {/* TAB 1: OVERVIEW */}
              <TabsContent value="overview" className="space-y-4 focus-visible:outline-none">
                <div className="grid gap-4 sm:grid-cols-2">
                  <Card className="gap-3">
                    <CardHeader>
                      <CardTitle className="text-sm">Supervised by</CardTitle>
                    </CardHeader>
                    <CardContent>
                      {employee.supervisors?.length ? (
                        <ul className="space-y-3">
                          {employee.supervisors.map((supervisor) => (
                            <li
                              key={`${supervisor.employeeId}:${supervisor.type}`}
                              className="flex flex-wrap items-center justify-between gap-2"
                            >
                              <EntityLink
                                type="employee"
                                id={supervisor.employeeId}
                                label={supervisor.name}
                              />
                              <Badge variant="outline">{supervisor.type}</Badge>
                            </li>
                          ))}
                        </ul>
                      ) : (
                        <p className="text-sm text-muted-foreground">No supervisors assigned.</p>
                      )}
                    </CardContent>
                  </Card>
                  <Card className="gap-3">
                    <CardHeader>
                      <CardTitle className="text-sm">Supervises</CardTitle>
                    </CardHeader>
                    <CardContent>
                      {activeTab === 'overview' && employeeId && (
                        <WorkforceRoster field="supervisorId" id={employeeId} compact />
                      )}
                      <Button
                        variant="ghost"
                        size="sm"
                        className="mt-2"
                        onClick={() => setActiveTab('team')}
                      >
                        View full team
                      </Button>
                    </CardContent>
                  </Card>
                </div>
                <Card className="gap-0 rounded-xl border border-border/80 bg-card p-0 shadow-2xs">
                  <CardHeader className="border-b border-border/50 p-4 pb-2">
                    <CardTitle className="text-xs font-semibold text-foreground">
                      Organization
                    </CardTitle>
                  </CardHeader>
                  <CardContent className="p-4 pt-3">
                    <div className="grid grid-cols-1 gap-4 text-xs sm:grid-cols-2">
                      <div>
                        <span className="mb-0.5 block text-[11px] text-muted-foreground">
                          Department
                        </span>
                        <span className="font-medium text-foreground">
                          <EntityLink
                            type="department"
                            id={employee.departmentId}
                            label={employee.departmentName}
                          />
                        </span>
                      </div>
                      <div>
                        <span className="mb-0.5 block text-[11px] text-muted-foreground">
                          Designation
                        </span>
                        <span className="font-medium text-foreground">
                          <EntityLink
                            type="designation"
                            id={employee.designationId}
                            label={employee.designationTitle}
                          />
                        </span>
                      </div>
                      <div>
                        <span className="mb-0.5 block text-[11px] text-muted-foreground">
                          Location / Branch
                        </span>
                        <div className="flex items-center gap-1.5">
                          <MapPin className="h-3.5 w-3.5 shrink-0 text-muted-foreground" />
                          <span className="font-medium text-foreground">
                            <EntityLink
                              type="branch"
                              id={employee.branchId}
                              label={employee.branchName}
                            />
                          </span>
                        </div>
                      </div>
                    </div>
                  </CardContent>
                </Card>

                <Card className="gap-0 rounded-xl border border-border/80 bg-card p-0 shadow-2xs">
                  <CardHeader className="border-b border-border/50 p-4 pb-2">
                    <CardTitle className="text-xs font-semibold text-foreground">
                      Schedule & Employment
                    </CardTitle>
                  </CardHeader>
                  <CardContent className="p-4 pt-3">
                    <div className="grid grid-cols-1 gap-4 text-xs sm:grid-cols-2">
                      <div>
                        <span className="mb-0.5 block text-[11px] text-muted-foreground">
                          Shift Schedule
                        </span>
                        <div className="flex items-center gap-1.5">
                          <Clock className="h-3.5 w-3.5 shrink-0 text-muted-foreground" />
                          <span className="font-medium text-foreground">
                            <EntityLink
                              type="shift"
                              id={employee.shiftId}
                              label={employee.shiftName}
                            />
                          </span>
                        </div>
                      </div>
                      <div>
                        <span className="mb-0.5 block text-[11px] text-muted-foreground">
                          Work-Week Profile
                        </span>
                        <span className="font-medium text-foreground">
                          <EntityLink
                            type="workWeekProfile"
                            id={employee.workWeekProfileId}
                            label={employee.workWeekProfileName}
                          />
                        </span>
                      </div>
                      <div>
                        <span className="mb-0.5 block text-[11px] text-muted-foreground">
                          Date of Joining
                        </span>
                        <div className="flex items-center gap-1.5">
                          <Calendar className="h-3.5 w-3.5 shrink-0 text-muted-foreground" />
                          <span className="font-mono font-medium text-foreground">
                            {employee.joinedAt || '-'}
                          </span>
                        </div>
                      </div>
                      <div>
                        <span className="mb-0.5 block text-[11px] text-muted-foreground">
                          Relieving Date
                        </span>
                        <span className="font-mono font-medium text-foreground">
                          {employee.exitDate || 'Present'}
                        </span>
                      </div>
                    </div>
                  </CardContent>
                </Card>
              </TabsContent>

              {/* TAB 2: CONTACT & BIO */}
              <TabsContent value="contact" className="space-y-4 focus-visible:outline-none">
                {
                  <Button
                    variant="outline"
                    size="sm"
                    access={manageAccess}
                    onClick={() => setPersonalEditor('contact')}
                  >
                    Edit contact information
                  </Button>
                }
                <Card className="gap-0 rounded-xl border border-border/80 bg-card p-0 shadow-2xs">
                  <CardHeader className="border-b border-border/50 p-4 pb-2">
                    <CardTitle className="text-xs font-semibold text-foreground">
                      Contact Information
                    </CardTitle>
                  </CardHeader>
                  <CardContent className="p-4 pt-3">
                    <div className="space-y-3 text-xs">
                      <div className="flex items-center justify-between rounded-lg border border-border/50 bg-muted/30 p-2.5">
                        <div>
                          <span className="block text-[11px] text-muted-foreground">
                            Corporate Email
                          </span>
                          <span className="font-mono font-medium text-foreground">
                            {employee.email || '-'}
                          </span>
                        </div>
                        {employee.email && (
                          <Button
                            variant="ghost"
                            size="icon-xs"
                            onClick={() => handleCopy(employee.email!, 'workEmail')}
                            title="Copy email"
                          >
                            {copiedField === 'workEmail' ? (
                              <Check className="h-3.5 w-3.5 text-success" />
                            ) : (
                              <Copy className="h-3.5 w-3.5 text-muted-foreground" />
                            )}
                          </Button>
                        )}
                      </div>

                      <div className="flex items-center justify-between rounded-lg border border-border/50 bg-muted/30 p-2.5">
                        <div>
                          <span className="block text-[11px] text-muted-foreground">
                            Personal Email
                          </span>
                          <span className="font-mono font-medium text-foreground">
                            {employee.contact?.email || 'Not on file'}
                          </span>
                        </div>
                        {employee.contact?.email && (
                          <Button
                            variant="ghost"
                            size="icon-xs"
                            onClick={() => handleCopy(employee.contact!.email!, 'personalEmail')}
                            title="Copy personal email"
                          >
                            {copiedField === 'personalEmail' ? (
                              <Check className="h-3.5 w-3.5 text-success" />
                            ) : (
                              <Copy className="h-3.5 w-3.5 text-muted-foreground" />
                            )}
                          </Button>
                        )}
                      </div>

                      <div className="grid grid-cols-1 gap-4 pt-1 sm:grid-cols-2">
                        <div>
                          <span className="mb-0.5 block text-[11px] text-muted-foreground">
                            Primary Phone
                          </span>
                          <div className="flex items-center gap-1.5">
                            <Phone className="h-3.5 w-3.5 text-muted-foreground" />
                            <span className="font-mono font-medium text-foreground">
                              {employee.contact?.phone || '-'}
                            </span>
                          </div>
                        </div>
                        <div>
                          <span className="mb-0.5 block text-[11px] text-muted-foreground">
                            Emergency Phone
                          </span>
                          <span className="font-mono font-medium text-foreground">
                            {employee.contact?.alternatePhone || '-'}
                          </span>
                        </div>
                      </div>
                    </div>
                  </CardContent>
                </Card>

                <Card className="gap-0 rounded-xl border border-border/80 bg-card p-0 shadow-2xs">
                  <CardHeader className="border-b border-border/50 p-4 pb-2">
                    <CardTitle className="text-xs font-semibold text-foreground">
                      Personal Details
                    </CardTitle>
                  </CardHeader>
                  <CardContent className="p-4 pt-3">
                    <div className="grid grid-cols-1 gap-4 text-xs sm:grid-cols-3">
                      <div>
                        <span className="mb-0.5 block text-[11px] text-muted-foreground">
                          Date of Birth
                        </span>
                        <span className="font-mono font-medium text-foreground">
                          {employee.dateOfBirth || '-'}
                        </span>
                      </div>
                      <div>
                        <span className="mb-0.5 block text-[11px] text-muted-foreground">
                          Children
                        </span>
                        <span className="font-medium text-foreground">
                          {employee.numberOfChildren ?? 0}
                        </span>
                      </div>
                      <div>
                        <span className="mb-0.5 block text-[11px] text-muted-foreground">
                          Specially Abled
                        </span>
                        <span className="font-medium text-foreground">
                          {employee.isSpeciallyAbled ? 'Yes' : 'No'}
                        </span>
                      </div>
                    </div>
                  </CardContent>
                </Card>
                <Card className="gap-0 rounded-xl border p-4">
                  <div className="flex items-center justify-between gap-3">
                    <h3 className="text-sm font-semibold">Residential address</h3>
                    {
                      <Button
                        variant="outline"
                        size="sm"
                        access={manageAccess}
                        onClick={() => setAddressEditor(true)}
                      >
                        Edit address
                      </Button>
                    }
                  </div>
                  <p className="mt-3 text-sm text-muted-foreground">
                    {[
                      employee.address?.addressLine,
                      employee.address?.city,
                      employee.address?.state,
                      employee.address?.zip,
                      employee.address?.country,
                    ]
                      .filter(Boolean)
                      .join(', ') || 'No address on file'}
                  </p>
                </Card>
              </TabsContent>

              {/* TAB 3: BANK & PAYROLL */}
              <TabsContent value="payroll" className="space-y-4 focus-visible:outline-none">
                {
                  <Button
                    variant="outline"
                    size="sm"
                    access={manageAccess}
                    onClick={() => setPersonalEditor('bank')}
                  >
                    Edit bank details
                  </Button>
                }
                <Card className="gap-0 rounded-xl border border-border/80 bg-card p-0 shadow-2xs">
                  <CardHeader className="flex flex-row items-center gap-2 space-y-0 border-b border-border/50 p-4 pb-2">
                    <CreditCard className="h-4 w-4 text-muted-foreground" />
                    <CardTitle className="text-xs font-semibold text-foreground">
                      Salary & Bank Details
                    </CardTitle>
                  </CardHeader>
                  <CardContent className="p-4 pt-3">
                    <div className="grid grid-cols-1 gap-4 text-xs sm:grid-cols-2">
                      <div>
                        <span className="mb-0.5 block text-[11px] text-muted-foreground">
                          Bank Name
                        </span>
                        <span className="font-medium text-foreground">
                          {employee.bankDetail?.bankName || 'Not configured'}
                        </span>
                      </div>

                      <div>
                        <span className="mb-0.5 block text-[11px] text-muted-foreground">
                          Account Number
                        </span>
                        <span className="font-mono font-medium text-foreground">
                          {maskAccountNumber(employee.bankDetail?.accountNumber)}
                        </span>
                      </div>

                      <div>
                        <span className="mb-0.5 block text-[11px] text-muted-foreground">
                          Routing / IFSC Code
                        </span>
                        <span className="font-mono font-medium text-foreground">
                          {employee.bankDetail?.bankRoutingCode || '-'}
                        </span>
                      </div>

                      <div>
                        <span className="mb-0.5 block text-[11px] text-muted-foreground">
                          Tax ID / PAN
                        </span>
                        <span className="font-mono font-medium text-foreground">
                          {employee.bankDetail?.nationalTaxId || '-'}
                        </span>
                      </div>
                    </div>
                  </CardContent>
                </Card>
              </TabsContent>

              {/* TAB 4: SEPARATION */}
              <TabsContent value="separation" className="space-y-4 focus-visible:outline-none">
                {employee.separationDetails ? (
                  <Card className="gap-0 rounded-xl border border-destructive/20 bg-card p-0 shadow-2xs">
                    <CardHeader className="flex flex-row items-center justify-between space-y-0 border-b border-border/50 p-4 pb-2">
                      <CardTitle className="text-xs font-semibold text-foreground">
                        Separation Details
                      </CardTitle>
                      <Badge variant="destructive" className="text-[10px]">
                        {employee.separationDetails.separationType || 'Separated'}
                      </Badge>
                    </CardHeader>
                    <CardContent className="p-4 pt-3">
                      <div className="mb-3 grid grid-cols-1 gap-4 text-xs sm:grid-cols-2">
                        <div>
                          <span className="mb-0.5 block text-[11px] text-muted-foreground">
                            Notice Date
                          </span>
                          <span className="font-mono font-medium text-foreground">
                            {employee.separationDetails.noticeDate || '-'}
                          </span>
                        </div>
                        <div>
                          <span className="mb-0.5 block text-[11px] text-muted-foreground">
                            Last Working Day
                          </span>
                          <span className="font-mono font-medium text-foreground">
                            {employee.separationDetails.lastWorkingDay || '-'}
                          </span>
                        </div>
                        <div>
                          <span className="mb-0.5 block text-[11px] text-muted-foreground">
                            Settlement
                          </span>
                          <span className="font-medium text-foreground">
                            {employee.separationDetails.settlementDone ? 'Completed' : 'Pending'}
                          </span>
                        </div>
                        <div>
                          <span className="mb-0.5 block text-[11px] text-muted-foreground">
                            Settlement Date
                          </span>
                          <span className="font-mono font-medium text-foreground">
                            {employee.separationDetails.settlementDate || '-'}
                          </span>
                        </div>
                      </div>

                      {employee.separationDetails.reason && (
                        <div className="border-t border-border/60 pt-2 text-xs">
                          <span className="mb-0.5 block text-[11px] text-muted-foreground">
                            Reason:
                          </span>
                          <p className="text-foreground">{employee.separationDetails.reason}</p>
                        </div>
                      )}
                    </CardContent>
                  </Card>
                ) : (
                  <Card className="rounded-xl border border-border/80 bg-card p-6 text-center">
                    <div className="mx-auto mb-2 flex h-8 w-8 items-center justify-center rounded-full bg-success-soft text-success">
                      <Check className="h-4 w-4" />
                    </div>
                    <h4 className="mb-1 text-xs font-semibold text-foreground">
                      Active Employment
                    </h4>
                    <p className="mx-auto mb-4 max-w-xs text-xs text-muted-foreground">
                      No separation notice has been initiated.
                    </p>
                    {onInitiateSeparation && (
                      <Button
                        variant="outline"
                        size="sm"
                        onClick={() => onInitiateSeparation(employee)}
                        className="cursor-pointer text-xs font-medium"
                      >
                        Initiate Separation
                      </Button>
                    )}
                  </Card>
                )}
              </TabsContent>
              <TabsContent value="documents" className="space-y-4 focus-visible:outline-none">
                {employeeId && activeTab === 'documents' && (
                  <EmployeeDocumentsSubTab
                    employeeId={employeeId}
                    employeeName={fullName}
                    uploadAccess={manageAccess}
                  />
                )}
              </TabsContent>
            </Tabs>
          </div>
        </div>
      )}
      <TerminateEmployeeDialog
        open={isTerminateDialogOpen}
        onOpenChange={setIsTerminateDialogOpen}
        fullName={fullName}
        separationType={separationType}
        onSeparationTypeChange={setSeparationType}
        separationTypes={separationTypes}
        lastWorkingDay={lastWorkingDay}
        onLastWorkingDayChange={setLastWorkingDay}
        separationReason={separationReason}
        onSeparationReasonChange={setSeparationReason}
        pending={terminateEmployee.isPending}
        onSubmit={handleTerminateEmployee}
      />
    </>
  );
  return content;
};
