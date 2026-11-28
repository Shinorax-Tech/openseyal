import { usePermissions } from '@/hooks/usePermissions';
import { getFieldOptions } from '@/schema';
import { useEffect, useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { Camera, Building2, Info } from '@/components/ui/icons';
import { Avatar, AvatarFallback, AvatarImage } from '@/components/ui/avatar';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Switch } from '@/components/ui/switch';
import { Popover, PopoverContent, PopoverTrigger } from '@/components/ui/popover';
import { NetworkUnavailable } from '@/components/common/NetworkUnavailable';
import {
  useSeyalFeaturesIdentityProfileGetMeEndpoint,
  useSeyalFeaturesIdentityProfileUpdateMeBankDetailEndpoint,
  useSeyalFeaturesIdentityProfileUpdateMeContactEndpoint,
  useSeyalFeaturesIdentityProfileImagesDeleteMeImageEndpoint,
  useSeyalFeaturesIdentityProfileImagesUpdateMeImageEndpoint,
} from '@/api/endpoints/identity-access/identity-access';
import {
  useSeyalFeaturesCoreHREmployeesPreferencesGetEmployeePreferencesEndpoint,
  useSeyalFeaturesCoreHREmployeesPreferencesUpdateEmployeePreferencesEndpoint,
  useSeyalFeaturesCoreHREmployeesGetEmployeeRolesEndpoint,
} from '@/api/endpoints/core-hr/core-hr';
import { getSeyalFeaturesIdentityProfileGetMeEndpointQueryKey } from '@/api/endpoints/identity-access/identity-access';
import { useSeyalFeaturesIdentityPermissionsGetPermissionsEndpoint } from '@/api/endpoints/identity-access/identity-access';
import { getSeyalFeaturesCoreHREmployeesPreferencesGetEmployeePreferencesEndpointQueryKey } from '@/api/endpoints/core-hr/core-hr';
import { setConcurrencyToken } from '@/api/axios-client';
import { getErrorMessage } from '@/lib/errorUtils';
import type { SeyalFeaturesCoreHREmployeesPreferencesChannelPreferenceDto } from '@/api/models/seyalFeaturesCoreHREmployeesPreferencesChannelPreferenceDto';
import { MyResignationsPanel } from '@/components/resignations/MyResignationsPanel';
import { MyDocumentsPanel } from '@/components/documents/EmployeeDocumentsTab';
import { BrowserPushCard } from './BrowserPushCard';

import { PageHeader } from '@/components/common/PageHeader';

function Field({
  label,
  value,
  onChange,
  type = 'text',
  required = false,
}: {
  label: string;
  value: string;
  onChange: (value: string) => void;
  type?: string;
  required?: boolean;
}) {
  return (
    <div className="space-y-1.5">
      <Label>{label}</Label>
      <Input
        type={type}
        value={value}
        required={required}
        onChange={(event) => onChange(event.target.value)}
      />
    </div>
  );
}

function EmptyValue({ children = 'Not provided' }: { children?: string }) {
  return <span className="text-muted-foreground">{children}</span>;
}

export function MyProfilePage() {
  const queryClient = useQueryClient();
  const profile = useSeyalFeaturesIdentityProfileGetMeEndpoint();
  const contactMutation = useSeyalFeaturesIdentityProfileUpdateMeContactEndpoint();
  const bankMutation = useSeyalFeaturesIdentityProfileUpdateMeBankDetailEndpoint();
  const uploadMutation = useSeyalFeaturesIdentityProfileImagesUpdateMeImageEndpoint();
  const removeImageMutation = useSeyalFeaturesIdentityProfileImagesDeleteMeImageEndpoint();
  const data = profile.data;
  const [phone, setPhone] = useState('');
  const [alternatePhone, setAlternatePhone] = useState('');
  const [personalEmail, setPersonalEmail] = useState('');
  const [bankName, setBankName] = useState('');
  const [accountNumber, setAccountNumber] = useState('');
  const [bankRoutingCode, setBankRoutingCode] = useState('');
  const [nationalTaxId, setNationalTaxId] = useState('');
  const [error, setError] = useState('');
  const [notice, setNotice] = useState('');

  useEffect(() => {
    if (!data) return;
    setPhone(data.contact?.phone || '');
    setAlternatePhone(data.contact?.alternatePhone || '');
    setPersonalEmail(data.contact?.email || '');
    setBankName(data.bankDetail?.bankName || '');
    setAccountNumber(data.bankDetail?.accountNumber || '');
    setBankRoutingCode(data.bankDetail?.bankRoutingCode || '');
    setNationalTaxId(data.bankDetail?.nationalTaxId || '');
  }, [data]);

  const refreshProfile = async () =>
    queryClient.invalidateQueries({
      queryKey: getSeyalFeaturesIdentityProfileGetMeEndpointQueryKey(),
    });
  const runSave = async (save: () => Promise<unknown>, message: string) => {
    setError('');
    setNotice('');
    try {
      await save();
      await refreshProfile();
      setNotice(message);
    } catch (cause) {
      setError(getErrorMessage(cause, 'Could not save your changes.'));
    }
  };

  if (profile.isLoading)
    return (
      <div className="space-y-4">
        <div className="h-24 animate-pulse rounded-xl bg-muted" />
        <div className="h-64 animate-pulse rounded-xl bg-muted" />
      </div>
    );
  if (profile.isError || !data)
    return (
      <NetworkUnavailable
        onRetry={() => void profile.refetch()}
        title="Couldn't load your profile"
      />
    );
  const masked = (value?: string) => (value ? `••••${value.slice(-4)}` : 'Not provided');

  return (
    <div className="mx-auto w-full max-w-4xl pb-8">
      <PageHeader className="mb-6" title="My Profile" />
      {(error || notice) && (
        <div
          role={error ? 'alert' : 'status'}
          className={`mb-4 rounded-lg p-3 text-sm ${error ? 'bg-destructive/10 text-destructive' : 'bg-primary/10 text-primary'}`}
        >
          {error || notice}
        </div>
      )}
      <Card className="mb-5">
        <CardContent className="flex flex-wrap items-center gap-4 pt-4">
          <Avatar className="size-16">
            <AvatarImage
              src={data.profileImageUrl || undefined}
              alt={`${data.firstName || ''} ${data.lastName || ''}`}
            />
            <AvatarFallback variant="user" />
          </Avatar>
          <div className="min-w-48 flex-1">
            <h2 className="font-semibold">
              {data.firstName} {data.lastName}
            </h2>
            <p className="text-sm text-muted-foreground">
              {data.designationTitle || 'Role not assigned'}
              {data.departmentName ? ` · ${data.departmentName}` : ''}
            </p>
            <p className="text-xs text-muted-foreground">{data.email}</p>
          </div>
          <label className="inline-flex cursor-pointer items-center gap-2 rounded-lg border px-3 py-2 text-sm hover:bg-muted">
            <Camera className="size-4" /> Change photo
            <input
              className="sr-only"
              type="file"
              accept="image/*"
              disabled={uploadMutation.isPending}
              onChange={(event) => {
                const file = event.target.files?.[0];
                if (file)
                  void runSave(async () => {
                    await uploadMutation.mutateAsync({ data: { file } });
                  }, 'Profile photo updated.');
                event.currentTarget.value = '';
              }}
            />
          </label>
          {data.profileImageUrl && (
            <Button
              variant="outline"
              disabled={removeImageMutation.isPending}
              onClick={() =>
                void runSave(async () => {
                  await removeImageMutation.mutateAsync();
                }, 'Profile photo removed.')
              }
            >
              Remove photo
            </Button>
          )}
        </CardContent>
      </Card>
      <div className="grid gap-5 md:grid-cols-2">
        <Card>
          <CardHeader>
            <CardTitle>Work profile</CardTitle>
          </CardHeader>
          <CardContent className="grid grid-cols-2 gap-4 text-sm">
            <div>
              <p className="text-muted-foreground">Employee ID</p>
              <p>{data.employeeCode || <EmptyValue />}</p>
            </div>
            <div>
              <p className="text-muted-foreground">Status</p>
              <p>{data.status || <EmptyValue />}</p>
            </div>
            <div>
              <p className="text-muted-foreground">Organization</p>
              <p>{data.organizationName || <EmptyValue />}</p>
            </div>
            <div>
              <p className="text-muted-foreground">Branch</p>
              <p>{data.branchName || <EmptyValue />}</p>
            </div>
            <div>
              <p className="text-muted-foreground">Supervisor</p>
              <p>
                {data.supervisors?.length ? (
                  data.supervisors
                    .map((supervisor) => `${supervisor.name} (${supervisor.type})`)
                    .join(', ')
                ) : (
                  <EmptyValue />
                )}
              </p>
            </div>
            <div>
              <p className="text-muted-foreground">Shift</p>
              <p>{data.shiftName || <EmptyValue />}</p>
            </div>
            <div>
              <p className="text-muted-foreground">Date of birth</p>
              <p>{data.dateOfBirth || <EmptyValue />}</p>
            </div>
            <div>
              <p className="text-muted-foreground">Joined</p>
              <p>{data.joinedAt || <EmptyValue />}</p>
            </div>
            <div>
              <p className="text-muted-foreground">Children</p>
              <p>{data.numberOfChildren ?? <EmptyValue />}</p>
            </div>
            <div>
              <p className="text-muted-foreground">Accessibility needs</p>
              <p>{data.isSpeciallyAbled ? 'Yes' : 'No'}</p>
            </div>
          </CardContent>
        </Card>
        <Card>
          <CardHeader>
            <CardTitle>Contact details</CardTitle>
          </CardHeader>
          <CardContent>
            <form
              className="space-y-4"
              onSubmit={(event) => {
                event.preventDefault();
                void runSave(
                  () =>
                    contactMutation.mutateAsync({
                      data: {
                        phone,
                        alternatePhone: alternatePhone || null,
                        email: personalEmail,
                        ifMatch: data.contact?.concurrencyToken,
                      },
                    }),
                  'Contact details saved.',
                );
              }}
            >
              <Field label="Phone" value={phone} onChange={setPhone} required />
              <Field label="Alternate phone" value={alternatePhone} onChange={setAlternatePhone} />
              <Field
                label="Personal email"
                value={personalEmail}
                onChange={setPersonalEmail}
                type="email"
                required
              />
              <Button type="submit" disabled={contactMutation.isPending}>
                {contactMutation.isPending ? 'Saving…' : 'Save contact details'}
              </Button>
            </form>
          </CardContent>
        </Card>
        <Card className="md:col-span-2">
          <CardHeader>
            <CardTitle>Bank deposit details</CardTitle>
          </CardHeader>
          <CardContent>
            <p className="mb-4 text-sm">
              Current account: {masked(data.bankDetail?.accountNumber)}{' '}
              <span className="mx-2 text-muted-foreground">·</span> Tax ID:{' '}
              {masked(data.bankDetail?.nationalTaxId)}
            </p>
            <form
              className="grid gap-4 md:grid-cols-2"
              onSubmit={(event) => {
                event.preventDefault();
                void runSave(
                  () =>
                    bankMutation.mutateAsync({
                      data: {
                        bankName,
                        accountNumber,
                        bankRoutingCode,
                        nationalTaxId,
                        ifMatch: data.bankDetail?.concurrencyToken,
                      },
                    }),
                  'Bank details saved.',
                );
              }}
            >
              <Field label="Bank name" value={bankName} onChange={setBankName} required />
              <Field
                label="Account number"
                value={accountNumber}
                onChange={setAccountNumber}
                required
              />
              <Field
                label="Routing code"
                value={bankRoutingCode}
                onChange={setBankRoutingCode}
                required
              />
              <Field
                label="National tax ID"
                value={nationalTaxId}
                onChange={setNationalTaxId}
                required
              />
              <div className="md:col-span-2">
                <Button type="submit" disabled={bankMutation.isPending}>
                  {bankMutation.isPending ? 'Saving…' : 'Save bank details'}
                </Button>
              </div>
            </form>
          </CardContent>
        </Card>
      </div>
      {data.employeeId ? (
        <div className="mt-5 space-y-5">
          <MyDocumentsPanel employeeId={data.employeeId} />
          <MyResignationsPanel />
        </div>
      ) : null}
    </div>
  );
}

const channelLabels = Object.fromEntries(
  getFieldOptions('NotificationTemplates', 'channel').map((option) => [
    option.value.charAt(0).toLowerCase() + option.value.slice(1),
    option.label,
  ]),
);

export function MyNotificationPreferencesPage() {
  const queryClient = useQueryClient();
  const profile = useSeyalFeaturesIdentityProfileGetMeEndpoint();
  const employeeId = profile.data?.employeeId || '';
  const preferencesQuery = useSeyalFeaturesCoreHREmployeesPreferencesGetEmployeePreferencesEndpoint(
    employeeId,
    { query: { enabled: Boolean(employeeId) } },
  );
  const mutation = useSeyalFeaturesCoreHREmployeesPreferencesUpdateEmployeePreferencesEndpoint();
  const [preferences, setPreferences] = useState<
    Record<string, SeyalFeaturesCoreHREmployeesPreferencesChannelPreferenceDto>
  >({});
  const [error, setError] = useState('');
  const [notice, setNotice] = useState('');
  useEffect(() => {
    setPreferences(preferencesQuery.data?.preferences || {});
  }, [preferencesQuery.data]);
  const save = async () => {
    setError('');
    setNotice('');
    try {
      setConcurrencyToken(employeeId, preferencesQuery.data?.concurrencyToken);
      await mutation.mutateAsync({ id: employeeId, data: { preferences } });
      await queryClient.invalidateQueries({
        queryKey:
          getSeyalFeaturesCoreHREmployeesPreferencesGetEmployeePreferencesEndpointQueryKey(
            employeeId,
          ),
      });
      setNotice('Notification preferences saved.');
    } catch (cause) {
      setError(
        getErrorMessage(cause, 'Could not save notification preferences. Reload and try again.'),
      );
    }
  };
  return (
    <div className="mx-auto w-full max-w-4xl pb-8">
      <PageHeader className="mb-6" title="Notification Preferences" />
      {(error || notice) && (
        <div
          role={error ? 'alert' : 'status'}
          className={`mb-4 rounded-lg p-3 text-sm ${error ? 'bg-destructive/10 text-destructive' : 'bg-primary/10 text-primary'}`}
        >
          {error || notice}
        </div>
      )}
      {profile.isLoading || preferencesQuery.isLoading ? (
        <div className="h-56 animate-pulse rounded-xl bg-muted" />
      ) : profile.isError || preferencesQuery.isError ? (
        <NetworkUnavailable
          onRetry={() => {
            void profile.refetch();
            void preferencesQuery.refetch();
          }}
          title="Couldn't load notification preferences"
        />
      ) : !employeeId ? (
        <Card>
          <CardContent className="p-6 text-sm text-muted-foreground">
            Notification preferences are unavailable because there is no employee profile linked to
            this account.
          </CardContent>
        </Card>
      ) : (
        <>
          <BrowserPushCard key={employeeId} />
          {Object.keys(preferences).length === 0 ? (
            <Card className="mb-4">
              <CardContent className="p-6 text-sm text-muted-foreground">
                No notification preference categories are available.
              </CardContent>
            </Card>
          ) : (
            Object.entries(preferences).map(([category, channels]) => (
              <Card key={category} className="mb-4">
                <CardHeader>
                  <CardTitle className="text-base">{category}</CardTitle>
                </CardHeader>
                <CardContent className="grid gap-3 sm:grid-cols-2">
                  {Object.entries(channels).map(([channel, enabled]) => (
                    <div
                      className="flex items-center justify-between rounded-lg border p-3"
                      key={channel}
                    >
                      <Label htmlFor={`${category}-${channel}`}>
                        {channelLabels[channel] || channel}
                      </Label>
                      <Switch
                        id={`${category}-${channel}`}
                        checked={Boolean(enabled)}
                        onCheckedChange={(checked) =>
                          setPreferences((current) => ({
                            ...current,
                            [category]: { ...current[category], [channel]: checked },
                          }))
                        }
                      />
                    </div>
                  ))}
                </CardContent>
              </Card>
            ))
          )}
          <Button
            disabled={mutation.isPending || preferencesQuery.isLoading}
            onClick={() => void save()}
          >
            {mutation.isPending ? 'Saving…' : 'Save preferences'}
          </Button>
        </>
      )}
    </div>
  );
}

export function MyAccessPage() {
  const { check } = usePermissions();
  const profile = useSeyalFeaturesIdentityProfileGetMeEndpoint();
  const permissionsQuery = useSeyalFeaturesIdentityPermissionsGetPermissionsEndpoint({
    query: { enabled: check('roles.manage', { global: true }).allowed },
  });
  const employeeId = profile.data?.employeeId || '';
  const rolesQuery = useSeyalFeaturesCoreHREmployeesGetEmployeeRolesEndpoint(employeeId, {
    query: { enabled: Boolean(employeeId) },
  });
  return (
    <div className="mx-auto w-full max-w-4xl pb-8">
      <PageHeader className="mb-6" title="My Access" />
      {profile.isLoading || rolesQuery.isLoading ? (
        <div className="h-56 animate-pulse rounded-xl bg-muted" />
      ) : profile.isError || rolesQuery.isError ? (
        <NetworkUnavailable
          onRetry={() => {
            void profile.refetch();
            void rolesQuery.refetch();
          }}
          title="Couldn't load your access"
        />
      ) : !employeeId ? (
        <Card>
          <CardContent className="p-6 text-sm text-muted-foreground">
            Role assignments are unavailable because there is no employee profile linked to this
            account.
          </CardContent>
        </Card>
      ) : (
        <div className="space-y-5">
          <Card>
            <CardHeader>
              <CardTitle className="flex items-center gap-2">
                <Building2 className="size-4" /> Assigned roles
              </CardTitle>
            </CardHeader>
            <CardContent>
              {(rolesQuery.data || []).length ? (
                <div className="space-y-2">
                  {rolesQuery.data?.map((assignment) => (
                    <div
                      key={assignment.id}
                      className="flex flex-wrap items-center justify-between gap-2 rounded-lg border p-3"
                    >
                      <span className="font-medium">{assignment.roleName}</span>
                      <span className="text-sm text-muted-foreground">
                        {assignment.directReportsOnly
                          ? 'Direct reports'
                          : assignment.departmentName
                            ? `${assignment.branchName || 'Branch'} · ${assignment.departmentName}`
                            : assignment.branchName || 'Organization-wide'}
                      </span>
                    </div>
                  ))}
                </div>
              ) : (
                <p className="text-sm text-muted-foreground">No role assignments found.</p>
              )}
            </CardContent>
          </Card>
          <Card>
            <CardHeader>
              <CardTitle>Effective roles</CardTitle>
            </CardHeader>
            <CardContent className="space-y-4">
              <div>
                <p className="mb-2 text-sm font-medium">Roles</p>
                <div className="flex flex-wrap gap-2">
                  {profile.data?.roles?.length ? (
                    profile.data.roles.map((role) => (
                      <span key={role} className="rounded-full bg-secondary px-3 py-1 text-xs">
                        {role}
                      </span>
                    ))
                  ) : (
                    <EmptyValue />
                  )}
                </div>
              </div>
              <div>
                <p className="mb-2 text-sm font-medium">Permissions</p>
                <div className="grid gap-2 sm:grid-cols-2">
                  {profile.data?.permissions?.length ? (
                    profile.data.permissions.map((permissionCode) => {
                      const permission = permissionsQuery.data?.find(
                        (item) => item.code === permissionCode,
                      );
                      const fallbackLabel = permissionCode
                        .split('.')
                        .reverse()
                        .join(' ')
                        .replaceAll('_', ' ');
                      const label =
                        permission?.displayName ||
                        permission?.name?.replaceAll('_', ' ') ||
                        fallbackLabel.charAt(0).toUpperCase() + fallbackLabel.slice(1) ||
                        'Additional permission';

                      return (
                        <div
                          key={permissionCode}
                          className="flex items-center justify-between gap-2 rounded-lg border px-3 py-2"
                        >
                          <div>
                            <p className="text-sm font-medium">{label}</p>
                            <p className="mt-1 text-xs text-muted-foreground">
                              {(() => {
                                const scope = profile.data?.scopes?.[permissionCode];
                                if (!scope) return 'Access unavailable';
                                if (scope.isGlobal) return 'Organization-wide';
                                return (
                                  [
                                    scope.branchIds?.length
                                      ? `${scope.branchIds.length} branch${scope.branchIds.length === 1 ? '' : 'es'}`
                                      : '',
                                    scope.departmentIds?.length
                                      ? `${scope.departmentIds.length} department${scope.departmentIds.length === 1 ? '' : 's'}`
                                      : '',
                                    scope.directReportsOnly ? 'Direct reports' : '',
                                  ]
                                    .filter(Boolean)
                                    .join(' · ') || 'No access'
                                );
                              })()}
                            </p>
                          </div>
                          {permission?.description && (
                            <Popover>
                              <PopoverTrigger
                                aria-label={`More about ${label}`}
                                className="inline-flex size-7 shrink-0 items-center justify-center rounded-md text-muted-foreground hover:bg-muted hover:text-foreground focus-visible:ring-2 focus-visible:ring-ring focus-visible:outline-none"
                              >
                                <Info className="size-4" />
                              </PopoverTrigger>
                              <PopoverContent align="end" className="w-64">
                                <p className="text-xs">{permission.description}</p>
                              </PopoverContent>
                            </Popover>
                          )}
                        </div>
                      );
                    })
                  ) : (
                    <EmptyValue />
                  )}
                </div>
              </div>
            </CardContent>
          </Card>
        </div>
      )}
    </div>
  );
}
