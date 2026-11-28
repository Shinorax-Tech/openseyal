import { useSeyalFeaturesAttendanceWfhGetWfhPolicyEndpoint } from '@/api/endpoints/attendance-wfh/attendance-wfh';
import type { SeyalFeaturesAttendanceWfhWfhPolicyResponse } from '@/api/models/seyalFeaturesAttendanceWfhWfhPolicyResponse';
import { NetworkUnavailable } from '@/components/common/NetworkUnavailable';
import { Button } from '@/components/ui/button';
import { Sheet, SheetContent, SheetBody, SheetHeader, SheetTitle } from '@/components/ui/sheet';
import { getErrorMessage } from '@/lib/errorUtils';
import { MONTH_OPTIONS } from '@/lib/dateOptions';
import { getEnumLabel } from '@/schema';

interface WfhPolicyDetailSheetProps {
  policyId: string | null;
  onOpenChange: (open: boolean) => void;
  restorePending?: boolean;
  onRestore?: (policy: SeyalFeaturesAttendanceWfhWfhPolicyResponse) => void;
  onEdit?: (policy: SeyalFeaturesAttendanceWfhWfhPolicyResponse) => void;
}

export function WfhPolicyDetailSheet({
  policyId,
  onOpenChange,
  onEdit,
  onRestore,
  restorePending,
}: WfhPolicyDetailSheetProps) {
  const { data, isLoading, isError, error, refetch } =
    useSeyalFeaturesAttendanceWfhGetWfhPolicyEndpoint(
      policyId || '',
      { includeDeleted: true },
      {
        query: { enabled: Boolean(policyId) },
      },
    );
  const fields = data
    ? [
        ['Scope', data.branchId ? data.branchName || 'Branch policy' : 'Organization-wide default'],
        ['Status', data.deletedAt ? 'Deleted' : data.isEnabled ? 'Enabled' : 'Disabled'],
        ['Allocation period', getEnumLabel('WfhPolicies', 'period', data.period ?? '')],
        ...(data.period === 'Yearly'
          ? [
              [
                'Reset month',
                MONTH_OPTIONS.find((month) => month.value === String(data.resetMonth))?.label ??
                  '-',
              ],
            ]
          : []),
        ['Allotted days', String(data.allottedDays ?? 0)],
        ['Half days', data.allowHalfDay ? 'Allowed' : 'Not allowed'],
        ['Minimum notice', `${data.minimumNoticeDays ?? 0} day(s)`],
        [
          'Consecutive day limit',
          data.allowConsecutiveDaysLimit == null
            ? 'No limit'
            : String(data.allowConsecutiveDaysLimit),
        ],
        ['Manager approval', data.requireManagerApproval ? 'Required' : 'Not required'],
      ]
    : [];
  return (
    <Sheet open={Boolean(policyId)} onOpenChange={onOpenChange}>
      <SheetContent>
        <SheetHeader>
          <SheetTitle>WFH policy details</SheetTitle>
        </SheetHeader>
        <SheetBody>
          {isLoading && (
            <p role="status" className="text-muted-foreground">
              Loading policy…
            </p>
          )}
          {isError && (
            <NetworkUnavailable
              title="Could not load policy"
              description={getErrorMessage(
                error,
                'This policy may be unavailable or you may not have access.',
              )}
              onRetry={() => refetch()}
            />
          )}
          {data && !isError && (
            <>
              <dl className="divide-y divide-border text-sm">
                {fields.map(([label, value]) => (
                  <div key={label} className="grid grid-cols-2 gap-4 py-3">
                    <dt className="text-muted-foreground">{label}</dt>
                    <dd className="text-right">{value}</dd>
                  </div>
                ))}
              </dl>
              {data.deletedAt ? (
                <>
                  <p className="text-sm text-muted-foreground">
                    Deleted {new Date(data.deletedAt).toLocaleString()}. This policy is no longer in
                    use.
                  </p>
                  {onRestore && (
                    <Button
                      disabled={restorePending || !data.id || !data.concurrencyToken}
                      onClick={() => onRestore(data)}
                    >
                      Restore policy
                    </Button>
                  )}
                </>
              ) : (
                onEdit && <Button onClick={() => onEdit(data)}>Edit policy</Button>
              )}
            </>
          )}
        </SheetBody>
      </SheetContent>
    </Sheet>
  );
}
