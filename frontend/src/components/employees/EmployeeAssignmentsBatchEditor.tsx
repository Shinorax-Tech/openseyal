import { DialogGrid } from '@/components/ui/dialog';
import type { SeyalFeaturesCoreHREmployeesRoleAssignmentResponse as RoleGrantResponse } from '@/api/models';
import { capability } from '@/lib/access/permissions';
import { usePermissions } from '@/hooks/usePermissions';
import { allowed, denied, employeeTarget, roleAssignmentAccess } from '@/lib/access/permissions';
import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import { useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import * as api from '@/api/endpoints/core-hr/core-hr';
import {
  SeyalDomainEntitiesSupervisorType,
  type SeyalFeaturesCoreHREmployeesEmployeeResponse as Employee,
  type SeyalFeaturesCoreHREmployeesRoleAssignmentInput as Grant,
  type SeyalFeaturesCoreHREmployeesSupervisorsSupervisorInput as Supervisor,
} from '@/api/models';
import { loadRoleOptions } from '@/api/searchLoaders';
import { BatchEditorDialog } from '@/components/common/BatchEditorDialog';
import { BatchResults } from '@/components/common/BatchResults';
import { ConfirmDialog } from '@/components/common/ConfirmDialog';
import { SearchSelect } from '@/components/common/SearchSelect';
import { Button } from '@/components/ui/button';
import { useHrBatchEditor } from '@/hooks/useHrBatchEditor';
import { ifMatch } from '@/lib/batchEditor';
import { getErrorMessage } from '@/lib/errorUtils';
import { getBatchConstraints } from '@/schema';

const { loadEmployeeOptions } = createLookupLoaders(LookupContext.OnboardingTarget);
const { loadBranchOptions, loadDepartmentOptions } = createLookupLoaders(
  LookupContext.RoleAssignmentTarget,
);

type Scope = 'Global' | 'Branch' | 'Department' | 'Direct reports';
interface GrantDraft
  extends
    Grant,
    Pick<RoleGrantResponse, 'canEdit' | 'canDelete' | 'editDenialReason' | 'deleteDenialReason'> {
  key: string;
  scope: Scope;
  roleName?: string;
  branchName?: string | null;
  departmentName?: string | null;
}
interface SupervisorDraft extends Supervisor {
  key: string;
  name?: string;
}
function draft(employee: Employee) {
  return {
    key: employee.id!,
    id: employee.id!,
    name: `${employee.firstName ?? ''} ${employee.lastName ?? ''}`.trim(),
    token: employee.concurrencyToken,
    grants: (employee.roleAssignments ?? []).map((grant): GrantDraft => ({
      ...grant,
      key: crypto.randomUUID(),
      scope: grant.directReportsOnly
        ? 'Direct reports'
        : grant.departmentId
          ? 'Department'
          : grant.branchId
            ? 'Branch'
            : 'Global',
    })),
    supervisors: (employee.supervisors ?? []).map((supervisor): SupervisorDraft => ({
      key: crypto.randomUUID(),
      supervisorId: supervisor.employeeId,
      type: supervisor.type,
      name: supervisor.name,
    })),
  };
}
export function EmployeeAssignmentsBatchEditor({
  employees,
  type,
  onClose,
  onSaved,
}: {
  employees: Employee[];
  type: 'roles' | 'supervisors';
  onClose: () => void;
  onSaved: () => void;
}) {
  const permissions = usePermissions();
  const authorized = employees.every((employee) =>
    type === 'roles'
      ? roleAssignmentAccess(permissions, employee, permissions.profile?.employeeId).allowed
      : permissions.check(
          'employees.manage',
          employeeTarget(employee, permissions.profile?.employeeId),
        ).allowed,
  );
  const editor = useHrBatchEditor(employees.map(draft));
  const [confirm, setConfirm] = useState(false);
  const client = useQueryClient();
  const limit = getBatchConstraints('Employees')?.MaxUpdate;
  const scopes: Scope[] = ['Global', 'Branch', 'Department', 'Direct reports'];
  const supervisorTypes = Object.values(SeyalDomainEntitiesSupervisorType).map((value) => ({
    value,
    label: value,
  }));
  const save = () =>
    editor.submit(
      async (rows) => {
        if (!authorized) throw new Error('Some employees are outside your editing access.');
        if (limit && rows.length > limit) throw new Error(`Select at most ${limit} employees.`);
        for (const row of rows) {
          if (!row.token) throw new Error('Reload employees before saving.');
          if (type === 'roles') {
            const keys = row.grants.map(
              (grant) =>
                `${grant.roleId}:${grant.branchId}:${grant.departmentId}:${grant.directReportsOnly}`,
            );
            if (
              row.grants.some(
                (grant) =>
                  !grant.roleId ||
                  ((grant.scope === 'Branch' || grant.scope === 'Department') && !grant.branchId) ||
                  (grant.scope === 'Department' && !grant.departmentId),
              ) ||
              new Set(keys).size !== keys.length
            )
              throw new Error(`Complete the role grants for ${row.name} and remove duplicates.`);
          } else {
            const ids = row.supervisors.map((supervisor) => supervisor.supervisorId);
            if (
              ids.some((id) => !id || id === row.id) ||
              new Set(ids).size !== ids.length ||
              row.supervisors.filter(
                (supervisor) => supervisor.type === SeyalDomainEntitiesSupervisorType.Primary,
              ).length > 1
            )
              throw new Error(
                `Review supervisors for ${row.name}. Choose distinct people and at most one primary supervisor.`,
              );
          }
        }
        return type === 'roles'
          ? api.seyalFeaturesCoreHREmployeesBatchUpdateEmployeeRolesEndpoint({
              updates: rows.map((row) => ({
                id: row.id,
                ifMatch: ifMatch(row.token),
                assignments: row.grants.map((grant) => ({
                  roleId: grant.roleId,
                  branchId: grant.branchId,
                  departmentId: grant.departmentId,
                  directReportsOnly: grant.directReportsOnly,
                })),
              })),
            })
          : api.seyalFeaturesCoreHREmployeesSupervisorsBatchUpdateSupervisorsEndpoint({
              items: rows.map((row) => ({
                id: row.id,
                ifMatch: ifMatch(row.token),
                supervisors: row.supervisors.map(({ supervisorId, type }) => ({
                  supervisorId,
                  type,
                })),
              })),
            });
      },
      async () => {
        await client.invalidateQueries({
          predicate: (query) =>
            typeof query.queryKey[0] === 'string' &&
            (query.queryKey[0].startsWith('/api/v1/employees') ||
              query.queryKey[0] === '/api/v1/me'),
        });
        onSaved();
      },
    );
  const reload = async (id: string) => {
    try {
      const employee = await api.seyalFeaturesCoreHREmployeesGetEmployeeEndpoint(id);
      editor.update(id, draft(employee));
      editor.setFailures((current) => {
        const next = { ...current };
        delete next[id];
        return next;
      });
    } catch (err) {
      editor.setError(getErrorMessage(err));
    }
  };
  return (
    <BatchEditorDialog
      title={`Edit employee ${type}`}
      description={`Each employee's list replaces their current ${type}. An empty list removes all ${type}.${limit ? ` Maximum ${limit} employees.` : ''}`}
      busy={editor.busy}
      dirty={editor.dirty}
      onClose={onClose}
      actions={
        <Button
          access={authorized ? allowed : denied('Some employees are outside your editing access.')}
          disabled={
            editor.busy ||
            !editor.rows.length ||
            Object.values(editor.failures).some((failure) => failure.status === 412)
          }
          onClick={() => setConfirm(true)}
        >
          Review and save
        </Button>
      }
    >
      <BatchResults result={editor.result} />
      {editor.error && (
        <p role="alert" className="text-sm text-destructive">
          {editor.error}
        </p>
      )}
      <fieldset disabled={editor.busy} className="space-y-4">
        {editor.rows.map((row) => (
          <section key={row.key} className="space-y-3 rounded-xl border p-4">
            <h3 className="font-medium">{row.name}</h3>
            {editor.failures[row.key] && (
              <div className="text-sm text-destructive" role="alert">
                {editor.failures[row.key].message}
                {editor.failures[row.key].status === 412 && (
                  <Button variant="outline" size="sm" onClick={() => void reload(row.id)}>
                    Reload and discard changes for this employee
                  </Button>
                )}
              </div>
            )}
            {type === 'roles' ? (
              <>
                {row.grants.map((grant) => {
                  const update = (patch: Partial<GrantDraft>) =>
                    editor.update(row.key, {
                      grants: row.grants.map((g) => (g.key === grant.key ? { ...g, ...patch } : g)),
                    });
                  return (
                    <DialogGrid columns={2} key={grant.key} className="gap-3 rounded-lg border p-3">
                      <label className="space-y-1 text-sm">
                        Scope
                        <SearchSelect
                          disabled={grant.canEdit !== true}
                          value={grant.scope}
                          clearable={false}
                          options={scopes.map((value) => ({
                            value,
                            label: value,
                            disabled:
                              ((value === 'Global' || value === 'Direct reports') &&
                                !permissions.scopeFor('roles.manage')?.isGlobal) ||
                              (value === 'Branch' &&
                                !permissions.scopeFor('roles.manage')?.isGlobal &&
                                !permissions.scopeFor('role_assignments.manage')?.isGlobal &&
                                !permissions.scopeFor('role_assignments.manage')?.branchIds
                                  ?.length),
                          }))}
                          onValueChange={(value) =>
                            update({
                              scope: value as Scope,
                              branchId: null,
                              branchName: null,
                              departmentId: null,
                              departmentName: null,
                              roleId: '',
                              roleName: '',
                              directReportsOnly: value === 'Direct reports',
                            })
                          }
                        />
                      </label>
                      {(grant.scope === 'Branch' || grant.scope === 'Department') && (
                        <label className="space-y-1 text-sm">
                          Branch
                          <SearchSelect
                            disabled={grant.canEdit !== true}
                            value={grant.branchId}
                            initialOption={
                              grant.branchId
                                ? {
                                    value: grant.branchId,
                                    label: grant.branchName || 'Assigned branch',
                                  }
                                : null
                            }
                            loadOptions={loadBranchOptions}
                            onValueChange={(value) =>
                              update({
                                branchId: value,
                                departmentId: null,
                                departmentName: null,
                                roleId: '',
                                roleName: '',
                              })
                            }
                          />
                        </label>
                      )}
                      {grant.scope === 'Department' && (
                        <label className="space-y-1 text-sm">
                          Department
                          <SearchSelect
                            disabled={grant.canEdit !== true || !grant.branchId}
                            value={grant.departmentId ?? null}
                            initialOption={
                              grant.departmentId
                                ? {
                                    value: grant.departmentId,
                                    label: grant.departmentName || 'Assigned department',
                                  }
                                : null
                            }
                            loadOptions={(query, signal) =>
                              loadDepartmentOptions(query, signal, grant.branchId)
                            }
                            onValueChange={(value) =>
                              update({ departmentId: value, roleId: '', roleName: '' })
                            }
                          />
                        </label>
                      )}
                      <label className="space-y-1 text-sm">
                        Role
                        <SearchSelect
                          disabled={
                            grant.canEdit !== true ||
                            ((grant.scope === 'Branch' || grant.scope === 'Department') &&
                              (!grant.branchId ||
                                (grant.scope === 'Department' && !grant.departmentId)))
                          }
                          value={grant.roleId || null}
                          initialOption={
                            grant.roleId
                              ? { value: grant.roleId, label: grant.roleName || 'Assigned role' }
                              : null
                          }
                          loadOptions={(query, signal) =>
                            loadRoleOptions(
                              query,
                              signal,
                              grant.branchId,
                              grant.departmentId,
                              grant.directReportsOnly,
                            )
                          }
                          onValueChange={(value) => update({ roleId: value ?? '' })}
                        />
                      </label>
                      {grant.canEdit !== true && (
                        <p className="dialog-span-two text-xs text-muted-foreground">
                          {capability(grant.canEdit, grant.editDenialReason).reason}
                        </p>
                      )}
                      <Button
                        access={capability(grant.canDelete, grant.deleteDenialReason)}
                        variant="ghost"
                        size="sm"
                        onClick={() =>
                          editor.update(row.key, {
                            grants: row.grants.filter(
                              (g) => g.key !== grant.key || grant.canDelete !== true,
                            ),
                          })
                        }
                      >
                        Remove role
                      </Button>
                    </DialogGrid>
                  );
                })}
                {!row.grants.length && (
                  <p className="text-sm text-muted-foreground">
                    No roles. Saving removes all role grants.
                  </p>
                )}
                <Button
                  variant="outline"
                  size="sm"
                  onClick={() =>
                    editor.update(row.key, {
                      grants: [
                        ...row.grants,
                        {
                          key: crypto.randomUUID(),
                          canEdit: true,
                          canDelete: true,
                          roleId: '',
                          branchId: null,
                          departmentId: null,
                          directReportsOnly: false,
                          scope: permissions.scopeFor('roles.manage')?.isGlobal
                            ? 'Global'
                            : permissions.scopeFor('role_assignments.manage')?.isGlobal ||
                                permissions.scopeFor('role_assignments.manage')?.branchIds?.length
                              ? 'Branch'
                              : 'Department',
                        },
                      ],
                    })
                  }
                >
                  Add role
                </Button>
              </>
            ) : (
              <>
                {row.supervisors.map((supervisor) => {
                  const update = (patch: Partial<SupervisorDraft>) =>
                    editor.update(row.key, {
                      supervisors: row.supervisors.map((s) =>
                        s.key === supervisor.key ? { ...s, ...patch } : s,
                      ),
                    });
                  return (
                    <DialogGrid
                      columns={2}
                      key={supervisor.key}
                      className="gap-3 rounded-lg border p-3"
                    >
                      <label className="space-y-1 text-sm">
                        Supervisor
                        <SearchSelect
                          value={supervisor.supervisorId || null}
                          initialOption={
                            supervisor.supervisorId
                              ? {
                                  value: supervisor.supervisorId,
                                  label: supervisor.name || 'Assigned supervisor',
                                }
                              : null
                          }
                          loadOptions={loadEmployeeOptions}
                          onValueChange={(value) => update({ supervisorId: value ?? '' })}
                        />
                      </label>
                      <label className="space-y-1 text-sm">
                        Type
                        <SearchSelect
                          value={supervisor.type}
                          options={supervisorTypes}
                          clearable={false}
                          onValueChange={(value) =>
                            update({ type: value as SeyalDomainEntitiesSupervisorType })
                          }
                        />
                      </label>
                      <Button
                        variant="ghost"
                        size="sm"
                        onClick={() =>
                          editor.update(row.key, {
                            supervisors: row.supervisors.filter((s) => s.key !== supervisor.key),
                          })
                        }
                      >
                        Remove supervisor
                      </Button>
                    </DialogGrid>
                  );
                })}
                {!row.supervisors.length && (
                  <p className="text-sm text-muted-foreground">
                    No supervisors. Saving removes all supervisors.
                  </p>
                )}
                <Button
                  variant="outline"
                  size="sm"
                  onClick={() =>
                    editor.update(row.key, {
                      supervisors: [
                        ...row.supervisors,
                        {
                          key: crypto.randomUUID(),
                          supervisorId: '',
                          type: SeyalDomainEntitiesSupervisorType.Secondary,
                        },
                      ],
                    })
                  }
                >
                  Add supervisor
                </Button>
              </>
            )}
          </section>
        ))}
      </fieldset>
      <ConfirmDialog
        open={confirm}
        onOpenChange={setConfirm}
        title={`Replace ${type}?`}
        description={`Save the displayed ${type} for ${editor.rows.length} employees? Existing entries omitted from these lists will be removed.`}
        confirmLabel="Save changes"
        onConfirm={save}
      />
    </BatchEditorDialog>
  );
}
