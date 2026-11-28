import { PermissionButton } from '@/components/auth/PermissionButton';
import { useTabState } from '@/hooks/useTabState';
import { useEntityInspector } from '@/hooks/useEntityInspector';
import { Tabs, TabsList, TabsTrigger, TabsContent } from '@/components/ui/tabs';
import { WorkforceRoster } from './RelationLists';
import { useMemo, useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { CalendarOff, Pencil } from '@/components/ui/icons';
import {
  useSeyalFeaturesLeaveManagementLeavePoliciesGetLeavePolicyEndpoint,
  useSeyalFeaturesLeaveManagementLeavePoliciesUpdateLeavePolicyEndpoint,
} from '@/api/endpoints/leave-policies/leave-policies';
import { LeavePolicyModal, type LeavePolicyFormData } from '@/components/leaves/LeavePolicyModal';
import { setConcurrencyToken } from '@/api/axios-client';
import { getErrorMessage } from '@/lib/errorUtils';
import { getEnumLabel } from '@/schema';
import { usePermissions } from '@/hooks/usePermissions';
import { Badge } from '@/components/ui/badge';
import { toast } from '@/components/ui/toast';
import { DetailField, InspectorSection, QueryContent } from './InspectorShared';
import { EntityBadge } from './EntityLink';

export function LeavePolicyInspector({ id }: { id: string }) {
  const query = useSeyalFeaturesLeaveManagementLeavePoliciesGetLeavePolicyEndpoint(id, {
    includeDeleted: false,
  });
  const policy = query.data;
  const client = useQueryClient();
  const mutation = useSeyalFeaturesLeaveManagementLeavePoliciesUpdateLeavePolicyEndpoint();
  const { can } = usePermissions();
  const { setParam } = useEntityInspector();
  const tab = useTabState({
    storageKey: 'inspector-leave-policy',
    param: 'inspectTab',
    tabs: can('employees.read') ? ['overview', 'staff'] : ['overview'],
    defaultTab: 'overview',
  });
  const [editing, setEditing] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const formData = useMemo<LeavePolicyFormData | null>(
    () =>
      policy?.type && policy.frequency
        ? {
            id: policy.id,
            type: policy.type,
            frequency: policy.frequency,
            branchId: policy.branchId,
            branchName: policy.branchName,
            accrualRate: policy.accrualRate ?? 0,
            maxBalance: policy.maxBalance ?? 0,
            maxCarryForward: policy.maxCarryForward ?? 0,
            resetMonth: policy.resetMonth ?? 1,
            concurrencyToken: policy.concurrencyToken,
          }
        : null,
    [policy],
  );
  const save = async (data: LeavePolicyFormData) => {
    setError(null);
    try {
      setConcurrencyToken(id, data.concurrencyToken);
      const { branchId, type, accrualRate, frequency, maxBalance, maxCarryForward, resetMonth } =
        data;
      await mutation.mutateAsync({
        id,
        data: { branchId, type, accrualRate, frequency, maxBalance, maxCarryForward, resetMonth },
      });
      for (const path of [
        '/api/v1/leave-policies',
        `/api/v1/leave-policies/${id}`,
        '/api/v1/employees',
      ])
        void client.invalidateQueries({ queryKey: [path] });
      toast.add({ title: 'Leave policy updated', type: 'success' });
      setEditing(false);
    } catch (error) {
      setError(getErrorMessage(error, 'Could not update leave policy.'));
    }
  };
  const resetMonth =
    policy?.resetMonth && policy.resetMonth >= 1 && policy.resetMonth <= 12
      ? new Intl.DateTimeFormat('en', { month: 'long', timeZone: 'UTC' }).format(
          new Date(Date.UTC(2000, policy.resetMonth - 1, 1)),
        )
      : '-';
  return (
    <div className="min-h-0 flex-1 overflow-y-auto">
      <QueryContent query={query}>
        {policy && (
          <>
            <div className="flex items-start gap-4 border-b bg-card p-6">
              <div className="flex size-14 shrink-0 items-center justify-center rounded-2xl bg-primary/10 text-primary">
                <CalendarOff className="size-7" />
              </div>
              <div className="min-w-0 flex-1">
                <h2 className="text-xl font-semibold wrap-break-word">
                  {getEnumLabel('LeavePolicies', 'type', policy.type ?? '')}
                </h2>
                <div className="mt-2 flex flex-wrap gap-2">
                  {policy.branchId ? (
                    <EntityBadge type="branch" id={policy.branchId} label={policy.branchName} />
                  ) : (
                    <Badge variant="outline">Organization-wide</Badge>
                  )}
                  {policy.deletedAt && <Badge variant="outline">Archived</Badge>}
                </div>
              </div>
              {can('leaves.manage') && !policy.deletedAt && formData && (
                <PermissionButton
                  permission="leaves.manage"
                  variant="outline"
                  size="sm"
                  onClick={() => {
                    setError(null);
                    setEditing(true);
                  }}
                >
                  <Pencil />
                  Edit
                </PermissionButton>
              )}
            </div>
            <div className="p-6">
              <Tabs value={tab} onValueChange={(value) => setParam('inspectTab', value)}>
                <TabsList className="mb-4">
                  <TabsTrigger value="overview">Overview</TabsTrigger>
                  {can('employees.read') && <TabsTrigger value="staff">Covered staff</TabsTrigger>}
                </TabsList>
                <TabsContent value="overview" className="space-y-4">
                  <InspectorSection title="Accrual">
                    <dl className="grid grid-cols-2 gap-5">
                      <DetailField label="Leave type">
                        {getEnumLabel('LeavePolicies', 'type', policy.type ?? '')}
                      </DetailField>
                      <DetailField label="Frequency">
                        {getEnumLabel('LeavePolicies', 'frequency', policy.frequency ?? '')}
                      </DetailField>
                      <DetailField label="Days credited per accrual">
                        {policy.accrualRate}
                      </DetailField>
                      <DetailField label="Reset month">{resetMonth}</DetailField>
                    </dl>
                  </InspectorSection>
                  <InspectorSection title="Balance limits">
                    <dl className="grid grid-cols-2 gap-5">
                      <DetailField label="Maximum balance">
                        {policy.maxBalance != null ? `${policy.maxBalance} days` : '-'}
                      </DetailField>
                      <DetailField label="Maximum carry forward">
                        {policy.maxCarryForward != null ? `${policy.maxCarryForward} days` : '-'}
                      </DetailField>
                    </dl>
                  </InspectorSection>
                  <InspectorSection title="Policy scope">
                    <dl className="grid grid-cols-2 gap-5">
                      <DetailField label="Scope">
                        {policy.branchId ? (
                          <EntityBadge
                            type="branch"
                            id={policy.branchId}
                            label={policy.branchName}
                          />
                        ) : (
                          'Organization-wide'
                        )}
                      </DetailField>
                      <DetailField label="Created">
                        {policy.createdAt ? new Date(policy.createdAt).toLocaleDateString() : '-'}
                      </DetailField>
                    </dl>
                  </InspectorSection>
                </TabsContent>
                {can('employees.read') && (
                  <TabsContent value="staff">
                    {tab === 'staff' && <WorkforceRoster field="leavePolicyId" id={id} />}
                  </TabsContent>
                )}
              </Tabs>
            </div>
            {editing && formData && (
              <LeavePolicyModal
                isOpen
                onClose={() => {
                  if (!mutation.isPending) setEditing(false);
                }}
                initialData={formData}
                onSubmit={save}
                isSubmitting={mutation.isPending}
                error={error}
              />
            )}
          </>
        )}
      </QueryContent>
    </div>
  );
}
