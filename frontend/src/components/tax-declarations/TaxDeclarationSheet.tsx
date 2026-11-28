import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { useState, type FormEvent } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import {
  seyalFeaturesPayrollTaxDeclarationsRejectTaxDeclarationEndpoint as rejectDeclaration,
  useSeyalFeaturesPayrollTaxDeclarationsGetTaxDeclarationEndpoint as useDeclaration,
  useSeyalFeaturesPayrollTaxDeclarationsGetTaxInvestmentRequirementsEndpoint as useRequirements,
} from '@/api/endpoints/tax-declarations-poi/tax-declarations-poi';
import {
  SeyalDomainEnumsInvestmentDeclarationStatus as Status,
  type SeyalFeaturesPayrollTaxDeclarationsTaxDeclarationResponse as Declaration,
} from '@/api/models';
import { ApprovalProof } from '@/components/approvals/ApprovalEvidence';
import { EntityLink } from '@/components/entity-inspector/EntityLink';
import { enumLabel, Field } from '@/components/leaves/earned/EarnedFields';
import { Facts } from '@/components/leaves/earned/EarnedTable';
import { formatSalaryAmount } from '@/components/salaries/SalaryDetails';
import { Button } from '@/components/ui/button';
import {
  Dialog,
  DialogBody,
  DialogContent,
  DialogFooter,
  DialogGrid,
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
import { toast } from '@/components/ui/toast';
import { Textarea } from '@/components/ui/textarea';
import { getErrorMessage, getErrorStatus } from '@/lib/errorUtils';
import { getEnumLabel } from '@/schema';
import { refreshDeclarations, sectionLabel, useDeclarationReview } from './declarationQueries';
import { TaxDeclarationApprovalDialog } from './TaxDeclarationApprovalDialog';

export function TaxDeclarationSheet({
  id,
  ownerId,
  review,
  onClose,
  onEdit,
}: {
  id: string;
  ownerId?: string | null;
  review: boolean;
  onClose: () => void;
  onEdit: (row: Declaration) => void;
}) {
  const access = useDeclarationReview();
  const query = useDeclaration(id, { query: { retry: false } });
  const row = query.data;
  const [approveTarget, setApproveTarget] = useState<Declaration | null>(null);
  const [rejectTarget, setRejectTarget] = useState<Declaration | null>(null);
  const canEdit =
    row &&
    ownerId &&
    row.employeeId === ownerId &&
    row.concurrencyToken &&
    (row.status === Status.Pending || row.status === Status.YetToBeConfirmed);
  const canApprove = review && row && access.canApprove(row);
  const canReject = review && row && access.canReject(row);

  return (
    <Sheet
      open
      onOpenChange={(open) => {
        if (!open) onClose();
      }}
    >
      <SheetContent aria-describedby={undefined}>
        <SheetHeader>
          <SheetTitle>Tax declaration details</SheetTitle>
        </SheetHeader>
        <SheetBody className="space-y-6">
          {query.isPending ? (
            <p className="text-sm text-muted-foreground">Loading declaration…</p>
          ) : query.isError ? (
            <p role="alert" className="text-sm text-destructive">
              {getErrorMessage(query.error, 'Could not load declaration.')}
            </p>
          ) : (
            row && <DeclarationDetails declaration={row} />
          )}
        </SheetBody>
        {row && !query.isError && (canEdit || canApprove || canReject) && (
          <SheetFooter>
            {canEdit && (
              <Button disabled={query.isFetching} onClick={() => onEdit(row)}>
                Edit
              </Button>
            )}
            {canReject && (
              <Button
                variant="outline"
                disabled={query.isFetching}
                onClick={() => setRejectTarget(row)}
              >
                Return for changes
              </Button>
            )}
            {canApprove && (
              <Button disabled={query.isFetching} onClick={() => setApproveTarget(row)}>
                Approve
              </Button>
            )}
          </SheetFooter>
        )}
        {rejectTarget && (
          <ReturnDeclarationDialog
            declaration={rejectTarget}
            onClose={() => setRejectTarget(null)}
          />
        )}
        {approveTarget && (
          <TaxDeclarationApprovalDialog
            declaration={approveTarget}
            onClose={() => setApproveTarget(null)}
          />
        )}
      </SheetContent>
    </Sheet>
  );
}

const maxReturnReasonLength = 2000;

function ReturnDeclarationDialog({
  declaration,
  onClose,
}: {
  declaration: Declaration;
  onClose: () => void;
}) {
  const client = useQueryClient();
  const [reason, setReason] = useState('');
  const [busy, setBusy] = useState(false);
  const [stale, setStale] = useState(false);
  const [error, setError] = useState('');
  const text = reason.trim();
  const valid = Boolean(text && text.length <= maxReturnReasonLength);

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!valid || busy || stale || !declaration.id || !declaration.concurrencyToken) return;
    setBusy(true);
    setError('');
    try {
      await rejectDeclaration(
        declaration.id,
        { reason: text },
        {
          headers: { 'If-Match': declaration.concurrencyToken },
        },
      );
      await refreshDeclarations(client);
      toast.add({ title: 'Declaration returned for changes', type: 'success' });
      onClose();
    } catch (error) {
      const status = getErrorStatus(error);
      if (status === 404 || status === 409 || status === 412) {
        setStale(true);
        void refreshDeclarations(client);
      }
      setError(
        status === 412
          ? 'This declaration has changed. Close this dialog and review the latest version.'
          : getErrorMessage(error, 'Could not return declaration.'),
      );
    } finally {
      setBusy(false);
    }
  }

  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty: Boolean(reason.trim()),
    disabled: busy,
    onClose: onClose,
  });
  return (
    <Dialog open onOpenChange={handleOpenChange}>
      <DialogContent layout="one-column" aria-describedby={undefined}>
        <DialogHeader>
          <DialogTitle>Return declaration for changes</DialogTitle>
        </DialogHeader>
        <form className="dialog-form" onSubmit={submit}>
          <DialogBody>
            <DialogGrid>
              <Field label="Reason">
                {(id) => (
                  <Textarea
                    id={id}
                    value={reason}
                    maxLength={maxReturnReasonLength}
                    required
                    disabled={busy}
                    onChange={(event) => setReason(event.target.value)}
                  />
                )}
              </Field>
            </DialogGrid>
            {error && (
              <p role="alert" className="text-sm text-destructive">
                {error}
              </p>
            )}
          </DialogBody>
          <DialogFooter>
            <Button type="button" variant="outline" disabled={busy} onClick={requestClose}>
              Cancel
            </Button>
            <Button type="submit" disabled={!valid || busy || stale}>
              {busy ? 'Returning…' : 'Return for changes'}
            </Button>
          </DialogFooter>
        </form>
        {discardDialog}
      </DialogContent>
    </Dialog>
  );
}

function DeclarationDetails({ declaration }: { declaration: Declaration }) {
  const requirements = useRequirements();
  return (
    <>
      <Facts
        items={[
          [
            'Employee',
            <EntityLink
              type="employee"
              id={declaration.employeeId}
              label={declaration.employeeName || 'Employee'}
            />,
          ],
          ['Employee code', declaration.employeeCode],
          ['Branch', declaration.branchName],
          ['Department', declaration.departmentName],
          ['Fiscal year', declaration.fiscalYear],
          [
            'Tax regime',
            getEnumLabel('InvestmentDeclarations', 'taxRegime', declaration.taxRegime ?? '') || '—',
          ],
          [
            'Status',
            getEnumLabel('InvestmentDeclarations', 'status', declaration.status ?? '') || '—',
          ],
          [
            'Submitted on',
            declaration.submittedOn
              ? new Date(declaration.submittedOn).toLocaleDateString()
              : undefined,
          ],
          ['Reviewed by', declaration.reviewedByName],
        ]}
      />
      {declaration.returnReason && (
        <section className="space-y-1 rounded-xl border p-4">
          <h3 className="text-sm font-medium">Reason for return</h3>
          <p className="text-sm wrap-break-word whitespace-pre-wrap">{declaration.returnReason}</p>
        </section>
      )}
      <section className="space-y-4">
        <h3 className="font-semibold">Investments</h3>
        {declaration.items?.length ? (
          declaration.items.map((item, index) => {
            const fields =
              requirements.data?.find(
                ({ investmentType }) => investmentType === item.investmentType,
              )?.fields ?? [];
            const label = (key: string) =>
              fields.find((field) => field.key.toLowerCase() === key.toLowerCase())?.label ??
              enumLabel(key);
            return (
              <section key={item.id ?? index} className="space-y-3 rounded-xl border p-4">
                <h4 className="text-sm font-medium">{enumLabel(item.investmentType)}</h4>
                <Facts
                  items={[
                    ['Section', sectionLabel(item.sectionCategory)],
                    ['Declared amount', formatSalaryAmount(item.declaredAmount)],
                    ...(declaration.status === Status.Reviewed
                      ? [
                          ['Approved amount', formatSalaryAmount(item.approvedAmount)] as [
                            string,
                            string,
                          ],
                        ]
                      : []),
                    ...Object.entries(item.additionalDetails ?? {}).map(
                      ([key, value]): [string, string] => [label(key), value],
                    ),
                  ]}
                />
                {item.proofFileId && (
                  <ApprovalProof id={item.proofFileId} name={item.proofFileName} />
                )}
              </section>
            );
          })
        ) : (
          <p className="text-sm text-muted-foreground">No investments declared.</p>
        )}
      </section>
    </>
  );
}
