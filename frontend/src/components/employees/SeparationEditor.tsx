import { Link } from 'react-router-dom';
import { usePermissions } from '@/hooks/usePermissions';
import { allAccess, capability } from '@/lib/access/permissions';
import { useQueryClient } from '@tanstack/react-query';
import { isAxiosError } from 'axios';
import * as api from '@/api/endpoints/core-hr/core-hr';
import type {
  SeyalFeaturesCoreHRSeparationsSeparationResponse as Separation,
  SeyalDomainEnumsSeparationType,
} from '@/api/models';
import { BatchEditorDialog } from '@/components/common/BatchEditorDialog';
import { BatchResults } from '@/components/common/BatchResults';
import { QueryContent } from '@/components/entity-inspector/InspectorShared';
import { SearchSelect } from '@/components/common/SearchSelect';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { useHrBatchEditor } from '@/hooks/useHrBatchEditor';
import { ifMatch } from '@/lib/batchEditor';
import { getErrorMessage } from '@/lib/errorUtils';
import { getBatchConstraints, getFieldOptions } from '@/schema';

export function SeparationDetails({ id, onClose }: { id: string; onClose: () => void }) {
  const query = api.useSeyalFeaturesCoreHRSeparationsGetSeparationEndpoint(id);
  return query.data ? (
    <SeparationEditor key={id} items={[query.data]} single onClose={onClose} />
  ) : (
    <BatchEditorDialog
      title="Separation details"
      description="Review the employee's separation."
      busy={false}
      dirty={false}
      onClose={onClose}
      actions={null}
    >
      <QueryContent query={query}>{null}</QueryContent>
    </BatchEditorDialog>
  );
}
function draft(item: Separation) {
  return {
    ...item,
    key: item.id!,
    name: item.employeeName || 'Employee',
    reason: item.reason ?? '',
    noticeDate: item.noticeDate ?? null,
    lastWorkingDay: item.lastWorkingDay ?? '',
    settlementDate: item.settlementDate ?? null,
    pf: item.pf ?? false,
    settlementDone: item.settlementDone ?? false,
  };
}
export function SeparationEditor({
  items,
  single = false,
  onClose,
  onSaved,
}: {
  items: Separation[];
  single?: boolean;
  onClose: () => void;
  onSaved?: () => void;
}) {
  const { screen, check } = usePermissions();
  const separation = single ? items[0] : undefined;
  const cashoutParams =
    separation?.employeeId &&
    separation.lastWorkingDay &&
    separation.branchId &&
    screen('/payroll').allowed &&
    check('leaves.manage', separation).allowed &&
    check('payroll.run', separation).allowed
      ? new URLSearchParams({
          tab: 'cashouts',
          kind: 'Separation',
          employeeId: separation.employeeId,
          branchId: separation.branchId,
          asOf: separation.lastWorkingDay,
          approve: 'true',
        })
      : null;
  const editor = useHrBatchEditor(items.map(draft));
  const client = useQueryClient();
  const limit = getBatchConstraints('EmployeeSeparations')?.MaxUpdate;
  const types = getFieldOptions('EmployeeSeparations', 'separationType');
  const reload = async (id: string) => {
    try {
      editor.update(id, draft(await api.seyalFeaturesCoreHRSeparationsGetSeparationEndpoint(id)));
      editor.setFailures((current) => {
        const next = { ...current };
        delete next[id];
        return next;
      });
    } catch (err) {
      editor.setError(getErrorMessage(err));
    }
  };
  const access = allAccess(editor.rows.map((row) => capability(row.canEdit, row.editDenialReason)));
  const save = () =>
    editor.submit(
      async (rows) => {
        if (rows.some((row) => row.canEdit !== true))
          throw new Error('Some records are outside your editing access.');
        if (limit && rows.length > limit) throw new Error(`Select at most ${limit} records.`);
        if (
          rows.some(
            (row) =>
              !row.concurrencyToken ||
              !row.lastWorkingDay ||
              !row.separationType ||
              (row.noticeDate && row.noticeDate > row.lastWorkingDay),
          )
        )
          throw new Error(
            'Choose a type and last working day. Notice must be on or before the last working day.',
          );
        const updates = rows.map((row) => ({
          id: row.id,
          ifMatch: ifMatch(row.concurrencyToken),
          separationType: row.separationType,
          noticeDate: row.noticeDate,
          lastWorkingDay: row.lastWorkingDay,
          reason: row.reason,
          pf: row.pf,
          settlementDone: row.settlementDone,
          settlementDate: row.settlementDate,
        }));
        if (!single)
          return api.seyalFeaturesCoreHRSeparationsBatchUpdateSeparationEndpoint({ updates });
        try {
          await api.seyalFeaturesCoreHRSeparationsUpdateSeparationEndpoint(
            rows[0].id!,
            updates[0],
            { headers: { 'If-Match': ifMatch(rows[0].concurrencyToken) } },
          );
          return {
            successful: [{ index: 0, id: rows[0].id, status: 200 }],
            failed: [],
            totalProcessed: 1,
          };
        } catch (err) {
          if (isAxiosError(err) && err.response?.status === 412)
            return {
              successful: [],
              failed: [
                {
                  index: 0,
                  status: 412,
                  errors: {
                    General: ['This separation changed. Reload and review before saving.'],
                  },
                },
              ],
              totalProcessed: 1,
            };
          throw err;
        }
      },
      async () => {
        await client.invalidateQueries({
          predicate: (query) =>
            typeof query.queryKey[0] === 'string' &&
            (query.queryKey[0].startsWith('/api/v1/separations') ||
              query.queryKey[0].startsWith('/api/v1/employees') ||
              query.queryKey[0].startsWith('/api/v1/leaves/')),
        });
        onSaved?.();
      },
    );
  return (
    <BatchEditorDialog
      title={single ? 'Separation details' : 'Edit separations'}
      description={`Review separation dates, benefits, and settlement details.${!single && limit ? ` Maximum ${limit} records.` : ''}`}
      busy={editor.busy}
      dirty={editor.dirty}
      onClose={onClose}
      actions={
        <>
          {cashoutParams && (
            <Link
              className="text-sm font-medium text-primary underline-offset-4 hover:underline"
              to={`/payroll?${cashoutParams}`}
            >
              Review leave cashout
            </Link>
          )}
          <Button
            access={access}
            disabled={
              editor.busy ||
              !editor.rows.length ||
              Object.values(editor.failures).some((failure) => failure.status === 412)
            }
            onClick={() => void save()}
          >
            Save changes
          </Button>
        </>
      }
    >
      <BatchResults result={editor.result} />
      {editor.error && (
        <p role="alert" className="text-sm text-destructive">
          {editor.error}
        </p>
      )}
      <fieldset disabled={editor.busy || !access.allowed} className="space-y-4">
        {editor.rows.map((row) => (
          <section key={row.key} className="space-y-4 rounded-xl border p-4">
            <h3 className="font-medium">
              {row.name} {row.employeeCode ? `(${row.employeeCode})` : ''}
            </h3>
            {row.updatedByName && (
              <p className="text-sm text-muted-foreground">Last updated by {row.updatedByName}</p>
            )}
            {editor.failures[row.key] && (
              <div role="alert" className="text-sm text-destructive">
                {editor.failures[row.key].message}
                {editor.failures[row.key].status === 412 && (
                  <Button variant="outline" size="sm" onClick={() => void reload(row.id!)}>
                    Reload and discard row changes
                  </Button>
                )}
              </div>
            )}
            <div className="grid gap-4 sm:grid-cols-2">
              <label className="space-y-1 text-sm">
                Separation type
                <SearchSelect
                  value={row.separationType ?? null}
                  options={types}
                  clearable={false}
                  onValueChange={(value) =>
                    editor.update(row.key, {
                      separationType: value as SeyalDomainEnumsSeparationType,
                    })
                  }
                />
              </label>
              <label className="space-y-1 text-sm">
                Notice date
                <Input
                  type="date"
                  value={row.noticeDate ?? ''}
                  max={row.lastWorkingDay || undefined}
                  onChange={(event) =>
                    editor.update(row.key, { noticeDate: event.target.value || null })
                  }
                />
              </label>
              <label className="space-y-1 text-sm">
                Last working day
                <Input
                  required
                  type="date"
                  value={row.lastWorkingDay}
                  onChange={(event) =>
                    editor.update(row.key, { lastWorkingDay: event.target.value })
                  }
                />
              </label>
              <label className="space-y-1 text-sm">
                Settlement date
                <Input
                  type="date"
                  value={row.settlementDate ?? ''}
                  onChange={(event) =>
                    editor.update(row.key, { settlementDate: event.target.value || null })
                  }
                />
              </label>
              <label className="flex items-center gap-2 text-sm">
                <input
                  type="checkbox"
                  checked={row.pf}
                  onChange={(event) => editor.update(row.key, { pf: event.target.checked })}
                />
                Provident fund
              </label>
              <label className="flex items-center gap-2 text-sm">
                <input
                  type="checkbox"
                  checked={row.settlementDone}
                  onChange={(event) =>
                    editor.update(row.key, { settlementDone: event.target.checked })
                  }
                />
                Settlement complete
              </label>
              <label className="space-y-1 text-sm sm:col-span-2">
                Reason
                <textarea
                  className="min-h-24 w-full rounded-md border bg-background p-3"
                  maxLength={1024}
                  value={row.reason}
                  onChange={(event) => editor.update(row.key, { reason: event.target.value })}
                />
              </label>
            </div>
          </section>
        ))}
      </fieldset>
    </BatchEditorDialog>
  );
}
