import { EntityLink } from '@/components/entity-inspector/EntityLink';
import { PermissionButton } from '@/components/auth/PermissionButton';
import { Badge } from '@/components/ui/badge';
import { Building2, Pencil, RotateCcw, ShieldCheck, Trash2 } from '@/components/ui/icons';
import { getEnumLabel } from '@/schema';
import type { SeyalFeaturesAttendancePoliciesAttendancePolicyResponse } from '@/api/models';

interface AttendancePoliciesPanelProps {
  defaultPolicy: SeyalFeaturesAttendancePoliciesAttendancePolicyResponse | undefined;
  branchPolicies: SeyalFeaturesAttendancePoliciesAttendancePolicyResponse[];
  loadingDetail: boolean;
  onEditPolicy: (policy: SeyalFeaturesAttendancePoliciesAttendancePolicyResponse) => void;
  onRestorePolicy: (policy: SeyalFeaturesAttendancePoliciesAttendancePolicyResponse) => void;
  onDeletePolicy: (policy: SeyalFeaturesAttendancePoliciesAttendancePolicyResponse) => void;
}

export function AttendancePoliciesPanel({
  defaultPolicy,
  branchPolicies,
  loadingDetail,
  onEditPolicy,
  onRestorePolicy,
  onDeletePolicy,
}: AttendancePoliciesPanelProps) {
  return (
    <div className="space-y-6">
      {/* Organization Wide Default Anchor Card */}
      {defaultPolicy ? (
        <div className="relative overflow-hidden rounded-2xl border-2 border-primary/40 bg-card p-6 shadow-xs">
          <div className="absolute top-4 right-4">
            <div className="flex items-center gap-2">
              <PermissionButton
                permission="attendance.manage"
                variant="outline"
                size="sm"
                disabled={loadingDetail}
                onClick={() => {
                  void onEditPolicy(defaultPolicy);
                }}
              >
                <Pencil className="mr-1.5 size-3.5" />
                {loadingDetail ? 'Loading…' : 'Edit Default Policy'}
              </PermissionButton>
              <Badge className="border border-primary/30 bg-primary-soft px-3 py-1 text-xs text-primary">
                Default Workspace Policy
              </Badge>
            </div>
          </div>

          <div className="mb-4 flex items-center gap-3">
            <div className="flex h-12 w-12 items-center justify-center rounded-xl border border-primary/20 bg-primary-soft text-primary">
              <ShieldCheck className="h-6 w-6" />
            </div>
            <div>
              <h3 className="font-serif text-base font-semibold text-foreground">
                Organization-Wide Master Attendance Rule
              </h3>
              <p className="text-xs text-muted-foreground">
                Applies automatically to all branches without explicit overrides.
              </p>
            </div>
          </div>

          <div className="grid grid-cols-2 gap-4 border-t border-border pt-3 md:grid-cols-4">
            <div className="rounded-xl border border-border bg-secondary/60 p-3">
              <span className="text-[11px] text-muted-foreground">Working Thresholds</span>
              <p className="mt-1 font-mono text-sm font-semibold text-foreground">
                Full: {defaultPolicy.fullDayHours}h / Half: {defaultPolicy.halfDayHours}h
              </p>
            </div>

            <div className="rounded-xl border border-border bg-secondary/60 p-3">
              <span className="text-[11px] text-muted-foreground">Location Tracking</span>
              <p className="mt-1 text-sm font-semibold text-success">
                {getEnumLabel(
                  'AttendancePolicies',
                  'trackingMode',
                  defaultPolicy.trackingMode || 'None',
                )}
              </p>
            </div>

            <div className="rounded-xl border border-border bg-secondary/60 p-3">
              <span className="text-[11px] text-muted-foreground">Update Frequency</span>
              <p className="mt-1 text-sm font-semibold text-foreground">
                {defaultPolicy.pingInterval
                  ? getEnumLabel('AttendancePolicies', 'pingInterval', defaultPolicy.pingInterval)
                  : 'None'}
              </p>
            </div>

            <div className="rounded-xl border border-border bg-secondary/60 p-3">
              <span className="text-[11px] text-muted-foreground">
                Auto Clock-Out on Inactivity
              </span>
              <p className="mt-1 text-sm font-semibold text-foreground">
                {defaultPolicy.autoCheckoutOnMissingPings ? 'Enabled' : 'Disabled'}
              </p>
            </div>
          </div>
        </div>
      ) : (
        <div className="rounded-2xl border border-border bg-card p-6 text-center text-xs text-muted-foreground">
          No default organization policy defined. Create one below.
        </div>
      )}

      {/* Branch Specific Overrides */}
      <div className="space-y-3">
        <h4 className="flex items-center gap-2 text-xs font-semibold tracking-wider text-muted-foreground uppercase">
          <Building2 className="h-3.5 w-3.5" />
          Branch Policy Overrides ({branchPolicies.length})
        </h4>

        {branchPolicies.length === 0 ? (
          <div className="rounded-2xl border border-dashed border-border bg-secondary/40 p-6 text-center text-xs text-muted-foreground">
            No branch-specific overrides. All branches inherit the Organization Default Policy.
          </div>
        ) : (
          <div className="grid grid-cols-1 gap-4 md:grid-cols-2">
            {branchPolicies.map((p) => (
              <div
                key={p.id}
                className="flex flex-col justify-between gap-4 rounded-2xl border border-border bg-card p-5 shadow-xs"
              >
                <div>
                  <div className="mb-2 flex items-center justify-between">
                    <div className="flex items-center gap-1.5">
                      <Badge
                        variant="outline"
                        className="border-info/30 bg-info-soft text-xs text-info"
                      >
                        Branch Override
                      </Badge>
                      {p.deletedAt && (
                        <Badge
                          variant="outline"
                          className="border-destructive/30 bg-destructive-soft text-[10px] text-destructive"
                        >
                          Inactive
                        </Badge>
                      )}
                    </div>
                    {p.deletedAt ? (
                      <PermissionButton
                        permission="attendance.manage"
                        target={{ branchId: p.branchId, global: !p.branchId }}
                        size="sm"
                        variant="outline"
                        onClick={() => onRestorePolicy(p)}
                        className="flex h-7 cursor-pointer items-center gap-1 border-primary/30 text-xs text-primary hover:bg-primary-soft"
                        title="Restore policy"
                      >
                        <RotateCcw className="h-3 w-3" />
                        Restore
                      </PermissionButton>
                    ) : (
                      <div className="flex items-center">
                        <PermissionButton
                          permission="attendance.manage"
                          target={{ branchId: p.branchId, global: !p.branchId }}
                          variant="ghost"
                          size="icon"
                          title="Edit policy"
                          disabled={loadingDetail}
                          onClick={() => {
                            void onEditPolicy(p);
                          }}
                        >
                          <Pencil className="size-3.5" />
                        </PermissionButton>
                        <PermissionButton
                          permission="attendance.manage"
                          target={{ branchId: p.branchId, global: !p.branchId }}
                          variant="ghost"
                          size="icon"
                          title="Delete policy"
                          onClick={() => onDeletePolicy(p)}
                          className="text-muted-foreground hover:text-destructive"
                        >
                          <Trash2 className="size-3.5" />
                        </PermissionButton>
                      </div>
                    )}
                  </div>
                  <h4 className="font-serif text-sm font-bold text-foreground">
                    <EntityLink
                      type="branch"
                      id={p.branchId}
                      label={p.branchName || 'Branch Policy'}
                    />
                  </h4>
                  <p className="mt-1 text-xs text-muted-foreground">
                    Tracking: {p.trackingMode} • Full: {p.fullDayHours}h / Half: {p.halfDayHours}h
                  </p>
                </div>

                <div className="flex items-center justify-between border-t border-border pt-3 text-xs text-muted-foreground">
                  <span>Interval: {p.pingInterval || 'N/A'}</span>
                  <span>Auto-Checkout: {p.autoCheckoutOnMissingPings ? 'Active' : 'Off'}</span>
                </div>
              </div>
            ))}
          </div>
        )}
      </div>
    </div>
  );
}
