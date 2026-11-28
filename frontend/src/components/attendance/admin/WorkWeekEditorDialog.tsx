import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import { usePermissions } from '@/hooks/usePermissions';
import { PermissionButton } from '@/components/auth/PermissionButton';
import { useState, type SubmitEvent } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import {
  useSeyalFeaturesAttendanceWorkWeekProfilesCreateWorkWeekProfileEndpoint,
  useSeyalFeaturesAttendanceWorkWeekProfilesUpdateWorkWeekProfileEndpoint,
} from '@/api/endpoints/attendance-shifts/attendance-shifts';
import type { SeyalFeaturesAttendanceWorkWeekProfilesWorkWeekProfileResponse as Profile } from '@/api/models';
import { setConcurrencyToken } from '@/api/axios-client';

import { getErrorMessage } from '@/lib/errorUtils';
import { getDefaultWorkWeekMatrix, getWorkWeekDays, getWorkWeekMatrix } from '@/lib/workWeek';
import { SearchSelect } from '@/components/common/SearchSelect';
import { WorkWeekOccurrenceMatrix } from '@/components/attendance/admin/WorkWeekOccurrenceMatrix';
import {
  DialogBody,
  Dialog,
  DialogContent,
  DialogHeader,
  DialogTitle,
  DialogFooter,
} from '@/components/ui/dialog';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { toast } from '@/components/ui/toast';

const { loadBranchOptions } = createLookupLoaders(LookupContext.AttendancePolicyTarget);

export function WorkWeekEditorDialog({
  profile,
  onClose,
}: {
  profile?: Profile;
  onClose: () => void;
}) {
  const client = useQueryClient();
  const { check } = usePermissions();
  const createMutation = useSeyalFeaturesAttendanceWorkWeekProfilesCreateWorkWeekProfileEndpoint();
  const updateMutation = useSeyalFeaturesAttendanceWorkWeekProfilesUpdateWorkWeekProfileEndpoint();
  const saving = createMutation.isPending || updateMutation.isPending;
  const [initialName] = useState(profile?.name ?? '');
  const [name, setName] = useState(initialName);
  const [initialDescription] = useState(profile?.description ?? '');
  const [description, setDescription] = useState(initialDescription);
  const [initialBranchId] = useState(profile?.branchId ?? null);
  const [branchId, setBranchId] = useState(initialBranchId);
  const [initialMatrix] = useState(() =>
    profile ? getWorkWeekMatrix(profile) : getDefaultWorkWeekMatrix(),
  );
  const [matrix, setMatrix] = useState(initialMatrix);
  const [error, setError] = useState<string | null>(null);
  const save = async (event: SubmitEvent<HTMLFormElement>) => {
    event.preventDefault();
    if (
      (profile &&
        !check('attendance.manage', { branchId: profile.branchId, global: !profile.branchId })
          .allowed) ||
      !check('attendance.manage', { branchId, global: !branchId }).allowed
    )
      return;
    if (saving || (profile && !profile.id) || !name.trim()) return;
    setError(null);
    try {
      const data = {
        name: name.trim(),
        description: description.trim() || null,
        branchId,
        ...matrix,
      };
      if (profile?.id) {
        setConcurrencyToken(profile.id, profile.concurrencyToken);
        await updateMutation.mutateAsync({ id: profile.id, data });
      } else {
        await createMutation.mutateAsync({ data });
      }
      for (const path of [
        '/api/v1/work-week-profiles',
        ...(profile?.id ? [`/api/v1/work-week-profiles/${profile.id}`] : []),
        '/api/v1/branches',
        '/api/v1/employees',
      ])
        void client.invalidateQueries({ queryKey: [path] });
      toast.add({ title: `Work week profile ${profile ? 'updated' : 'created'}`, type: 'success' });
      onClose();
    } catch (error) {
      setError(getErrorMessage(error, 'Could not save work week profile.'));
    }
  };
  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty:
      name !== initialName ||
      description !== initialDescription ||
      branchId !== initialBranchId ||
      JSON.stringify(matrix) !== JSON.stringify(initialMatrix),
    disabled: saving,
    onClose: onClose,
  });
  return (
    <Dialog open onOpenChange={handleOpenChange}>
      <DialogContent layout="wide">
        <DialogHeader>
          <DialogTitle>
            {profile ? 'Edit work week profile' : 'Create Work Week Profile'}
          </DialogTitle>
        </DialogHeader>
        <form onSubmit={save} className="dialog-form">
          <DialogBody>
            {error && (
              <Alert variant="destructive">
                <AlertDescription>{error}</AlertDescription>
              </Alert>
            )}
            <div className="space-y-2">
              <Label htmlFor="inspector-workweek-name">Name</Label>
              <Input
                id="inspector-workweek-name"
                value={name}
                onChange={(event) => setName(event.target.value)}
                maxLength={256}
                required
              />
            </div>
            <div className="space-y-2">
              <Label htmlFor="inspector-workweek-description">Description</Label>
              <Input
                id="inspector-workweek-description"
                value={description}
                onChange={(event) => setDescription(event.target.value)}
                maxLength={1024}
              />
            </div>
            <div className="space-y-2">
              <Label>Branch</Label>
              <SearchSelect
                value={branchId}
                onValueChange={setBranchId}
                loadOptions={loadBranchOptions}
                defaultOption={{
                  value: null,
                  label: 'Organization-wide',
                  disabled: !check('attendance.manage', { global: true }).allowed,
                }}
                initialOption={
                  branchId === profile?.branchId && profile?.branchId
                    ? { value: profile?.branchId, label: profile.branchName || 'Selected branch' }
                    : null
                }
              />
            </div>
            <WorkWeekOccurrenceMatrix
              days={getWorkWeekDays()}
              matrix={matrix}
              onToggle={(day, occurrence) =>
                setMatrix((current) => {
                  const values = current[day] ?? [];
                  return {
                    ...current,
                    [day]: values.includes(occurrence)
                      ? values.filter((value) => value !== occurrence)
                      : [...values, occurrence].sort((a, b) => a - b),
                  };
                })
              }
            />
          </DialogBody>
          <DialogFooter>
            <Button type="button" variant="outline" onClick={requestClose} disabled={saving}>
              Cancel
            </Button>
            <PermissionButton
              permission="attendance.manage"
              target={{ branchId, global: !branchId }}
              type="submit"
              disabled={saving}
            >
              {saving ? 'Saving…' : profile ? 'Save changes' : 'Create profile'}
            </PermissionButton>
          </DialogFooter>
        </form>
        {discardDialog}
      </DialogContent>
    </Dialog>
  );
}
