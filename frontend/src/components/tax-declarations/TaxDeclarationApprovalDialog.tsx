import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { useState, type FormEvent } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import {
  seyalFeaturesPayrollTaxDeclarationsApproveTaxDeclarationEndpoint as approveOne,
  seyalFeaturesPayrollTaxDeclarationsBatchApproveTaxDeclarationEndpoint as approveBatch,
} from '@/api/endpoints/tax-declarations-poi/tax-declarations-poi';
import type { SeyalFeaturesPayrollTaxDeclarationsTaxDeclarationResponse as Declaration } from '@/api/models';
import { BatchResults, type BatchSummary } from '@/components/common/BatchResults';
import { NumberInput } from '@/components/common/NumberInput';
import { enumLabel, Field } from '@/components/leaves/earned/EarnedFields';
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
import { toast } from '@/components/ui/toast';
import { parseBatchOperationResult } from '@/lib/batchOperations';
import { getErrorMessage, getErrorStatus } from '@/lib/errorUtils';
import { refreshDeclarations } from './declarationQueries';

type Props = { onClose: () => void } & (
  | { declaration: Declaration; rows?: never; onProcessed?: never }
  | { declaration?: never; rows: Declaration[]; onProcessed: () => void }
);

export function TaxDeclarationApprovalDialog({ declaration, rows, onProcessed, onClose }: Props) {
  const client = useQueryClient();
  const [busy, setBusy] = useState(false);
  const [stale, setStale] = useState(false);
  const [error, setError] = useState('');
  const [result, setResult] = useState<BatchSummary | null>(null);
  const [amounts, setAmounts] = useState<Record<string, string>>({});
  const items = declaration?.items ?? [];
  const batch = rows?.map((row) => ({
    id: row.id!,
    ifMatch: row.concurrencyToken!,
    name: [row.employeeName || row.employeeCode || 'Employee', row.fiscalYear]
      .filter(Boolean)
      .join(' · '),
  }));
  const overrides = items.flatMap((item) =>
    item.id && amounts[item.id] !== undefined && Number(amounts[item.id]) !== item.declaredAmount
      ? [{ itemId: item.id, approvedAmount: Number(amounts[item.id]) }]
      : [],
  );
  const invalidAmount = items.some((item) => {
    const value = item.id ? amounts[item.id] : undefined;
    return (
      value !== undefined &&
      (value.trim() === '' ||
        !Number.isFinite(Number(value)) ||
        Number(value) < 0 ||
        Number(value) > (item.declaredAmount ?? 0))
    );
  });

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (busy || result || stale || invalidAmount) return;
    setBusy(true);
    setError('');
    try {
      if (declaration?.id && declaration.concurrencyToken) {
        await approveOne(
          declaration.id,
          { items: overrides },
          { headers: { 'If-Match': declaration.concurrencyToken } },
        );
        toast.add({ title: 'Declaration approved', type: 'success' });
        onClose();
      } else if (batch?.length) {
        const response = await approveBatch({
          items: batch.map(({ id, ifMatch }) => ({ id, ifMatch })),
        });
        setResult(parseBatchOperationResult(response, batch));
        onProcessed?.();
      }
    } catch (error) {
      const status = getErrorStatus(error);
      if (batch) onProcessed?.();
      if (batch || status === 404 || status === 409 || status === 412) setStale(true);
      setError(getErrorMessage(error, 'Could not approve declarations.'));
    } finally {
      await refreshDeclarations(client);
      setBusy(false);
    }
  }

  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty:
      !result &&
      items.some(
        (item) =>
          item.id &&
          amounts[item.id] !== undefined &&
          amounts[item.id] !== String(item.declaredAmount ?? ''),
      ),
    disabled: busy,
    onClose: onClose,
  });
  return (
    <Dialog open onOpenChange={handleOpenChange}>
      <DialogContent
        layout={declaration ? 'two-column' : 'one-column'}
        aria-describedby={undefined}
      >
        <DialogHeader>
          <DialogTitle>
            {declaration
              ? 'Approve tax declaration'
              : result
                ? 'Approval results'
                : `Approve ${batch?.length ?? 0} declarations?`}
          </DialogTitle>
        </DialogHeader>
        <form className="dialog-form" onSubmit={submit}>
          <DialogBody>
            {declaration && (
              <>
                <p className="text-sm font-medium">
                  {declaration.employeeName} · {declaration.fiscalYear}
                </p>
                <DialogGrid>
                  {items.map((item, index) => (
                    <Field
                      key={item.id ?? index}
                      label={`${enumLabel(item.investmentType)} · Declared ${formatSalaryAmount(item.declaredAmount)}`}
                    >
                      {(id) => (
                        <NumberInput
                          id={id}
                          aria-label={`Approved amount for ${enumLabel(item.investmentType)}`}
                          value={(item.id && amounts[item.id]) ?? String(item.declaredAmount ?? '')}
                          min={0}
                          max={item.declaredAmount}
                          step="any"
                          required
                          disabled={busy || stale || !item.id}
                          onChange={(event) => {
                            const amount = event.target.value;
                            if (item.id)
                              setAmounts((current) => ({ ...current, [item.id!]: amount }));
                          }}
                        />
                      )}
                    </Field>
                  ))}
                </DialogGrid>
              </>
            )}
            {result ? (
              <BatchResults result={result} />
            ) : (
              batch &&
              !error && (
                <ul className="space-y-2 text-sm">
                  {batch.map(({ id, name }) => (
                    <li key={id}>{name}</li>
                  ))}
                </ul>
              )
            )}
            {error && (
              <p role="alert" className="text-sm text-destructive">
                {error}
              </p>
            )}
          </DialogBody>
          <DialogFooter>
            <Button type="button" variant="outline" disabled={busy} onClick={requestClose}>
              {result || stale ? 'Close' : 'Cancel'}
            </Button>
            {!result && !stale && (
              <Button
                type="submit"
                disabled={busy || invalidAmount || (!declaration && !batch?.length)}
              >
                {busy ? 'Approving…' : declaration ? 'Approve' : 'Approve declared amounts'}
              </Button>
            )}
          </DialogFooter>
        </form>
        {discardDialog}
      </DialogContent>
    </Dialog>
  );
}
