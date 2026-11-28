import { useOptimisticRecord } from '@/hooks/useOptimisticRecord';
import type { SeyalFeaturesCoreHREmployeesEmployeeResponse as Employee } from '@/api/models';
import {
  seyalFeaturesCoreHRBankDetailsUpdateEmployeeBankDetailEndpoint,
  seyalFeaturesCoreHRContactsUpdateEmployeeContactEndpoint,
  seyalFeaturesCoreHREmployeesGetEmployeeEndpoint,
} from '@/api/endpoints/core-hr/core-hr';
import { BatchEditorDialog } from '@/components/common/BatchEditorDialog';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { ifMatch } from '@/lib/batchEditor';
import { getErrorMessage } from '@/lib/errorUtils';
import { toast } from '@/components/ui/toast';

export function EmployeePersonalEditor({
  employee,
  type,
  onClose,
  onSaved,
}: {
  employee: Employee;
  type: 'contact' | 'bank';
  onClose: () => void;
  onSaved: () => Promise<unknown>;
}) {
  const makeDraft = (item: Employee) =>
    type === 'contact'
      ? {
          phone: item.contact?.phone ?? '',
          alternatePhone: item.contact?.alternatePhone ?? '',
          email: item.contact?.email ?? '',
          bankName: '',
          accountNumber: '',
          bankRoutingCode: '',
          nationalTaxId: '',
        }
      : {
          phone: '',
          alternatePhone: '',
          email: '',
          bankName: item.bankDetail?.bankName ?? '',
          accountNumber: item.bankDetail?.accountNumber ?? '',
          bankRoutingCode: item.bankDetail?.bankRoutingCode ?? '',
          nationalTaxId: item.bankDetail?.nationalTaxId ?? '',
        };
  const record = useOptimisticRecord(`${employee.id}:${type}`, {
    draft: makeDraft(employee),
    token:
      type === 'contact'
        ? employee.contact?.concurrencyToken
        : employee.bankDetail?.concurrencyToken,
  });
  const { draft, setDraft, busy, dirty, stale, error, locked } = record;
  const fields =
    type === 'contact'
      ? ([
          ['email', 'Personal email', 'email', 256],
          ['phone', 'Phone', 'tel', 50],
          ['alternatePhone', 'Emergency phone', 'tel', 50],
        ] as const)
      : ([
          ['bankName', 'Bank name', 'text', 256],
          ['accountNumber', 'Account number', 'text', 50],
          ['bankRoutingCode', 'Routing / IFSC code', 'text', 50],
          ['nationalTaxId', 'Tax ID / PAN', 'text', 50],
        ] as const);
  const save = async (event: React.FormEvent) => {
    event.preventDefault();
    let refreshError: unknown;
    const result = await record.save(async ({ draft, token }) => {
      const options = { headers: { 'If-Match': ifMatch(token ?? undefined) } };
      if (type === 'contact')
        await seyalFeaturesCoreHRContactsUpdateEmployeeContactEndpoint(
          employee.id!,
          {
            ifMatch: token,
            email: draft.email.trim(),
            phone: draft.phone.trim(),
            alternatePhone: draft.alternatePhone.trim() || null,
          },
          options,
        );
      else
        await seyalFeaturesCoreHRBankDetailsUpdateEmployeeBankDetailEndpoint(
          employee.id!,
          {
            ifMatch: token,
            bankName: draft.bankName.trim(),
            accountNumber: draft.accountNumber.trim(),
            bankRoutingCode: draft.bankRoutingCode.trim(),
            nationalTaxId: draft.nationalTaxId.trim(),
          },
          options,
        );
      try {
        await onSaved();
      } catch (error) {
        refreshError = error;
      }
      return { draft, token };
    });
    if (result.ok) {
      toast.add({ title: 'Details saved', type: 'success' });
      if (refreshError)
        toast.add({
          title: 'Could not refresh details',
          description: getErrorMessage(refreshError),
          type: 'error',
        });
      onClose();
    }
  };
  const reload = () =>
    record.reload(async () => {
      const item = await seyalFeaturesCoreHREmployeesGetEmployeeEndpoint(employee.id!);
      return {
        draft: makeDraft(item),
        token:
          type === 'contact' ? item.contact?.concurrencyToken : item.bankDetail?.concurrencyToken,
      };
    });
  return (
    <BatchEditorDialog
      title={type === 'contact' ? 'Edit contact information' : 'Edit bank details'}
      description={`${employee.firstName ?? ''} ${employee.lastName ?? ''}`}
      busy={busy}
      dirty={dirty}
      onClose={onClose}
      actions={
        <Button type="submit" form="employee-personal-form" disabled={locked || !dirty}>
          Save changes
        </Button>
      }
    >
      {error && (
        <p role="alert" className="text-sm text-destructive">
          {error}
        </p>
      )}
      {stale && (
        <Button variant="outline" disabled={busy} onClick={() => void reload()}>
          Reload and discard changes
        </Button>
      )}
      <form id="employee-personal-form" onSubmit={save}>
        <fieldset disabled={locked} className="grid gap-4 sm:grid-cols-2">
          {fields.map(([key, label, inputType, max]) => (
            <label key={key} className="space-y-1 text-sm">
              {label}
              <Input
                value={draft[key]}
                type={inputType}
                maxLength={max}
                required={key !== 'alternatePhone'}
                autoComplete="off"
                onChange={(event) => {
                  setDraft({ ...draft, [key]: event.target.value });
                }}
              />
            </label>
          ))}
        </fieldset>
      </form>
    </BatchEditorDialog>
  );
}
