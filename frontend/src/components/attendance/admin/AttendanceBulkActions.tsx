import { PageHeaderButton } from '@/components/common/PageHeaderButton';
import { useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { Button } from '@/components/ui/button';
import { Checkbox } from '@/components/ui/checkbox';
import { BatchEditorDialog } from '@/components/common/BatchEditorDialog';
import { BatchResults } from '@/components/common/BatchResults';
import { ConfirmDialog } from '@/components/common/ConfirmDialog';
import { getBatchConstraints, canPerform } from '@/schema';
import { useHrBatchEditor } from '@/hooks/useHrBatchEditor';
import { usePermissions } from '@/hooks/usePermissions';
import { getErrorMessage } from '@/lib/errorUtils';
import { AttendanceBatchFields } from './AttendanceBatchFields';
import {
  newDraft,
  recordDraft,
  reloadRecord,
  saveAttendanceBatch,
  type AttendanceRecord,
  type AttendanceResource,
  type AttendanceDraft,
  type BatchMode,
} from './attendanceBatch';

const labels: Record<AttendanceResource, string> = {
  AttendancePolicies: 'attendance policies',
  Shifts: 'shifts',
  PublicHolidays: 'holidays',
};
const paths: Record<AttendanceResource, string> = {
  AttendancePolicies: '/api/v1/attendance-policies',
  Shifts: '/api/v1/shifts',
  PublicHolidays: '/api/v1/public-holidays',
};

export function AttendanceBulkActions({
  resource,
  records,
}: {
  resource: AttendanceResource;
  records: AttendanceRecord[];
}) {
  const { check } = usePermissions();
  const permission =
    resource === 'PublicHolidays'
      ? ('public_holidays.manage' as const)
      : ('attendance.manage' as const);
  const [open, setOpen] = useState(false);
  const [selected, setSelected] = useState<Set<string>>(new Set());
  const [mode, setMode] = useState<BatchMode | null>(null);
  const available = records.filter((record) => record.id && !record.deletedAt);
  const drafts = available
    .filter((record) => record.id && selected.has(record.id))
    .map(recordDraft);
  const close = () => {
    setOpen(false);
    setMode(null);
    setSelected(new Set());
  };
  return (
    <>
      <PageHeaderButton
        access={check(permission)}
        variant="outline"
        onClick={() => {
          setSelected(new Set());
          setMode(null);
          setOpen(true);
        }}
      >
        Bulk manage
      </PageHeaderButton>
      {open &&
        (mode ? (
          <AttendanceBatchEditor
            resource={resource}
            mode={mode}
            initial={mode === 'create' ? [newDraft()] : drafts}
            onClose={close}
          />
        ) : (
          <BatchEditorDialog
            title={`Bulk manage ${labels[resource]}`}
            description={
              resource === 'PublicHolidays'
                ? 'Select holidays to edit or delete, or create multiple holidays.'
                : 'Select records from the current view to delete.'
            }
            busy={false}
            dirty={false}
            onClose={close}
            actions={
              <>
                {resource === 'PublicHolidays' && canPerform(resource, 'POST') && (
                  <Button onClick={() => setMode('create')}>Create multiple</Button>
                )}
                {resource === 'PublicHolidays' && canPerform(resource, 'PATCH') && (
                  <Button disabled={!drafts.length} onClick={() => setMode('edit')}>
                    Edit {drafts.length || ''} selected
                  </Button>
                )}
                {canPerform(resource, 'DELETE') && (
                  <Button
                    variant="destructive"
                    disabled={!drafts.length}
                    onClick={() => setMode('delete')}
                  >
                    Delete {drafts.length || ''} selected
                  </Button>
                )}
              </>
            }
          >
            <label className="flex items-center gap-2 text-sm">
              <Checkbox
                checked={available.length > 0 && drafts.length === available.length}
                onCheckedChange={(checked) =>
                  setSelected(
                    checked
                      ? new Set(available.flatMap((record) => (record.id ? [record.id] : [])))
                      : new Set(),
                  )
                }
              />
              Select all in this view
            </label>
            {available.length === 0 && (
              <p className="text-sm text-muted-foreground">No active records in this view.</p>
            )}
            {available.map((record) => (
              <label
                key={record.id}
                className="flex items-center gap-3 rounded-xl border p-3 text-sm"
              >
                <Checkbox
                  checked={Boolean(record.id && selected.has(record.id))}
                  onCheckedChange={(checked) =>
                    setSelected((current) => {
                      const next = new Set(current);
                      if (record.id) {
                        if (checked) next.add(record.id);
                        else next.delete(record.id);
                      }
                      return next;
                    })
                  }
                />
                <span>
                  {recordDraft(record).name}
                  {'date' in record && record.date ? ` · ${record.date}` : ''}
                  <span className="ml-2 text-muted-foreground">
                    {record.branchName || 'Organization-wide'}
                  </span>
                </span>
              </label>
            ))}
          </BatchEditorDialog>
        ))}
    </>
  );
}

function AttendanceBatchEditor({
  resource,
  mode,
  initial,
  onClose,
}: {
  resource: AttendanceResource;
  mode: BatchMode;
  initial: AttendanceDraft[];
  onClose: () => void;
}) {
  const client = useQueryClient();
  const { check } = usePermissions();
  const permission =
    resource === 'PublicHolidays'
      ? ('public_holidays.manage' as const)
      : ('attendance.manage' as const);
  const editor = useHrBatchEditor(initial);
  const [review, setReview] = useState(false);
  const [reloading, setReloading] = useState(false);
  const constraints = getBatchConstraints(resource);
  const limit =
    constraints?.[mode === 'create' ? 'MaxCreate' : mode === 'edit' ? 'MaxUpdate' : 'MaxDelete'];
  const busy = editor.busy || reloading;
  const conflict = Object.values(editor.failures).some((failure) => failure.status === 412);
  const authorized = editor.rows.every(
    (row) => check(permission, { branchId: row.branchId, global: !row.branchId }).allowed,
  );
  const valid =
    authorized &&
    Boolean(limit && editor.rows.length && editor.rows.length <= limit && !conflict) &&
    editor.rows.every(
      (row) =>
        (mode === 'create' || (row.id && row.concurrencyToken)) &&
        (mode === 'delete' || Boolean(row.name.trim() && row.date && row.type)),
    );
  const save = () =>
    editor.submit(
      (rows) => {
        if (
          rows.some(
            (row) => !check(permission, { branchId: row.branchId, global: !row.branchId }).allowed,
          )
        )
          throw new Error('Some records are outside your editing access.');
        return saveAttendanceBatch(resource, mode, rows);
      },
      async () => {
        await client.invalidateQueries({
          predicate: ({ queryKey }) =>
            queryKey.some(
              (key) =>
                typeof key === 'string' &&
                (key.startsWith(paths[resource]) || key.startsWith('/api/v1/attendance')),
            ),
        });
      },
    );
  const reload = async (row: AttendanceDraft) => {
    if (!row.id) return;
    setReloading(true);
    try {
      const latest = recordDraft(await reloadRecord(resource, row.id));
      editor.setRows((current) =>
        current.map((item) => (item.key === row.key ? { ...latest, key: row.key } : item)),
      );
      editor.setFailures((current) => {
        const next = { ...current };
        delete next[row.key];
        return next;
      });
    } catch (error) {
      editor.setError(getErrorMessage(error));
    } finally {
      setReloading(false);
    }
  };
  return (
    <BatchEditorDialog
      title={`${mode === 'create' ? 'Create' : mode === 'edit' ? 'Edit' : 'Delete'} ${labels[resource]}`}
      description={`Review each record before saving.`}
      busy={busy}
      dirty={editor.dirty}
      onClose={onClose}
      actions={
        <Button
          type="submit"
          form="attendance-batch-form"
          variant={mode === 'delete' ? 'destructive' : 'default'}
          disabled={busy || !valid}
        >
          {busy ? 'Saving…' : `Review ${editor.rows.length} records`}
        </Button>
      }
    >
      {editor.error && (
        <p role="alert" className="text-sm text-destructive">
          {editor.error}
        </p>
      )}
      <BatchResults result={editor.result} />
      {conflict && (
        <p role="alert" className="text-sm text-destructive">
          Some records changed. Reload them and review their latest values before saving.
        </p>
      )}
      {!limit && (
        <p role="alert" className="text-sm text-destructive">
          Bulk actions are unavailable for this operation.
        </p>
      )}
      <form
        id="attendance-batch-form"
        className="space-y-4"
        onSubmit={(event) => {
          event.preventDefault();
          if (valid && !busy) setReview(true);
        }}
      >
        <fieldset disabled={busy} className="space-y-4">
          {editor.rows.map((row, index) => (
            <section key={row.key} className="space-y-4 rounded-xl border p-4">
              <div className="flex items-center justify-between gap-2">
                <h3 className="text-sm font-medium">
                  {index + 1}. {row.name || 'New record'}
                </h3>
                <Button
                  type="button"
                  size="sm"
                  variant="ghost"
                  onClick={() => {
                    editor.setRows((current) => current.filter((item) => item.key !== row.key));
                    editor.setFailures((current) => {
                      const next = { ...current };
                      delete next[row.key];
                      return next;
                    });
                    editor.setDirty(true);
                  }}
                >
                  Remove
                </Button>
              </div>
              {mode !== 'delete' && (
                <AttendanceBatchFields
                  row={row}
                  onChange={(patch) => editor.update(row.key, patch)}
                />
              )}
              {mode === 'delete' && (
                <p className="text-sm text-muted-foreground">
                  {row.branchName || 'Organization-wide'}
                  {row.date ? ` · ${row.date}` : ''}
                </p>
              )}
              {mode !== 'create' && !row.concurrencyToken && (
                <p role="alert" className="text-sm text-destructive">
                  Reload this record before saving.
                </p>
              )}
              {editor.failures[row.key] && (
                <p role="alert" className="text-sm text-destructive">
                  {editor.failures[row.key].message}
                </p>
              )}
              {mode !== 'create' && (
                <Button type="button" variant="outline" size="sm" onClick={() => void reload(row)}>
                  Reload latest values
                </Button>
              )}
            </section>
          ))}
          {mode === 'create' && (
            <Button
              type="button"
              variant="outline"
              disabled={!limit || editor.rows.length >= limit}
              onClick={() => {
                editor.setRows((current) => [...current, newDraft()]);
                editor.setDirty(true);
              }}
            >
              Add record
            </Button>
          )}
        </fieldset>
      </form>
      <ConfirmDialog
        open={review}
        onOpenChange={setReview}
        title={`${mode === 'delete' ? 'Delete' : 'Save'} ${editor.rows.length} records?`}
        description={
          mode === 'delete'
            ? 'The listed records will be deleted.'
            : 'The displayed values will be saved for each listed record.'
        }
        confirmLabel={mode === 'delete' ? 'Delete records' : 'Save records'}
        variant={mode === 'delete' ? 'destructive' : 'default'}
        onConfirm={save}
      />
    </BatchEditorDialog>
  );
}
