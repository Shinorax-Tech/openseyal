import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { useState, type FormEvent } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import {
  seyalFeaturesPayrollFbpDeclarationsCreateMyFbpDeclarationEndpoint as createDeclaration,
  seyalFeaturesPayrollFbpDeclarationsUpdateMyFbpDeclarationEndpoint as updateDeclaration,
} from '@/api/endpoints/fbp-declarations/fbp-declarations';
import { seyalFeaturesPayrollReimbursementClaimsGetMyReimbursementComponentOptionsEndpoint as getComponentOptions } from '@/api/endpoints/reimbursement-claims/reimbursement-claims';
import {
  SeyalDomainEnumsFbpDeclarationStatus as Status,
  type SeyalFeaturesPayrollFbpDeclarationsCreateMyFbpDeclarationRequest as CreateRequest,
} from '@/api/models';
import { NumberInput } from '@/components/common/NumberInput';
import { SearchSelect } from '@/components/common/SearchSelect';
import { Field, FormError } from '@/components/leaves/earned/EarnedFields';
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
import { Plus, Trash2 } from '@/components/ui/icons';
import { Input } from '@/components/ui/input';
import { toast } from '@/components/ui/toast';
import { getErrorStatus } from '@/lib/errorUtils';
import { ConditionalOperator as Operator, GridifyQueryBuilder } from '@/lib/gridify';
import { refreshFbp, type Declaration } from './fbpQueries';

type DraftAllocation = {
  key: string;
  componentId: string | null;
  componentName?: string | null;
  amount: string;
};

async function loadComponents(query: string, excluded: string[], signal?: AbortSignal) {
  const builder = new GridifyQueryBuilder().setPage(1).setPageSize(20);
  for (const id of excluded) builder.and(true).addCondition('id', Operator.NotEqual, id);
  const name = query.trim();
  if (name) builder.and(true).addCondition('name', Operator.Contains, name, false);
  const { data } = await getComponentOptions(
    { ...builder.build(), isFbpComponent: true },
    undefined,
    signal,
  );
  return (data ?? []).map(({ id, name }) => {
    if (!id || !name) throw new Error('Could not load FBP components.');
    return { value: id, label: name };
  });
}

function validAmount(value: string) {
  return value.trim() !== '' && Number.isFinite(Number(value)) && Number(value) >= 0;
}

export function FbpEditorDialog({
  declaration,
  onClose,
  onSaved,
}: {
  declaration?: Declaration;
  onClose: () => void;
  onSaved: (declaration: Declaration) => void;
}) {
  const client = useQueryClient();
  const [initialYear] = useState(declaration?.fiscalYear ?? '');
  const [year, setYear] = useState(initialYear);
  const [initialPool] = useState(String(declaration?.totalFbpPool ?? ''));
  const [pool, setPool] = useState(initialPool);
  const [initialAllocations] = useState<DraftAllocation[]>(() =>
    (declaration?.allocations ?? []).map((item, index) => ({
      key: String(index),
      componentId: item.reimbursementComponentId ?? null,
      componentName: item.reimbursementComponentName,
      amount: String(item.declaredAmount ?? ''),
    })),
  );
  const [allocations, setAllocations] = useState<DraftAllocation[]>(initialAllocations);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const [stale, setStale] = useState(false);
  const total = allocations.reduce((sum, row) => sum + Number(row.amount), 0);
  const componentIds = allocations.map((row) => row.componentId);
  const overPool =
    Number.isFinite(total) &&
    total - Number(pool) > Number.EPSILON * Math.max(total, 1) * Math.max(allocations.length, 1);
  const valid =
    /^(FY)?\d{2,4}-\d{2,4}$/.test(year.trim()) &&
    validAmount(pool) &&
    Number.isFinite(total) &&
    !overPool &&
    new Set(componentIds).size === allocations.length &&
    allocations.every((row) => row.componentId && validAmount(row.amount));

  function updateRow(key: string, patch: Partial<DraftAllocation>) {
    setAllocations((current) =>
      current.map((row) => (row.key === key ? { ...row, ...patch } : row)),
    );
  }

  async function save(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (busy || stale || !valid) return;
    const submitter = (event.nativeEvent as SubmitEvent).submitter;
    const status =
      submitter?.getAttribute('value') === Status.Submitted ? Status.Submitted : Status.Draft;
    const body = {
      status,
      totalFbpPool: Number(pool),
      allocations: allocations.map(({ componentId, amount }) => ({
        reimbursementComponentId: componentId!,
        declaredAmount: Number(amount),
      })),
    } satisfies Omit<CreateRequest, 'fiscalYear'>;
    setBusy(true);
    setError(null);
    try {
      let saved: Declaration;
      if (declaration) {
        if (!declaration.id || !declaration.concurrencyToken) return;
        saved = await updateDeclaration(declaration.id, body, {
          headers: { 'If-Match': declaration.concurrencyToken },
        });
      } else {
        saved = await createDeclaration({ ...body, fiscalYear: year.trim() });
      }
      void refreshFbp(client);
      toast.add({
        type: 'success',
        title: status === Status.Submitted ? 'Declaration submitted' : 'Draft saved',
      });
      onSaved(saved);
    } catch (error) {
      setError(error);
      const status = getErrorStatus(error);
      if (declaration && (status === 404 || status === 409 || status === 412)) {
        setStale(true);
        void refreshFbp(client);
      }
    } finally {
      setBusy(false);
    }
  }

  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty:
      year !== initialYear ||
      pool !== initialPool ||
      JSON.stringify(allocations) !== JSON.stringify(initialAllocations),
    disabled: busy,
    onClose: onClose,
  });
  return (
    <Dialog open onOpenChange={handleOpenChange}>
      <DialogContent layout="two-column" aria-describedby={undefined}>
        <DialogHeader>
          <DialogTitle>{declaration ? 'Edit FBP declaration' : 'New FBP declaration'}</DialogTitle>
        </DialogHeader>
        <form className="dialog-form" onSubmit={save}>
          <DialogBody className="space-y-5">
            <DialogGrid>
              <Field label="Fiscal year">
                {(id) => (
                  <Input
                    id={id}
                    value={year}
                    onChange={(event) => setYear(event.target.value)}
                    disabled={busy || Boolean(declaration) || stale}
                    required
                    placeholder="YYYY-YYYY"
                  />
                )}
              </Field>
              <Field label="FBP pool">
                {(id) => (
                  <NumberInput
                    id={id}
                    value={pool}
                    onChange={(event) => setPool(event.target.value)}
                    min={0}
                    step={0.01}
                    disabled={busy || stale}
                    required
                  />
                )}
              </Field>
            </DialogGrid>
            <div className="flex flex-wrap items-center justify-between gap-2 border-t pt-4">
              <h3 className="text-sm font-medium">Allocations</h3>
              <Button
                type="button"
                variant="outline"
                size="sm"
                disabled={busy || stale}
                onClick={() =>
                  setAllocations((current) => [
                    ...current,
                    { key: crypto.randomUUID(), componentId: null, amount: '' },
                  ])
                }
              >
                <Plus /> Add allocation
              </Button>
            </div>
            {allocations.map((row, index) => (
              <DialogGrid key={row.key}>
                <Field label="Component">
                  {(id) => (
                    <SearchSelect
                      id={id}
                      aria-label={`Component for allocation ${index + 1}`}
                      value={row.componentId}
                      onValueChange={(componentId) =>
                        updateRow(row.key, { componentId, componentName: undefined })
                      }
                      initialOption={
                        row.componentId && row.componentName
                          ? { value: row.componentId, label: row.componentName }
                          : null
                      }
                      loadOptions={(text, signal) =>
                        loadComponents(
                          text,
                          componentIds.filter(
                            (id): id is string => Boolean(id) && id !== row.componentId,
                          ),
                          signal,
                        )
                      }
                      emptyText="No eligible components found."
                      placeholder="Select component"
                      disabled={busy || stale}
                    />
                  )}
                </Field>
                <div className="flex items-end gap-2">
                  <div className="min-w-0 grow">
                    <Field label="Declared amount">
                      {(id) => (
                        <NumberInput
                          id={id}
                          value={row.amount}
                          onChange={(event) => updateRow(row.key, { amount: event.target.value })}
                          min={0}
                          step={0.01}
                          disabled={busy || stale}
                          required
                        />
                      )}
                    </Field>
                  </div>
                  <Button
                    type="button"
                    size="icon"
                    variant="ghost"
                    aria-label={`Remove allocation ${index + 1}`}
                    disabled={busy || stale}
                    onClick={() =>
                      setAllocations((current) => current.filter((item) => item.key !== row.key))
                    }
                  >
                    <Trash2 />
                  </Button>
                </div>
              </DialogGrid>
            ))}
            <p className="text-sm">
              Declared total{' '}
              <span className="font-medium">
                {Number.isFinite(total) ? formatSalaryAmount(total) : '—'}
              </span>
            </p>
            {overPool && (
              <p role="alert" className="text-sm text-destructive">
                The declared total exceeds the FBP pool.
              </p>
            )}
            <FormError error={error} fallback="Could not save the declaration." />
          </DialogBody>
          <DialogFooter>
            <Button type="button" variant="outline" disabled={busy} onClick={requestClose}>
              {stale ? 'Close' : 'Cancel'}
            </Button>
            {!stale && (
              <>
                <Button
                  type="submit"
                  variant="outline"
                  value={Status.Draft}
                  disabled={busy || !valid}
                >
                  Save draft
                </Button>
                <Button type="submit" value={Status.Submitted} disabled={busy || !valid}>
                  Submit
                </Button>
              </>
            )}
          </DialogFooter>
        </form>
        {discardDialog}
      </DialogContent>
    </Dialog>
  );
}
