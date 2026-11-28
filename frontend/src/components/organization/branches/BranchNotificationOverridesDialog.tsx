import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { getErrorStatus } from '@/lib/errorUtils';
import { getErrorMessage } from '@/lib/errorUtils';
import { usePermissions } from '@/hooks/usePermissions';
import { PermissionButton } from '@/components/auth/PermissionButton';
import {
  Table,
  TableHeader,
  TableBody,
  TableRow,
  TableHead,
  TableCell,
} from '@/components/ui/table';
import React, { useState, useEffect, useMemo, useCallback } from 'react';
import { Bell, Loader2, Save, Check, AlertCircle } from '@/components/ui/icons';
import {
  DialogBody,
  Dialog,
  DialogContent,
  DialogHeader,
  DialogTitle,
  DialogFooter,
} from '@/components/ui/dialog';
import { Button } from '@/components/ui/button';
import { Checkbox } from '@/components/ui/checkbox';
import { Alert, AlertDescription } from '@/components/ui/alert';
import {
  useSeyalFeaturesCoreHRBranchesOverridesGetBranchOverridesEndpoint,
  useSeyalFeaturesCoreHRBranchesOverridesUpdateBranchOverridesEndpoint,
} from '@/api/endpoints/core-hr/core-hr';
import {
  SeyalDomainEnumsNotificationChannel,
  SeyalFeaturesCoreHREmployeesPreferencesChannelPreferenceDto,
  SeyalFeaturesCoreHRBranchesBranchResponse,
} from '@/api/models';
import { getFieldOptions } from '@/schema';

interface BranchNotificationOverridesDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  branch: SeyalFeaturesCoreHRBranchesBranchResponse | null;
}

type ChannelKey = SeyalDomainEnumsNotificationChannel;
type MatrixRow = Record<ChannelKey, boolean>;
const channelFields: Record<
  ChannelKey,
  keyof SeyalFeaturesCoreHREmployeesPreferencesChannelPreferenceDto
> = {
  Email: 'email',
  PushApi: 'pushApi',
  Sms: 'sms',
  WhatsApp: 'whatsApp',
  InApp: 'inApp',
};

export const BranchNotificationOverridesDialog: React.FC<
  BranchNotificationOverridesDialogProps
> = ({ open, onOpenChange, branch }) => {
  const branchId = branch?.id || '';
  const { check } = usePermissions();
  const access = check('branch_notifications.manage', { branchId });

  const {
    data: overridesData,
    isLoading,
    refetch,
  } = useSeyalFeaturesCoreHRBranchesOverridesGetBranchOverridesEndpoint(branchId, {
    query: {
      enabled: open && Boolean(branchId) && access.allowed,
    },
  });

  const token = overridesData?.concurrencyToken || branch?.concurrencyToken;
  const updateMutation = useSeyalFeaturesCoreHRBranchesOverridesUpdateBranchOverridesEndpoint({
    request: token ? { headers: { 'If-Match': token } } : undefined,
  });
  const events = useMemo(() => getFieldOptions('NotificationTemplates', 'eventType'), []);
  const channels = useMemo(
    () =>
      getFieldOptions('NotificationTemplates', 'channel').map((option) => ({
        ...option,
        value: option.value as ChannelKey,
      })),
    [],
  );
  const createDefaultRow = useCallback(
    (): MatrixRow =>
      Object.fromEntries(channels.map((channel) => [channel.value, true])) as MatrixRow,
    [channels],
  );

  const [initialMatrix, setInitialMatrix] = useState<Record<string, MatrixRow>>({});
  const [matrix, setMatrix] = useState<Record<string, MatrixRow>>({});
  const [error, setError] = useState<string | null>(null);
  const [success, setSuccess] = useState<string | null>(null);

  useEffect(() => {
    const overrides = overridesData?.overrides;
    if (overrides) {
      const initial: Record<string, MatrixRow> = {};
      events.forEach((event) => {
        const item = overrides[event.value];
        initial[event.value] = Object.fromEntries(
          channels.map((channel) => [channel.value, item?.[channelFields[channel.value]] ?? true]),
        ) as MatrixRow;
      });
      setInitialMatrix(initial);
      setMatrix(initial);
    } else {
      // Default enabled states
      const defaults: Record<string, MatrixRow> = {};
      events.forEach((event) => {
        defaults[event.value] = createDefaultRow();
      });
      setInitialMatrix(defaults);
      setMatrix(defaults);
    }
    setError(null);
    setSuccess(null);
  }, [channels, createDefaultRow, events, open, overridesData?.overrides]);

  const handleToggle = (eventKey: string, channel: ChannelKey) => {
    setMatrix((prev) => {
      const current = prev[eventKey] || createDefaultRow();
      return {
        ...prev,
        [eventKey]: {
          ...current,
          [channel]: !current[channel],
        },
      };
    });
  };

  const handleSave = async () => {
    if (!access.allowed) return;
    if (!branchId) return;

    setError(null);
    setSuccess(null);

    try {
      await updateMutation.mutateAsync({
        id: branchId,
        data: {
          overrides: Object.fromEntries(
            Object.entries(matrix).map(([event, row]) => [
              event,
              {
                email: row.Email,
                pushApi: row.PushApi,
                sms: row.Sms,
                whatsApp: row.WhatsApp,
                inApp: row.InApp,
              },
            ]),
          ),
        },
      });

      setSuccess('Notification suppression overrides updated successfully.');
      await refetch();
      setTimeout(() => setSuccess(null), 3500);
    } catch (err: unknown) {
      if (getErrorStatus(err) === 412) {
        setError('Conflict: Overrides were updated elsewhere. Refreshed with latest data.');
        await refetch();
      } else {
        setError(getErrorMessage(err, 'Failed to save notification overrides.'));
      }
    }
  };

  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty: JSON.stringify(matrix) !== JSON.stringify(initialMatrix),
    disabled: updateMutation.isPending,
    onClose: () => onOpenChange(false),
    active: open,
  });
  return (
    <Dialog open={open} onOpenChange={handleOpenChange}>
      <DialogContent layout="one-column">
        <DialogHeader className="shrink-0 border-b border-border bg-card p-6 pr-14">
          <div className="flex items-center gap-2.5 text-primary">
            <div className="flex h-8 w-8 items-center justify-center rounded-lg bg-primary/10">
              <Bell className="h-4 w-4" />
            </div>
            <div>
              <DialogTitle className="font-serif text-base font-bold text-foreground">
                Notification Overrides Matrix
              </DialogTitle>
            </div>
          </div>
        </DialogHeader>

        <DialogBody className="space-y-5 p-6">
          {error && (
            <Alert variant="destructive">
              <AlertCircle className="size-4" />
              <AlertDescription>{error}</AlertDescription>
            </Alert>
          )}

          {success && (
            <Alert className="border-success/20 bg-success-soft text-success">
              <Check className="size-4 text-success" />
              <AlertDescription>{success}</AlertDescription>
            </Alert>
          )}

          {isLoading ? (
            <div className="flex flex-col items-center justify-center gap-2 py-16 text-muted-foreground">
              <Loader2 className="h-6 w-6 animate-spin text-primary" />
              <p className="text-xs">Loading branch notification matrix...</p>
            </div>
          ) : (
            <div className="overflow-hidden rounded-xl border border-border shadow-xs">
              <Table className="w-full border-collapse text-left text-xs">
                <TableHeader>
                  <TableRow className="border-b border-border text-[11px] font-semibold tracking-wider text-muted-foreground uppercase">
                    <TableHead className="px-4 py-3 font-semibold">Event Name</TableHead>
                    {channels.map((ch) => (
                      <TableHead key={ch.value} className="px-3 py-3 text-center font-semibold">
                        {ch.label}
                      </TableHead>
                    ))}
                  </TableRow>
                </TableHeader>
                <TableBody className="divide-y divide-border">
                  {events.map((event) => {
                    const row = matrix[event.value] || createDefaultRow();
                    return (
                      <TableRow key={event.value} className="transition-colors hover:bg-muted/30">
                        <TableCell className="px-4 py-3">
                          <p className="text-xs font-semibold text-foreground">{event.label}</p>
                          <p className="text-[10px] leading-tight text-muted-foreground">
                            {event.description}
                          </p>
                        </TableCell>
                        {channels.map((ch) => (
                          <TableCell key={ch.value} className="px-3 py-3 text-center align-middle">
                            <div className="flex items-center justify-center">
                              <Checkbox
                                checked={row[ch.value]}
                                onCheckedChange={() => handleToggle(event.value, ch.value)}
                                aria-label={`${event.label} ${ch.label}`}
                                className="cursor-pointer"
                              />
                            </div>
                          </TableCell>
                        ))}
                      </TableRow>
                    );
                  })}
                </TableBody>
              </Table>
            </div>
          )}
        </DialogBody>

        <DialogFooter className="m-0 shrink-0 flex-row items-center justify-between rounded-none border-t border-border bg-card p-4 sm:justify-between">
          <Button
            type="button"
            variant="outline"
            size="sm"
            onClick={requestClose}
            className="cursor-pointer text-xs"
          >
            Close
          </Button>
          <PermissionButton
            permission="branch_notifications.manage"
            target={{ branchId }}
            type="button"
            size="sm"
            disabled={updateMutation.isPending || isLoading}
            onClick={handleSave}
            className="cursor-pointer gap-1.5 text-xs font-semibold shadow-xs"
          >
            {updateMutation.isPending ? (
              <>
                <Loader2 className="h-3.5 w-3.5 animate-spin" />
                <span>Saving Overrides...</span>
              </>
            ) : (
              <>
                <Save className="h-3.5 w-3.5" />
                <span>Save Overrides</span>
              </>
            )}
          </PermissionButton>
        </DialogFooter>
        {discardDialog}
      </DialogContent>
    </Dialog>
  );
};
