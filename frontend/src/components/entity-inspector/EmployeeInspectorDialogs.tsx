import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { DatePicker } from '@/components/common/DatePicker';
import {
  DialogBody,
  Dialog,
  DialogContent,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select';
import type { SeyalDomainEnumsSeparationType } from '@/api/models/seyalDomainEnumsSeparationType';
import { getEnumLabel } from '@/schema';

export function EmployeeStatusBadge({ status }: { status?: string }) {
  const raw = status || 'Active';
  const label = getEnumLabel('Employees', 'status', raw);
  switch (raw.toLowerCase()) {
    case 'active':
      return (
        <Badge
          variant="outline"
          className="gap-1.5 border-success/20 bg-success-soft px-2.5 py-0.5 text-xs font-semibold text-success"
        >
          <span className="h-1.5 w-1.5 rounded-full bg-success" />
          <span>{label}</span>
        </Badge>
      );
    case 'separated':
      return (
        <Badge variant="destructive" className="gap-1.5 px-2.5 py-0.5 text-xs font-semibold">
          <span className="h-1.5 w-1.5 rounded-full bg-destructive-foreground" />
          <span>{label}</span>
        </Badge>
      );
    case 'inactive':
    default:
      return (
        <Badge
          variant="secondary"
          className="gap-1.5 px-2.5 py-0.5 text-xs font-semibold text-muted-foreground"
        >
          <span className="h-1.5 w-1.5 rounded-full bg-muted-foreground" />
          <span>{label}</span>
        </Badge>
      );
  }
}

interface TerminateEmployeeDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  fullName: string;
  separationType: SeyalDomainEnumsSeparationType;
  onSeparationTypeChange: (value: SeyalDomainEnumsSeparationType) => void;
  separationTypes: Array<{ value: string; label: string }>;
  lastWorkingDay: string | null;
  onLastWorkingDayChange: (value: string | null) => void;
  separationReason: string;
  onSeparationReasonChange: (value: string) => void;
  pending: boolean;
  onSubmit: () => void;
}

export function TerminateEmployeeDialog(props: TerminateEmployeeDialogProps) {
  const {
    open,
    onOpenChange,
    fullName,
    separationType,
    onSeparationTypeChange,
    separationTypes,
    lastWorkingDay,
    onLastWorkingDayChange,
    separationReason,
    onSeparationReasonChange,
    pending,
    onSubmit,
  } = props;
  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty: Boolean(separationReason.trim() || lastWorkingDay) || separationType !== 'Termination',
    disabled: pending,
    onClose: () => onOpenChange(false),
    active: open,
  });
  return (
    <Dialog open={open} onOpenChange={handleOpenChange}>
      <DialogContent layout="one-column">
        <DialogHeader>
          <DialogTitle>Terminate {fullName}</DialogTitle>
        </DialogHeader>
        <DialogBody>
          <p className="text-sm text-muted-foreground">
            This will end the employee’s active employment and create a separation record.
          </p>
          <div className="space-y-4">
            <div className="space-y-2">
              <Label htmlFor="termination-type">Separation type</Label>
              <Select
                value={separationType}
                onValueChange={(value) =>
                  value && onSeparationTypeChange(value as SeyalDomainEnumsSeparationType)
                }
              >
                <SelectTrigger id="termination-type">
                  <SelectValue placeholder="Select separation type">
                    {separationTypes.find((option) => option.value === separationType)?.label}
                  </SelectValue>
                </SelectTrigger>
                <SelectContent>
                  {separationTypes.map((option) => (
                    <SelectItem key={option.value} value={option.value}>
                      {option.label}
                    </SelectItem>
                  ))}
                </SelectContent>
              </Select>
            </div>
            <div className="space-y-2">
              <Label>Last working day</Label>
              <DatePicker
                value={lastWorkingDay}
                onChange={onLastWorkingDayChange}
                clearable={false}
              />
            </div>
            <div className="space-y-2">
              <Label htmlFor="termination-reason">Reason (optional)</Label>
              <Input
                id="termination-reason"
                value={separationReason}
                maxLength={1024}
                onChange={(event) => onSeparationReasonChange(event.target.value)}
              />
            </div>
          </div>
        </DialogBody>
        <DialogFooter>
          <Button variant="outline" onClick={requestClose} disabled={pending}>
            Cancel
          </Button>
          <Button variant="destructive" onClick={onSubmit} disabled={!lastWorkingDay || pending}>
            {pending ? 'Terminating…' : 'Terminate employee'}
          </Button>
        </DialogFooter>
        {discardDialog}
      </DialogContent>
    </Dialog>
  );
}
