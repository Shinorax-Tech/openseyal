import type { SeyalFeaturesCoreHRResignationsPoliciesResignationPolicyResponse as Policy } from '@/api/models';
import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import { NumberInput } from '@/components/common/NumberInput';
import { SearchSelect } from '@/components/common/SearchSelect';
import { TableActionButton } from '@/components/common/TableActionButton';
import { EntityLink } from '@/components/entity-inspector/EntityLink';
import { Loader2, Pencil, Save, Trash2, X } from '@/components/ui/icons';
import { TableCell, TableRow } from '@/components/ui/table';
import { usePermissions } from '@/hooks/usePermissions';

interface PolicyEditor {
  policy: Policy;
  branchId: string | null;
  branchName: string;
  noticeDays: string;
  isSaving: boolean;
  invalidNoticeDays: boolean;
  onBranchChange: (value: string | null) => void;
  onNoticeDaysChange: (value: string) => void;
  onSave: () => void;
  onCancel: () => void;
}

export function ResignationPolicyRow({
  policy,
  editor,
  loading,
  disabled,
  onEdit,
  onDelete,
}: {
  policy: Policy;
  editor: PolicyEditor | null;
  loading: boolean;
  disabled: boolean;
  onEdit: () => void;
  onDelete: () => void;
}) {
  const { check } = usePermissions();
  const target = { branchId: policy.branchId, global: !policy.branchId };
  const actionsDisabled = disabled || !policy.id || !policy.concurrencyToken;

  return (
    <TableRow>
      <TableCell>
        {editor ? (
          <SearchSelect
            aria-label="Policy branch"
            value={editor.branchId}
            onValueChange={editor.onBranchChange}
            loadOptions={
              createLookupLoaders(LookupContext.ResignationPolicyTarget).loadBranchOptions
            }
            initialOption={
              editor.branchId ? { value: editor.branchId, label: editor.branchName } : null
            }
            placeholder="Organization default"
            defaultOption={{ value: null, label: 'Organization default' }}
            searchPlaceholder="Search branches…"
            triggerClassName="w-56"
            disabled={editor.isSaving}
          />
        ) : (
          <EntityLink
            type="branch"
            id={policy.branchId}
            label={policy.branchName || 'Organization default'}
          />
        )}
      </TableCell>
      <TableCell>
        {editor ? (
          <NumberInput
            aria-label="Required notice days"
            min={0}
            max={3650}
            step={1}
            value={editor.noticeDays}
            onChange={(event) => editor.onNoticeDaysChange(event.target.value)}
            disabled={editor.isSaving}
            className="h-8 w-28"
          />
        ) : (
          `${policy.requiredNoticeDays ?? 0} days`
        )}
      </TableCell>
      <TableCell className="text-right">
        <div className="flex items-center justify-end gap-1">
          {editor ? (
            <>
              <TableActionButton
                label={editor.isSaving ? 'Saving policy…' : 'Save policy'}
                tone="success"
                access={check('resignations.manage', {
                  branchId: editor.branchId,
                  global: !editor.branchId,
                })}
                disabled={
                  editor.isSaving ||
                  editor.invalidNoticeDays ||
                  !editor.policy.id ||
                  !editor.policy.concurrencyToken ||
                  !check('resignations.manage', {
                    branchId: editor.policy.branchId,
                    global: !editor.policy.branchId,
                  }).allowed
                }
                onClick={editor.onSave}
              >
                {editor.isSaving ? <Loader2 className="animate-spin" /> : <Save />}
              </TableActionButton>
              <TableActionButton
                label="Cancel editing"
                disabled={editor.isSaving}
                onClick={editor.onCancel}
              >
                <X />
              </TableActionButton>
            </>
          ) : (
            <>
              <TableActionButton
                label={loading ? 'Loading policy…' : 'Edit policy'}
                permission="resignations.manage"
                target={target}
                disabled={actionsDisabled}
                onClick={onEdit}
              >
                {loading ? <Loader2 className="animate-spin" /> : <Pencil />}
              </TableActionButton>
              <TableActionButton
                label="Delete policy"
                tone="destructive"
                permission="resignations.manage"
                target={target}
                disabled={actionsDisabled}
                onClick={onDelete}
              >
                <Trash2 />
              </TableActionButton>
            </>
          )}
        </div>
      </TableCell>
    </TableRow>
  );
}
