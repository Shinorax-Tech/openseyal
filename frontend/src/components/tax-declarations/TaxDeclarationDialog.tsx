import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { useState, type FormEvent } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { seyalFeaturesFilesAttachmentsUploadFileEndpoint as uploadFile } from '@/api/endpoints/file-management/file-management';
import {
  seyalFeaturesPayrollTaxDeclarationsCreateMyTaxDeclarationEndpoint as createDeclaration,
  seyalFeaturesPayrollTaxDeclarationsUpdateMyTaxDeclarationEndpoint as updateDeclaration,
  useSeyalFeaturesPayrollTaxDeclarationsGetTaxInvestmentRequirementsEndpoint as useRequirements,
} from '@/api/endpoints/tax-declarations-poi/tax-declarations-poi';
import {
  SeyalDomainEnumsFilePurpose as FilePurpose,
  type SeyalDomainEnumsInvestmentType as Investment,
  type SeyalDomainEnumsTaxRegime as Regime,
  type SeyalDomainConstantsTaxFieldDefinition as TaxField,
  type SeyalFeaturesPayrollTaxDeclarationsTaxDeclarationItemInput as ItemInput,
  type SeyalFeaturesPayrollTaxDeclarationsTaxDeclarationResponse as Declaration,
} from '@/api/models';
import { DatePicker } from '@/components/common/DatePicker';
import { NumberInput } from '@/components/common/NumberInput';
import { Choice, enumLabel, Field } from '@/components/leaves/earned/EarnedFields';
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
import { getErrorMessage, getErrorStatus } from '@/lib/errorUtils';
import { getFieldOptions } from '@/schema';
import { toast } from '@/components/ui/toast';
import { refreshDeclarations, sectionLabel } from './declarationQueries';

type InvestmentDraft = {
  key: string;
  type?: Investment;
  amount: string;
  details: Record<string, string>;
  proofId?: string | null;
  proofName?: string | null;
  file?: File;
};
const regimes = getFieldOptions('InvestmentDeclarations', 'taxRegime') as {
  value: Regime;
  label: string;
}[];
function fieldError(field: TaxField, value: string) {
  if (!value.trim()) return field.isRequired ? `${field.label} is required.` : '';
  if (field.regexPattern && !new RegExp(field.regexPattern).test(value)) {
    return field.regexError || `Check ${field.label}.`;
  }
  return '';
}

function InvestmentField({
  field,
  value,
  onChange,
  busy,
}: {
  field: TaxField;
  value: string;
  onChange: (value: string) => void;
  busy: boolean;
}) {
  return (
    <Field label={field.label}>
      {(id) =>
        field.type === 'date' ? (
          <DatePicker
            id={id}
            value={value || null}
            onChange={(date) => onChange(date ?? '')}
            disabled={busy}
          />
        ) : field.type === 'number' ? (
          <NumberInput
            id={id}
            value={value}
            step="any"
            required={field.isRequired}
            onChange={(event) => onChange(event.target.value)}
            disabled={busy}
          />
        ) : (
          <Input
            id={id}
            value={value}
            required={field.isRequired}
            onChange={(event) => onChange(event.target.value)}
            disabled={busy}
          />
        )
      }
    </Field>
  );
}

export function TaxDeclarationDialog({
  declaration,
  onClose,
  onSaved,
}: {
  declaration?: Declaration;
  onClose: () => void;
  onSaved: (row: Declaration) => void;
}) {
  const client = useQueryClient();
  const requirements = useRequirements();
  const [initialYear] = useState(declaration?.fiscalYear ?? '');
  const [year, setYear] = useState(initialYear);
  const [initialRegime] = useState(declaration?.taxRegime);
  const [regime, setRegime] = useState(initialRegime);
  const [initialItems] = useState<InvestmentDraft[]>(() =>
    (declaration?.items ?? []).map((item, index) => ({
      key: String(index),
      type: item.investmentType,
      amount: String(item.declaredAmount ?? ''),
      details: item.additionalDetails ?? {},
      proofId: item.proofFileId,
      proofName: item.proofFileName,
    })),
  );
  const [items, setItems] = useState<InvestmentDraft[]>(initialItems);
  const [busy, setBusy] = useState(false);
  const [stale, setStale] = useState(false);
  const [error, setError] = useState('');
  const requirementsByType = new Map(
    requirements.data?.map((requirement) => [requirement.investmentType, requirement]),
  );
  const investments = (requirements.data ?? []).flatMap(({ investmentType }) =>
    investmentType ? [{ value: investmentType, label: enumLabel(investmentType) }] : [],
  );

  function updateItem(key: string, update: Partial<InvestmentDraft>) {
    setItems((current) =>
      current.map((item) => (item.key === key ? { ...item, ...update } : item)),
    );
  }

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (busy || stale || !regime || !requirements.data) return;
    setError('');
    if (!declaration && !/^(FY)?\d{2,4}-\d{2,4}$/.test(year.trim())) {
      setError('Enter a fiscal year in YYYY-YYYY format.');
      return;
    }
    for (const [index, item] of items.entries()) {
      if (
        !item.type ||
        !requirementsByType.has(item.type) ||
        !item.amount ||
        !Number.isFinite(Number(item.amount)) ||
        Number(item.amount) < 0
      ) {
        setError(`Complete the type and amount for investment ${index + 1}.`);
        return;
      }
      for (const field of requirementsByType.get(item.type)?.fields ?? []) {
        const invalid = fieldError(field, item.details[field.key] ?? '');
        if (invalid) {
          setError(`Investment ${index + 1} · ${invalid}`);
          return;
        }
      }
    }

    setBusy(true);
    try {
      const payload: ItemInput[] = [];
      for (const item of items) {
        let proofFileId = item.proofId;
        if (item.file) {
          const uploaded = await uploadFile({ file: item.file, purpose: FilePurpose.TaxProof });
          if (!uploaded.id) throw new Error('Could not upload proof.');
          proofFileId = uploaded.id;
          updateItem(item.key, {
            proofId: uploaded.id,
            proofName: uploaded.name || item.file.name,
            file: undefined,
          });
        }
        payload.push({
          investmentType: item.type,
          declaredAmount: Number(item.amount),
          additionalDetails: item.details,
          proofFileId: proofFileId ?? null,
        });
      }
      const body = { taxRegime: regime, items: payload };
      let saved: Declaration;
      if (declaration) {
        if (!declaration.id || !declaration.concurrencyToken)
          throw new Error('Declaration version unavailable.');
        saved = await updateDeclaration(declaration.id, body, {
          headers: { 'If-Match': declaration.concurrencyToken },
        });
      } else {
        saved = await createDeclaration({ ...body, fiscalYear: year.trim() });
      }
      toast.add({ title: 'Declaration submitted', type: 'success' });
      onSaved(saved);
    } catch (error) {
      const status = getErrorStatus(error);
      if (declaration && (status === 404 || status === 409 || status === 412)) {
        void refreshDeclarations(client);
      }
      if (declaration && (status === 404 || status === 412)) setStale(true);
      setError(
        status === 412
          ? 'This declaration has changed. Close this editor and reopen it.'
          : getErrorMessage(error, 'Could not submit declaration.'),
      );
    } finally {
      setBusy(false);
    }
  }

  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty:
      year !== initialYear ||
      regime !== initialRegime ||
      items.some((item) => Boolean(item.file)) ||
      JSON.stringify(items) !== JSON.stringify(initialItems),
    disabled: busy,
    onClose: onClose,
  });
  return (
    <Dialog open onOpenChange={handleOpenChange}>
      <DialogContent layout="two-column" aria-describedby={undefined}>
        <DialogHeader>
          <DialogTitle>{declaration ? 'Edit tax declaration' : 'New tax declaration'}</DialogTitle>
        </DialogHeader>
        <form className="dialog-form" onSubmit={submit}>
          <DialogBody>
            <fieldset className="space-y-4" disabled={busy}>
              <DialogGrid>
                <Field label="Fiscal year">
                  {(id) => (
                    <Input
                      id={id}
                      value={year}
                      readOnly={Boolean(declaration)}
                      placeholder="YYYY-YYYY"
                      required
                      onChange={(event) => setYear(event.target.value)}
                    />
                  )}
                </Field>
                <Choice label="Tax regime" value={regime} options={regimes} onChange={setRegime} />
              </DialogGrid>
              {requirements.isPending ? (
                <p className="text-sm text-muted-foreground">Loading investment fields…</p>
              ) : requirements.isError ? (
                <p role="alert" className="text-sm text-destructive">
                  {getErrorMessage(requirements.error, 'Could not load investment fields.')}
                </p>
              ) : (
                <>
                  {items.map((item, index) => (
                    <fieldset key={item.key} className="min-w-0 space-y-3 rounded-lg border p-3">
                      <legend className="px-1 text-sm font-medium">Investment {index + 1}</legend>
                      <DialogGrid>
                        <Choice
                          label="Investment type"
                          value={item.type}
                          options={investments}
                          onChange={(type) => {
                            if (type !== item.type) updateItem(item.key, { type, details: {} });
                          }}
                        />
                        <Field label="Section">
                          {(id) => (
                            <Input
                              id={id}
                              value={sectionLabel(
                                requirementsByType.get(item.type)?.sectionCategory,
                              )}
                              readOnly
                            />
                          )}
                        </Field>
                        <Field label="Declared amount">
                          {(id) => (
                            <NumberInput
                              id={id}
                              min={0}
                              step="any"
                              value={item.amount}
                              required
                              onChange={(event) =>
                                updateItem(item.key, { amount: event.target.value })
                              }
                            />
                          )}
                        </Field>
                        {(requirementsByType.get(item.type)?.fields ?? []).map((field) => (
                          <InvestmentField
                            key={field.key}
                            field={field}
                            value={item.details[field.key] ?? ''}
                            busy={busy}
                            onChange={(value) =>
                              updateItem(item.key, {
                                details: { ...item.details, [field.key]: value },
                              })
                            }
                          />
                        ))}
                        <div className="dialog-span-full space-y-2">
                          <Field label="Proof of investment">
                            {(id) => (
                              <Input
                                id={id}
                                key={item.file?.name ?? item.proofId ?? 'proof'}
                                type="file"
                                accept="image/*,application/pdf,video/*,audio/*"
                                onChange={(event) => {
                                  const file = event.target.files?.[0];
                                  if (file) updateItem(item.key, { file });
                                }}
                              />
                            )}
                          </Field>
                          {(item.file || item.proofId) && (
                            <div className="flex flex-wrap items-center gap-2 text-sm">
                              <span className="min-w-0 wrap-break-word">
                                {item.file?.name || item.proofName || 'Attached proof'}
                              </span>
                              <Button
                                type="button"
                                variant="ghost"
                                size="sm"
                                onClick={() =>
                                  updateItem(item.key, {
                                    file: undefined,
                                    proofId: null,
                                    proofName: null,
                                  })
                                }
                              >
                                Remove proof
                              </Button>
                            </div>
                          )}
                        </div>
                      </DialogGrid>
                      <Button
                        type="button"
                        variant="ghost"
                        size="sm"
                        onClick={() =>
                          setItems((current) => current.filter(({ key }) => key !== item.key))
                        }
                      >
                        <Trash2 /> Remove investment
                      </Button>
                    </fieldset>
                  ))}
                  <Button
                    type="button"
                    variant="outline"
                    onClick={() =>
                      setItems((current) => [
                        ...current,
                        { key: crypto.randomUUID(), amount: '', details: {} },
                      ])
                    }
                  >
                    <Plus /> Add investment
                  </Button>
                </>
              )}
            </fieldset>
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
            <Button
              type="submit"
              disabled={busy || stale || !regime || !year.trim() || !requirements.isSuccess}
            >
              {busy ? 'Submitting…' : 'Submit declaration'}
            </Button>
          </DialogFooter>
        </form>
        {discardDialog}
      </DialogContent>
    </Dialog>
  );
}
