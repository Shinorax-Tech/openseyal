import { ProfileAvatar } from '@/components/ui/avatar';
import { Navigate } from 'react-router-dom';
import { usePermissions } from '@/hooks/usePermissions';
import { useState } from 'react';
import { useSeyalFeaturesIdentityProfileGetMeEndpoint } from '@/api/endpoints/identity-access/identity-access';
import { useSeyalFeaturesCoreHROrganizationsGetOrganizationEndpoint } from '@/api/endpoints/core-hr/core-hr';
import { PageHeader } from '@/components/common/PageHeader';
import { ProfileImageActions } from '@/components/common/ProfileImageActions';
import { DetailField, QueryContent } from '@/components/entity-inspector/InspectorShared';
import { Button } from '@/components/ui/button';
import { getEnumLabel } from '@/schema';
import type { SeyalFeaturesCoreHROrganizationsOrganizationResponse } from '@/api/models';
import { EditOrganizationDialog } from './EditOrganizationDialog';

export function WorkspaceSettingsView() {
  const profile = useSeyalFeaturesIdentityProfileGetMeEndpoint();
  const query = useSeyalFeaturesCoreHROrganizationsGetOrganizationEndpoint(
    profile.data?.organizationId ?? '',
    {
      query: { enabled: !!profile.data?.organizationId },
    },
  );
  const organization = query.data;
  const { can } = usePermissions();
  const manage = can('organization.manage');
  const [editing, setEditing] =
    useState<SeyalFeaturesCoreHROrganizationsOrganizationResponse | null>(null);
  if (organization && !manage) return <Navigate to="/dashboard" replace />;
  const refresh = async () => {
    await query.refetch();
  };
  return (
    <div className="space-y-6">
      <PageHeader title="Organization settings" />
      <QueryContent query={query}>
        {organization && (
          <>
            <section className="space-y-5 rounded-xl border bg-card p-6">
              <div className="flex items-center gap-4">
                <ProfileAvatar
                  src={organization.profileImageUrl}
                  className="size-16 rounded-xl after:rounded-xl"
                />
                <h2 className="flex-1 text-lg font-semibold">{organization.name}</h2>
                {manage && (
                  <Button
                    variant="outline"
                    disabled={!organization.id || !organization.concurrencyToken}
                    onClick={() => setEditing(organization)}
                  >
                    Edit organization
                  </Button>
                )}
              </div>
              {manage && (
                <ProfileImageActions
                  resource="organizations"
                  id={organization.id!}
                  imageUrl={organization.profileImageUrl}
                  token={organization.profileImageConcurrencyToken}
                  onSaved={refresh}
                />
              )}
              <dl className="grid gap-5 sm:grid-cols-2">
                <DetailField label="Legal name">{organization.legalName || '-'}</DetailField>
                <DetailField label="Owner">{organization.ownerName || '-'}</DetailField>
                <DetailField label="Organization type">
                  {organization.type
                    ? getEnumLabel('Organizations', 'type', organization.type)
                    : '-'}
                </DetailField>
                <DetailField label="Timezone">{organization.timezone || '-'}</DetailField>
                <DetailField label="Registration number">
                  {organization.registrationNumber || '-'}
                </DetailField>
                <DetailField label="Website">{organization.website || '-'}</DetailField>
              </dl>
            </section>
          </>
        )}
      </QueryContent>
      {editing && manage && (
        <EditOrganizationDialog
          organization={editing}
          onClose={() => setEditing(null)}
          onReload={async () => {
            const result = await query.refetch({ throwOnError: true });
            if (!result.data) throw new Error('Organization is unavailable.');
            return result.data;
          }}
        />
      )}
    </div>
  );
}
