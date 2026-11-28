import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { refreshLeave } from '@/lib/leaveQueries';
import { useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import {
  useSeyalFeaturesLeaveManagementLeavePoliciesListStatutoryLeaveGrantsEndpoint as useGrants,
  useSeyalFeaturesLeaveManagementLeavePoliciesGetStatutoryLeaveLotEndpoint as useLot,
  useSeyalFeaturesLeaveManagementLeavePoliciesCorrectStatutoryLeaveLotEndpoint as useCorrection,
} from '@/api/endpoints/leave-policies/leave-policies';
import {
  SeyalDomainEntitiesLeaveEarnedLeaveRegime as Regime,
  type GridifyPagingOfSeyalFeaturesLeaveManagementLeavePoliciesStatutoryLeaveGrantListItem as Grants,
  type SeyalFeaturesLeaveManagementLeavePoliciesStatutoryLeaveLotResponse as Lot,
} from '@/api/models';
import { FilterBar } from '@/components/common/filters/FilterBar';
import { Button } from '@/components/ui/button';
import {
  Dialog,
  DialogBody,
  DialogContent,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import {
  Sheet,
  SheetBody,
  SheetContent,
  SheetFooter,
  SheetHeader,
  SheetTitle,
} from '@/components/ui/sheet';
import { EntityLink } from '@/components/entity-inspector/EntityLink';
import { useGridifyUrlParams } from '@/hooks/useGridifyUrlParams';
import { usePermissions } from '@/hooks/usePermissions';
import { getErrorStatus } from '@/lib/errorUtils';
import {
  Choice,
  DateField,
  DaysField,
  enumLabel,
  enumOptions,
  FormError,
  readOptions,
  ScopeField,
  TextField,
} from './EarnedFields';
import { EmployeeName } from './EarnedIdentity';
import { EarnedTable, Facts, listParams } from './EarnedTable';

const sources = enumOptions({
  OshCode: Regime.OshCode,
  TamilNaduShops: Regime.TamilNaduShops,
  Combined: Regime.Combined,
});

export function StatutoryGrants() {
  const url = useGridifyUrlParams({ defaultOrderBy: 'assessmentThrough desc' });
  const employeeId = url.getParam('employeeId');
  const sourceRegime = url.getParam('source');
  const periodStart = url.getParam('periodStart');
  const id = url.getParam('lot') ?? '';
  const query = useGrants<Grants, unknown>(
    listParams(url, { employeeId, sourceRegime, periodStart }),
    readOptions,
  );
  const item = query.data?.data?.find((row) => row.id === id);
  return (
    <>
      <FilterBar>
        <ScopeField
          kind="employee"
          label="Employee"
          value={employeeId}
          empty="All employees"
          onChange={(value) => url.setParam('employeeId', value)}
        />
        <Choice
          label="Source"
          value={sourceRegime ?? 'all'}
          options={[{ value: 'all', label: 'All sources' }, ...sources]}
          onChange={(value) => url.setParam('source', value)}
        />
        <DateField
          label="Assessment period start"
          value={periodStart}
          onChange={(value) => url.setParam('periodStart', value)}
          placeholder="All periods"
        />
      </FilterBar>
      <EarnedTable
        query={query}
        url={url}
        empty="No statutory grants match these filters."
        onOpen={(row) => url.setParam('lot', row.id, false)}
        columns={[
          { label: 'Employee', render: (row) => <EmployeeName id={row.employeeId} /> },
          { label: 'Source', field: 'sourceRegime', render: (row) => enumLabel(row.sourceRegime) },
          { label: 'Period start', field: 'periodStart', render: (row) => row.periodStart },
          {
            label: 'Assessment date',
            field: 'assessmentThrough',
            render: (row) => row.assessmentThrough,
          },
          { label: 'Granted', field: 'grantedDays', render: (row) => row.grantedDays },
          { label: 'Remaining', field: 'remainingDays', render: (row) => row.remainingDays },
          { label: 'Reserved', field: 'reservedDays', render: (row) => row.reservedDays },
          { label: 'Payable', field: 'payableDays', render: (row) => row.payableDays },
          {
            label: 'Protected days',
            render: (row) => (row.protectedRefusal ? row.remainingDays : 0),
          },
        ]}
      />
      {id && (
        <LotDetail
          key={id}
          id={id}
          shared={!!item?.sharedTamilNaduPeriodStart}
          requestId={item?.refusedRequestId}
          onClose={() => url.setParam('lot', null, false)}
        />
      )}
    </>
  );
}

function LotDetail({
  id,
  shared,
  requestId,
  onClose,
}: {
  id: string;
  shared: boolean;
  requestId?: string | null;
  onClose: () => void;
}) {
  const { check } = usePermissions();
  const lot = useLot<Lot, unknown>(id, readOptions);
  const [correct, setCorrect] = useState(false);
  const data = lot.data;
  return (
    <Sheet
      open
      onOpenChange={(open) => {
        if (!open) onClose();
      }}
    >
      <SheetContent>
        <SheetHeader>
          <SheetTitle>Statutory entitlement lot</SheetTitle>
        </SheetHeader>
        <SheetBody className="space-y-4">
          {lot.isPending ? 'Loading…' : <FormError error={lot.error} />}
          {data && (
            <Facts
              items={[
                ['Employee', <EmployeeName id={data.employeeId} />],
                ['Period start', data.periodStart],
                ['Granted', data.grantedDays],
                ['Remaining', data.remainingDays],
                ['Reserved', data.reservedDays],
                ['Payable', data.payableDays],
                ['Previously corrected', data.correctedDays],
                ['Protected days', data.protectedRefusal ? data.remainingDays : 0],
                ...(requestId
                  ? [
                      [
                        'Source request',
                        <EntityLink type="leaveRequest" id={requestId} label="Rejected request" />,
                      ] as [string, React.ReactNode],
                    ]
                  : []),
              ]}
            />
          )}
          {data && (data.protectedRefusal || shared || data.remainingDays <= data.reservedDays) && (
            <p className="text-sm text-muted-foreground">
              Only unused, unreserved ordinary statutory days can be corrected here.
            </p>
          )}
        </SheetBody>
        {data &&
          !data.protectedRefusal &&
          !shared &&
          data.remainingDays > data.reservedDays &&
          check('leaves.manage', { global: true }).allowed && (
            <SheetFooter>
              <Button onClick={() => setCorrect(true)}>Correct entitlement</Button>
            </SheetFooter>
          )}
        {correct && data && (
          <CorrectionDialog
            lot={data}
            reload={() => {
              void lot.refetch();
            }}
            close={() => setCorrect(false)}
          />
        )}
      </SheetContent>
    </Sheet>
  );
}

function CorrectionDialog({
  lot,
  reload,
  close,
}: {
  lot: Lot;
  reload: () => void;
  close: () => void;
}) {
  const client = useQueryClient();
  const [days, setDays] = useState<number>();
  const [reason, setReason] = useState('');
  const [reviewToken, setReviewToken] = useState('');
  const mutation = useCorrection({
    request: { headers: { 'If-Match': lot.concurrencyToken } },
    mutation: {
      onSuccess: () => {
        close();
        void refreshLeave(client);
      },
      onError: (error) => {
        if (getErrorStatus(error) === 412) {
          setReviewToken('');
          reload();
        }
      },
    },
  });
  const valid =
    !!days && days > 0 && days <= lot.remainingDays - lot.reservedDays && !!reason.trim();
  const reviewed = reviewToken === lot.concurrencyToken;
  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty: days !== undefined || Boolean(reason.trim()),
    disabled: mutation.isPending,
    onClose: close,
  });
  return (
    <Dialog open onOpenChange={handleOpenChange}>
      <DialogContent layout="two-column">
        <DialogHeader>
          <DialogTitle>Correct statutory entitlement</DialogTitle>
        </DialogHeader>
        <DialogBody className="space-y-4">
          <DaysField
            label="Reduction (days)"
            value={days}
            max={Math.max(0, lot.remainingDays - lot.reservedDays)}
            onChange={(value) => {
              setDays(value);
              setReviewToken('');
            }}
          />
          <TextField
            label="Reason for correction"
            value={reason}
            onChange={(value) => {
              setReason(value);
              setReviewToken('');
            }}
            maxLength={500}
          />
          {reviewed && valid && (
            <Facts
              items={[
                ['Remaining before correction', lot.remainingDays],
                ['Reduction', days],
                ['Remaining after correction', lot.remainingDays - (days ?? 0)],
              ]}
            />
          )}
          <FormError error={mutation.error} />
        </DialogBody>
        <DialogFooter>
          <Button variant="outline" onClick={requestClose} disabled={mutation.isPending}>
            Cancel
          </Button>
          <Button
            disabled={!valid || mutation.isPending}
            onClick={() => {
              if (!reviewed) {
                mutation.reset();
                setReviewToken(lot.concurrencyToken);
                return;
              }
              mutation.mutate({ id: lot.id, data: { days, reason: reason.trim() } });
            }}
          >
            {reviewed ? 'Confirm reduction' : 'Review effect'}
          </Button>
        </DialogFooter>
        {discardDialog}
      </DialogContent>
    </Dialog>
  );
}
