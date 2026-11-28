import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { LookupContext } from '@/api/contextLookups';
import { refreshLeave } from '@/lib/leaveQueries';
import { useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import {
  seyalFeaturesLeaveManagementLeavePoliciesDownloadOshLeaveRegisterEndpoint as downloadRegister,
  useSeyalFeaturesLeaveManagementLeavePoliciesGetOshLeaveRegisterEvidenceEndpoint as useEvidence,
  useSeyalFeaturesLeaveManagementLeavePoliciesGetReviewedOshLeaveRegisterEndpoint as useReviewed,
  useSeyalFeaturesLeaveManagementLeavePoliciesPublishOshLeaveRegisterEndpoint as usePublish,
} from '@/api/endpoints/leave-policies/leave-policies';
import type {
  SeyalFeaturesLeaveManagementLeavePoliciesOshLeaveRegisterResponse as Register,
  SeyalFeaturesLeaveManagementLeavePoliciesOshLeaveRegisterEvidence as Evidence,
  SeyalFeaturesLeaveManagementLeavePoliciesOshLeaveRegisterRow as Row,
  SeyalFeaturesLeaveManagementLeavePoliciesPublishOshLeaveRegisterRequest as Draft,
} from '@/api/models';
import { Button } from '@/components/ui/button';
import { Card } from '@/components/ui/card';
import {
  Dialog,
  DialogBody,
  DialogContent,
  DialogFooter,
  DialogGrid,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { Download, Plus, Trash2 } from '@/components/ui/icons';
import { PageHeaderButton } from '@/components/common/PageHeaderButton';
import { FilterBar } from '@/components/common/filters/FilterBar';
import { TableActionButton } from '@/components/common/TableActionButton';
import { useGridifyUrlParams } from '@/hooks/useGridifyUrlParams';
import { usePermissions } from '@/hooks/usePermissions';
import { getErrorStatus } from '@/lib/errorUtils';
import {
  CheckField,
  DateField,
  DaysField,
  FormError,
  readOptions,
  ScopeField,
  TextField,
} from './EarnedFields';
import { EmployeeName, useEarnedEmployee } from './EarnedIdentity';
import { EarnedTable, Facts } from './EarnedTable';

export function FormXXDownload({
  employeeId,
  year,
  branchId,
  header,
  disabled,
}: {
  employeeId: string;
  year: number;
  branchId?: string | null;
  header?: boolean;
  disabled?: boolean;
}) {
  const [error, setError] = useState<unknown>();
  const [busy, setBusy] = useState(false);
  const download = async () => {
    setBusy(true);
    setError(undefined);
    try {
      const csv = await downloadRegister(
        employeeId,
        year,
        { branchId: branchId ?? undefined },
        { responseType: 'text' },
      );
      const url = URL.createObjectURL(new Blob([csv], { type: 'text/csv;charset=utf-8' }));
      const link = document.createElement('a');
      link.href = url;
      link.download = `form-xx-${year}.csv`;
      link.click();
      setTimeout(() => URL.revokeObjectURL(url), 1000);
    } catch (caught) {
      setError(caught);
    } finally {
      setBusy(false);
    }
  };
  const Action = header ? PageHeaderButton : Button;
  return (
    <div className="space-y-2">
      <Action
        variant="outline"
        disabled={disabled || busy || !employeeId || !validYear(year)}
        onClick={() => void download()}
      >
        <Download />
        {busy ? 'Downloading…' : 'Download CSV'}
      </Action>
      {getErrorStatus(error) === 404 ? (
        <p role="status" className="text-sm text-muted-foreground">
          No reviewed Form XX is available for this selection.
        </p>
      ) : (
        <FormError error={error} />
      )}
    </div>
  );
}

const validYear = (year: number) => Number.isInteger(year) && year >= 1900 && year <= 9998;

export function MyFormXX({ employeeId }: { employeeId: string }) {
  const url = useGridifyUrlParams();
  const [open, setOpen] = useState(false);
  const year = Number(url.getParam('registerYear') ?? new Date().getFullYear());
  const branchId = url.getParam('registerBranch');
  return (
    <>
      <PageHeaderButton variant="outline" onClick={() => setOpen(true)}>
        <Download />
        Form XX
      </PageHeaderButton>
      <Dialog open={open} onOpenChange={setOpen}>
        <DialogContent layout="two-column">
          <DialogHeader>
            <DialogTitle>Download Form XX</DialogTitle>
          </DialogHeader>
          <DialogBody className="space-y-4">
            <DialogGrid>
              <DaysField
                label="Calendar year"
                value={year || undefined}
                min={1900}
                max={9998}
                step={1}
                onChange={(value) => url.setParam('registerYear', value ?? 0, false)}
              />
              <ScopeField
                kind="branch"
                label="Establishment"
                value={branchId}
                empty="Default establishment"
                onChange={(value) => url.setParam('registerBranch', value, false)}
              />
            </DialogGrid>
            <FormXXDownload
              key={`${year}-${branchId}`}
              employeeId={employeeId}
              year={year}
              branchId={branchId}
            />
          </DialogBody>
          <DialogFooter>
            <Button variant="outline" onClick={() => setOpen(false)}>
              Close
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </>
  );
}

export function FormXX() {
  const url = useGridifyUrlParams();
  const employeeId = url.getParam('employeeId') ?? '';
  const year = Number(url.getParam('year') ?? new Date().getFullYear());
  const branchId = url.getParam('branchId');
  const employee = useEarnedEmployee(employeeId);
  return (
    <>
      <FilterBar>
        <ScopeField
          kind="employee"
          label="Employee"
          value={employeeId}
          name={employee.name}
          onChange={(value) => url.setParam('employeeId', value)}
        />
        <DaysField
          label="Calendar year"
          value={year || undefined}
          min={1900}
          max={9998}
          step={1}
          onChange={(value) => url.setParam('year', value ?? 0)}
        />
        <ScopeField
          kind="branch"
          label="Establishment"
          context={LookupContext.LeavePolicyTarget}
          value={branchId}
          empty="Default establishment"
          onChange={(value) => url.setParam('branchId', value)}
        />
      </FilterBar>
      {employeeId && validYear(year) ? (
        <RegisterWorkspace
          key={`${employeeId}-${year}-${branchId}`}
          employeeId={employeeId}
          year={year}
          branchId={branchId}
        />
      ) : (
        <Card className="p-5 text-sm text-muted-foreground">
          Choose an employee and calendar year to open the register.
        </Card>
      )}
    </>
  );
}

function RegisterWorkspace({
  employeeId,
  year,
  branchId,
}: {
  employeeId: string;
  year: number;
  branchId: string | null;
}) {
  const { check, scopeFor } = usePermissions();
  const global = !!scopeFor('leaves.manage')?.isGlobal;
  const scope = branchId ? { branchId } : undefined;
  const reviewed = useReviewed<Register, unknown>(employeeId, year, scope, readOptions);
  const evidence = useEvidence<Evidence, unknown>(employeeId, year, scope, {
    query: { ...readOptions.query, enabled: global },
  });
  const [edit, setEdit] = useState(false);
  const saved = reviewed.data;
  const empty = getErrorStatus(reviewed.error) === 404;
  const canEdit = check('leaves.manage', {
    branchId: branchId ?? saved?.branchId,
    global: !branchId && !saved?.branchId,
  }).allowed;
  const proof = evidence.data;
  return (
    <>
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <h2 className="font-semibold">
            <EmployeeName id={employeeId} /> · {year}
          </h2>
          <p className="text-sm text-muted-foreground">Central OSH Rules leave register</p>
        </div>
        <div className="flex flex-wrap items-start gap-2">
          <FormXXDownload
            employeeId={employeeId}
            year={year}
            branchId={branchId}
            header
            disabled={!saved}
          />
          {canEdit && (saved || empty) && (
            <PageHeaderButton permission="leaves.manage" onClick={() => setEdit(true)}>
              {saved ? 'Revise page' : 'Prepare page'}
            </PageHeaderButton>
          )}
        </div>
      </div>
      <div className="grid items-start gap-5 lg:grid-cols-2">
        <Card className="gap-4 p-5">
          <h3 className="font-semibold">Supporting evidence</h3>
          {!global ? (
            <p className="text-sm text-muted-foreground">
              Evidence requires organization-wide Leave Management.
            </p>
          ) : evidence.isPending ? (
            'Loading evidence…'
          ) : (
            <FormError error={evidence.error} />
          )}
          {proof && (
            <Facts
              items={[
                ['Entered service', proof.enteredService],
                ['Leave due dates', proof.leaveDueDates.join(', ') || '-'],
                ['Approved leave dates', proof.leaveAllowedDates.join(', ') || '-'],
                [
                  'Paid in lieu',
                  proof.paidInLieu.length ? (
                    <ul className="space-y-1">
                      {proof.paidInLieu.map((item, index) => (
                        <li key={index}>
                          {item.payDate} · {item.amount}
                        </li>
                      ))}
                    </ul>
                  ) : (
                    '-'
                  ),
                ],
                ['Protected carry-forward days', proof.currentRefusedCarryDays],
                ['Unpaid year-end excess days', proof.currentUnpaidYearEndExcessDays],
              ]}
            />
          )}
        </Card>
        <Card className="gap-4 p-5">
          <h3 className="font-semibold">Saved register</h3>
          {reviewed.isPending ? (
            'Loading saved page…'
          ) : empty ? (
            <p className="text-sm text-muted-foreground">
              No reviewed Form XX is available for this establishment and year.
            </p>
          ) : (
            <FormError error={reviewed.error} />
          )}
          {saved && (
            <>
              <Facts
                items={[
                  ['Revision', saved.revision],
                  ['Establishment', saved.establishment],
                  ['Worker', saved.workerName],
                  ['Department', saved.department],
                  ['Entered service', saved.enteredService],
                  ['Register number', saved.workerRegisterNumber],
                  ['Father’s name', saved.fatherName],
                  ['Register part', saved.adolescent ? 'Part II · Adolescents' : 'Part I · Adults'],
                  ['Review reference', saved.reviewReference],
                ]}
              />
              <EarnedTable
                query={{
                  isPending: false,
                  error: null,
                  data: { data: saved.rows.map((row, index) => ({ ...row, id: String(index) })) },
                }}
                empty="No register rows."
                columns={[
                  ...textFields
                    .slice(0, 5)
                    .map(([field, label]) => ({ label, render: (row: Row) => row[field] || '-' })),
                  { label: 'Due from', render: (row) => row.leaveDueFrom ?? '-' },
                  {
                    label: 'Declined for 12 months',
                    render: (row) => (row.leaveNotDesiredNext12Months ? 'Yes' : 'No'),
                  },
                  { label: 'Allowed from', render: (row) => row.leaveAllowedFrom ?? '-' },
                  { label: 'Advance leave wages', render: (row) => row.advanceWages ?? '-' },
                  { label: 'Discharged on', render: (row) => row.dischargedOn ?? '-' },
                  { label: 'Paid in lieu on', render: (row) => row.paidInLieuOn ?? '-' },
                  { label: 'Paid in lieu', render: (row) => row.amountPaidInLieu ?? '-' },
                  { label: 'Carry-forward', render: (row) => row.accumulatedCarryForwardDays ?? 0 },
                  { label: 'Remarks', render: (row) => row.remarks ?? '-' },
                ]}
              />
            </>
          )}
        </Card>
      </div>
      {edit && (
        <RegisterEditor
          employeeId={employeeId}
          year={year}
          branchId={branchId ?? saved?.branchId ?? null}
          saved={saved}
          reload={() => {
            void reviewed.refetch();
          }}
          close={() => setEdit(false)}
        />
      )}
    </>
  );
}

const textFields = [
  ['sicknessOrAccidents', 'Sickness or accidents'],
  ['authorisedLeave', 'Authorised leave'],
  ['lockoutOrLegalStrike', 'Lockout or legal strike'],
  ['involuntaryUnemployment', 'Involuntary unemployment'],
  ['otherInterruptions', 'Other interruptions'],
  ['advanceWages', 'Advance leave wages'],
  ['remarks', 'Remarks'],
] as const;
const dates = [
  ['leaveDueFrom', 'Leave due from'],
  ['leaveAllowedFrom', 'Leave allowed from'],
  ['dischargedOn', 'Discharged on'],
  ['paidInLieuOn', 'Paid in lieu on'],
] as const;

function RegisterEditor({
  employeeId,
  year,
  branchId,
  saved,
  reload,
  close,
}: {
  employeeId: string;
  year: number;
  branchId: string | null;
  saved?: Register;
  reload: () => void;
  close: () => void;
}) {
  const client = useQueryClient();
  const [initialDraft] = useState<Draft>({
    workerRegisterNumber: saved?.workerRegisterNumber ?? '',
    fatherName: saved?.fatherName ?? '',
    adolescent: saved?.adolescent ?? false,
    reviewReference: saved?.reviewReference ?? '',
    rows: [],
  });
  const [draft, setDraft] = useState<Draft>(initialDraft);
  const [initialRows] = useState(() =>
    (saved?.rows.length ? saved.rows : [{}]).map((row) => ({ key: crypto.randomUUID(), row })),
  );
  const [rows, setRows] = useState(initialRows);
  const publish = usePublish({
    request: { skipCachedConcurrency: true },
    mutation: {
      onSuccess: () => {
        close();
        void refreshLeave(client);
      },
      onError: (error) => {
        if (getErrorStatus(error) === 412) reload();
      },
    },
  });
  const valid =
    !!draft.workerRegisterNumber.trim() &&
    !!draft.fatherName.trim() &&
    !!draft.reviewReference.trim() &&
    rows.length > 0;
  function changeRow(key: string, patch: Partial<Row>) {
    setRows((current) =>
      current.map((item) =>
        item.key === key ? { ...item, row: { ...item.row, ...patch } } : item,
      ),
    );
  }
  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty:
      JSON.stringify(draft) !== JSON.stringify(initialDraft) ||
      JSON.stringify(rows) !== JSON.stringify(initialRows),
    disabled: publish.isPending,
    onClose: close,
  });
  return (
    <Dialog open onOpenChange={handleOpenChange}>
      <DialogContent layout="wide">
        <DialogHeader>
          <DialogTitle>{saved ? 'Revise Form XX' : 'Prepare Form XX'}</DialogTitle>
        </DialogHeader>
        <form
          className="dialog-form"
          onSubmit={(event) => {
            event.preventDefault();
            if (valid && !publish.isPending)
              publish.mutate({
                employeeId,
                year,
                data: {
                  ...draft,
                  branchId,
                  ifMatch: saved?.concurrencyToken,
                  rows: rows.map(({ row }) => row),
                },
              });
          }}
        >
          <DialogBody className="space-y-6">
            <p className="text-sm text-muted-foreground">
              <EmployeeName id={employeeId} /> · {year}{' '}
              {saved ? `· Latest revision ${saved.revision}` : ''}
            </p>
            <fieldset className="space-y-3">
              <legend className="font-semibold">Worker details</legend>
              <DialogGrid>
                <TextField
                  label="Worker register number"
                  value={draft.workerRegisterNumber}
                  maxLength={100}
                  required
                  onChange={(workerRegisterNumber) => setDraft({ ...draft, workerRegisterNumber })}
                />
                <TextField
                  label="Father’s name"
                  value={draft.fatherName}
                  maxLength={200}
                  required
                  onChange={(fatherName) => setDraft({ ...draft, fatherName })}
                />
                <CheckField
                  label="Adolescent worker"
                  checked={draft.adolescent}
                  onChange={(adolescent) => setDraft({ ...draft, adolescent })}
                />
              </DialogGrid>
            </fieldset>
            <fieldset className="space-y-3">
              <legend className="font-semibold">Dated register rows</legend>
              {rows.map(({ key, row }, index) => (
                <section key={key} className="space-y-3 rounded-lg border p-4">
                  <div className="flex items-center justify-between">
                    <h3 className="text-sm font-medium">Register row {index + 1}</h3>
                    <TableActionButton
                      label="Remove register row"
                      tone="destructive"
                      disabled={rows.length === 1}
                      onClick={() =>
                        setRows((current) => current.filter((item) => item.key !== key))
                      }
                    >
                      <Trash2 />
                    </TableActionButton>
                  </div>
                  <DialogGrid>
                    {dates.map(([field, label]) => (
                      <DateField
                        key={field}
                        label={label}
                        value={row[field]}
                        onChange={(value) => changeRow(key, { [field]: value || null })}
                      />
                    ))}
                    {textFields.map(([field, label]) => (
                      <TextField
                        key={field}
                        label={label}
                        value={row[field]}
                        onChange={(value) => changeRow(key, { [field]: value })}
                      />
                    ))}
                    <DaysField
                      label="Amount paid in lieu"
                      value={row.amountPaidInLieu ?? undefined}
                      onChange={(amountPaidInLieu) => changeRow(key, { amountPaidInLieu })}
                    />
                    <DaysField
                      label="Accumulated carry-forward days"
                      value={row.accumulatedCarryForwardDays}
                      onChange={(accumulatedCarryForwardDays) =>
                        changeRow(key, { accumulatedCarryForwardDays })
                      }
                    />
                    <CheckField
                      label="Leave declined for the next 12 months"
                      checked={row.leaveNotDesiredNext12Months}
                      onChange={(leaveNotDesiredNext12Months) =>
                        changeRow(key, { leaveNotDesiredNext12Months })
                      }
                    />
                  </DialogGrid>
                </section>
              ))}
              <Button
                type="button"
                variant="outline"
                onClick={() =>
                  setRows((current) => [...current, { key: crypto.randomUUID(), row: {} }])
                }
              >
                <Plus />
                Add register row
              </Button>
            </fieldset>
            <TextField
              label="Review reference"
              value={draft.reviewReference}
              required
              maxLength={200}
              onChange={(reviewReference) => setDraft({ ...draft, reviewReference })}
            />
            <FormError error={publish.error} />
          </DialogBody>
          <DialogFooter>
            <Button
              type="button"
              variant="outline"
              onClick={requestClose}
              disabled={publish.isPending}
            >
              Cancel
            </Button>
            <Button type="submit" disabled={!valid || publish.isPending}>
              {saved ? 'Publish revision' : 'Publish reviewed page'}
            </Button>
          </DialogFooter>
        </form>
        {discardDialog}
      </DialogContent>
    </Dialog>
  );
}
