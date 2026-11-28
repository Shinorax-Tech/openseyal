import { seyalFeaturesCoreHRInvitationsGetOnboardingRolesEndpoint as getRoles } from '@/api/endpoints/core-hr/core-hr';
import { GridifyQueryBuilder, ConditionalOperator } from '@/lib/gridify';
import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import { useId, useRef } from 'react';
import { SearchSelect } from '@/components/common/SearchSelect';

import { Button } from '@/components/ui/button';
import { Label } from '@/components/ui/label';
import { Trash2 } from '@/components/ui/icons';
import { OptionSelect } from './OptionSelect';
import { useOnboardingRoles } from './options';
import { getErrorMessage } from '@/lib/errorUtils';

import { roleScopes, type Grant, type Scope } from './roleScopes';

const { loadBranchOptions, loadDepartmentOptions } = createLookupLoaders(
  LookupContext.OnboardingTarget,
);

export function RoleGrant({
  grant,
  homeBranchId,
  onChange,
  onRemove,
  disabled,
}: {
  grant: Grant;
  homeBranchId: string;
  onChange: (patch: Partial<Grant>) => void;
  onRemove: () => void;
  disabled: boolean;
}) {
  const locationId = useId();
  const loadedScopes = useRef(new Map<string, ReturnType<typeof roleScopes>>());
  const query = useOnboardingRoles(
    grant.branchId || homeBranchId,
    grant.departmentId,
    grant.roleId,
  );
  const roles = query.data?.data ?? [];
  const role = query.data?.selected;
  const scopes = roleScopes(role);
  return (
    <fieldset disabled={disabled} className="space-y-3 rounded-lg border p-3">
      <div className="grid grid-cols-[1fr_1fr_auto] items-end gap-2">
        <div className="space-y-1.5">
          <OptionSelect
            label="Role"
            loadOptions={async (search, signal) => {
              const builder = new GridifyQueryBuilder().setPage(1).setPageSize(10);
              if (search.trim())
                builder.addCondition('name', ConditionalOperator.Contains, search.trim(), false);
              const response = await getRoles(
                {
                  ...builder.build(),
                  branchId: grant.branchId || homeBranchId,
                  departmentId: grant.departmentId || undefined,
                },
                undefined,
                signal,
              );
              for (const item of response.data ?? [])
                loadedScopes.current.set(item.id, roleScopes(item));
              return (response.data ?? []).map((item) => ({
                value: item.id,
                label: item.name,
                disabled: roleScopes(item).every((scope) => scope.disabled),
              }));
            }}
            value={grant.roleId}
            options={[
              ...(role && !roles.some((item) => item.id === role.id) ? [role] : []),
              ...roles,
            ].map((item) => ({
              value: item.id,
              label: item.name,
              disabled: roleScopes(item).every((scope) => scope.disabled),
            }))}
            disabled={disabled || query.isFetching}
            onChange={(roleId) => {
              const available = loadedScopes.current.get(roleId) ?? [];
              const scope =
                available.find((item) => item.value === grant.scope && !item.disabled)?.value ??
                available.find((item) => !item.disabled)?.value ??
                grant.scope;
              onChange({ roleId, scope });
            }}
          />
        </div>
        <OptionSelect
          label="Access scope"
          value={grant.scope}
          options={scopes}
          disabled={disabled || !role || query.isFetching}
          onChange={(scope) => onChange({ scope: scope as Scope })}
        />
        <Button
          type="button"
          variant="ghost"
          size="icon-sm"
          aria-label="Remove role"
          onClick={onRemove}
        >
          <Trash2 className="size-4" />
        </Button>
      </div>
      {(grant.scope === 'Branch' || grant.scope === 'Department') && (
        <div className="grid gap-3 sm:grid-cols-2">
          <div className="space-y-1.5">
            <Label htmlFor={`${locationId}-branch`} className="text-xs">
              Branch
            </Label>
            <SearchSelect
              id={`${locationId}-branch`}
              disabled={disabled}
              aria-label="Role branch"
              value={grant.branchId || null}
              loadOptions={loadBranchOptions}
              initialOption={
                grant.branchId ? { value: grant.branchId, label: 'Selected branch' } : null
              }
              placeholder="Role branch"
              clearable={false}
              onValueChange={(value) => onChange({ branchId: value || '', departmentId: '' })}
            />
          </div>
          {grant.scope === 'Department' && (
            <div className="space-y-1.5">
              <Label htmlFor={`${locationId}-department`} className="text-xs">
                Department
              </Label>
              <SearchSelect
                id={`${locationId}-department`}
                key={grant.branchId}
                aria-label="Role department"
                value={grant.departmentId || null}
                loadOptions={(search, signal) =>
                  loadDepartmentOptions(search, signal, grant.branchId)
                }
                disabled={disabled || !grant.branchId}
                placeholder="Role department"
                clearable={false}
                onValueChange={(value) => onChange({ departmentId: value || '' })}
              />
            </div>
          )}
        </div>
      )}
      {query.isError && (
        <p role="alert" className="text-xs text-destructive">
          {getErrorMessage(query.error, 'Could not load assignable roles.')}{' '}
          <Button type="button" variant="link" size="xs" onClick={() => void query.refetch()}>
            Retry
          </Button>
        </p>
      )}
      {!query.isFetching && !query.isError && query.data && grant.roleId && !role && (
        <p role="alert" className="text-xs text-destructive">
          This role is unavailable for the selected location. Choose another role or location.
        </p>
      )}
      {!query.isFetching &&
        !query.isError &&
        role &&
        scopes.find((scope) => scope.value === grant.scope)?.disabled && (
          <p className="text-xs text-destructive">Choose a scope you can assign.</p>
        )}
    </fieldset>
  );
}
