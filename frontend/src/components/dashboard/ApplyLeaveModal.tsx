import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { refreshLeave } from '@/lib/leaveQueries';
import { invalidateApprovalQueries } from '@/lib/approvalQueries';
import React, { useEffect, useState } from 'react';
import { CalendarOff } from '@/components/ui/icons';
import { useQueryClient } from '@tanstack/react-query';
import {
  DialogGrid,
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
import { DatePicker } from '@/components/common/DatePicker';
import { Textarea } from '@/components/ui/textarea';
import {
  Select,
  SelectTrigger,
  SelectValue,
  SelectContent,
  SelectItem,
} from '@/components/ui/select';
import { Alert, AlertDescription } from '@/components/ui/alert';
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table';
import { getFieldOptions } from '@/schema';
import { toast } from '@/components/ui/toast';
import { getErrorMessage } from '@/lib/errorUtils';
import {
  useSeyalFeaturesLeaveManagementRequestsCalculateLeaveCostEndpoint,
  useSeyalFeaturesLeaveManagementRequestsCreateMyRequestEndpoint,
} from '@/api/endpoints/leave-management/leave-management';
import { SeyalDomainEnumsLeaveType } from '@/api/models';
import { SeyalDomainEnumsFilePurpose } from '@/api/models';
import { useDebounce } from '@/hooks/useDebounce';
import { useSeyalFeaturesLeaveManagementBalancesGetMyBalancesEndpoint } from '@/api/endpoints/leave-management/leave-management';
import { useSeyalFeaturesFilesAttachmentsUploadFileEndpoint } from '@/api/endpoints/file-management/file-management';
import { ApprovalPreviewPanel } from '@/components/approvals/ApprovalPreviewPanel';
import { SeyalDomainEntitiesApprovalsApprovalRequestType as ApprovalRequestType } from '@/api/models';
import { useSeyalFeaturesIdentityProfileGetMeEndpoint } from '@/api/endpoints/identity-access/identity-access';

export interface ApplyLeaveModalProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
}

const leaveTypes = Object.values(SeyalDomainEnumsLeaveType);
const isLeaveType = (value: string): value is SeyalDomainEnumsLeaveType =>
  leaveTypes.some((leaveType) => leaveType === value);

export const ApplyLeaveModal: React.FC<ApplyLeaveModalProps> = ({ open, onOpenChange }) => {
  const queryClient = useQueryClient();
  const { data: profile } = useSeyalFeaturesIdentityProfileGetMeEndpoint();
  const joinedAt = profile?.joinedAt || undefined;
  const leaveTypeOptions = getFieldOptions('LeaveRequests', 'type');
  const [type, setType] = useState<SeyalDomainEnumsLeaveType | ''>('');
  const [startDate, setStartDate] = useState('');
  const [endDate, setEndDate] = useState('');
  const [reason, setReason] = useState('');
  const [isHalfDay, setIsHalfDay] = useState(false);
  const [proofFile, setProofFile] = useState<File | null>(null);
  const createRequest = useSeyalFeaturesLeaveManagementRequestsCreateMyRequestEndpoint();
  const uploadFile = useSeyalFeaturesFilesAttachmentsUploadFileEndpoint();
  const balancesQuery = useSeyalFeaturesLeaveManagementBalancesGetMyBalancesEndpoint();
  const [proofError, setProofError] = useState<string | null>(null);
  const selectedType =
    type ||
    (leaveTypeOptions[0]?.value && isLeaveType(leaveTypeOptions[0].value)
      ? leaveTypeOptions[0].value
      : '');
  const debouncedStart = useDebounce(startDate, 300);
  const debouncedEnd = useDebounce(endDate, 300);
  const debouncedType = useDebounce(selectedType, 300);
  const debouncedHalfDay = useDebounce(isHalfDay, 300);

  const canCalculate = Boolean(
    startDate &&
    endDate &&
    endDate >= startDate &&
    selectedType &&
    (!joinedAt || startDate >= joinedAt),
  );
  const canFetchCalculation = Boolean(
    debouncedStart &&
    debouncedEnd &&
    debouncedEnd >= debouncedStart &&
    debouncedType &&
    (!joinedAt || debouncedStart >= joinedAt),
  );
  const calculation = useSeyalFeaturesLeaveManagementRequestsCalculateLeaveCostEndpoint(
    {
      startDate: debouncedStart,
      endDate: debouncedEnd,
      type: debouncedType || SeyalDomainEnumsLeaveType.Earned,
      isHalfDay: debouncedHalfDay,
    },
    { query: { enabled: canFetchCalculation } },
  );

  useEffect(() => {
    if (!open) return;
    setType('');
    setStartDate('');
    setEndDate('');
    setReason('');
    setIsHalfDay(false);
    setProofFile(null);
    setProofError(null);
  }, [open]);

  useEffect(() => {
    if (startDate && endDate && startDate !== endDate && isHalfDay) setIsHalfDay(false);
  }, [startDate, endDate, isHalfDay]);

  const handleSubmit = async (event: React.FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    if (!selectedType || !canCalculate || !calculation.data || !reason.trim()) return;

    try {
      let proofId: string | undefined;
      if (proofFile) {
        setProofError(null);
        try {
          const uploaded = await uploadFile.mutateAsync({
            data: {
              file: proofFile,
              purpose: SeyalDomainEnumsFilePurpose.LeaveProof,
              employeeId: null,
            },
          });
          if (!uploaded.id) throw new Error('Upload response did not include a file ID.');
          proofId = uploaded.id;
        } catch (error: unknown) {
          setProofError(getErrorMessage(error, 'Could not upload the proof file.'));
          return;
        }
      }
      await createRequest.mutateAsync({
        data: {
          startDate,
          endDate,
          type: selectedType,
          reason: reason.trim(),
          isHalfDay,
          proofId,
        },
      });
      await Promise.all([invalidateApprovalQueries(queryClient), refreshLeave(queryClient)]);
      toast.add({
        title: 'Request submitted',
        description: 'Your leave request was sent.',
        type: 'success',
      });
      onOpenChange(false);
    } catch (error: unknown) {
      toast.add({
        title: 'Could not submit request',
        description: getErrorMessage(error, 'Please try again.'),
        type: 'error',
      });
    }
  };

  const selectedTypeLabel = leaveTypeOptions.find((option) => option.value === selectedType)?.label;
  const costReady =
    canCalculate &&
    startDate === debouncedStart &&
    endDate === debouncedEnd &&
    selectedType === debouncedType &&
    isHalfDay === debouncedHalfDay;
  const selectedBalance = balancesQuery.data?.find((item) => item.leaveType === selectedType);
  const availableBalance = selectedBalance?.availableBalance ?? 0;
  const insufficientBalance =
    selectedType !== SeyalDomainEnumsLeaveType.Unpaid &&
    (calculation.data?.totalDeductibleDays ?? 0) > availableBalance;

  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty: Boolean(type || startDate || endDate || reason.trim() || isHalfDay || proofFile),
    disabled: createRequest.isPending || uploadFile.isPending,
    onClose: () => onOpenChange(false),
    active: open,
  });
  return (
    <Dialog open={open} onOpenChange={handleOpenChange}>
      <DialogContent layout="two-column">
        <DialogHeader>
          <div className="flex items-center gap-2">
            <CalendarOff className="size-5 text-primary" />
            <DialogTitle className="font-serif text-base font-bold text-foreground">
              Apply for leave
            </DialogTitle>
          </div>
        </DialogHeader>

        <form onSubmit={handleSubmit} className="dialog-form pt-2">
          <DialogBody>
            <div className="space-y-1.5">
              <Label htmlFor="leave-category" className="text-xs font-semibold text-foreground">
                Leave Category
              </Label>
              <Select
                value={selectedType}
                onValueChange={(value) => {
                  if (value && isLeaveType(value)) setType(value);
                }}
              >
                <SelectTrigger id="leave-category" className="w-full">
                  <SelectValue placeholder="Select leave category">{selectedTypeLabel}</SelectValue>
                </SelectTrigger>
                <SelectContent>
                  {leaveTypeOptions.map((option) => (
                    <SelectItem key={option.value} value={option.value}>
                      {option.label}
                    </SelectItem>
                  ))}
                </SelectContent>
              </Select>
              {selectedBalance ? (
                <p className="text-xs text-muted-foreground">
                  {availableBalance} days available · {selectedBalance.pendingDays ?? 0} pending ·{' '}
                  {selectedBalance.accruedBalance ?? 0} accrued
                </p>
              ) : null}
            </div>

            <DialogGrid columns={2} className="gap-3">
              <div className="space-y-1.5">
                <Label htmlFor="leave-start-date" className="text-xs font-semibold text-foreground">
                  Start Date
                </Label>
                <DatePicker
                  id="leave-start-date"
                  value={startDate}
                  minDate={joinedAt}
                  onChange={(value) => setStartDate(value || '')}
                  clearable={false}
                  className="h-9 rounded-xl bg-card text-xs text-foreground"
                />
              </div>
              <div className="space-y-1.5">
                <Label htmlFor="leave-end-date" className="text-xs font-semibold text-foreground">
                  End Date
                </Label>
                <DatePicker
                  id="leave-end-date"
                  value={endDate}
                  minDate={startDate && (!joinedAt || startDate >= joinedAt) ? startDate : joinedAt}
                  onChange={(value) => setEndDate(value || '')}
                  clearable={false}
                  className="h-9 rounded-xl bg-card text-xs text-foreground"
                />
              </div>
            </DialogGrid>

            {joinedAt && startDate && startDate < joinedAt && (
              <p role="alert" className="text-xs text-destructive">
                Leave must start on or after your joining date ({joinedAt}).
              </p>
            )}
            <label className="flex items-center gap-2 text-xs">
              <input
                type="checkbox"
                checked={isHalfDay}
                disabled={!startDate || startDate !== endDate}
                onChange={(event) => setIsHalfDay(event.target.checked)}
              />
              Half day
            </label>

            <ApprovalPreviewPanel
              requestType={ApprovalRequestType.Leave}
              startDate={startDate}
              endDate={endDate}
              isHalfDay={isHalfDay}
              enabled={open && canCalculate}
            />

            <div className="space-y-1.5">
              <Label htmlFor="leave-reason" className="text-xs font-semibold text-foreground">
                Reason
              </Label>
              <Textarea
                id="leave-reason"
                value={reason}
                onChange={(event) => setReason(event.target.value)}
                maxLength={1024}
                rows={3}
                required
              />
            </div>

            <div className="space-y-1.5">
              <Label htmlFor="leave-proof" className="text-xs font-semibold">
                Proof attachment (optional)
              </Label>
              <Input
                id="leave-proof"
                type="file"
                onChange={(event) => setProofFile(event.target.files?.[0] ?? null)}
              />
              {proofError ? <p className="text-xs text-destructive">{proofError}</p> : null}
            </div>

            {canCalculate && calculation.data && costReady && (
              <Alert>
                <AlertDescription className="space-y-2">
                  <div className="font-medium text-foreground">
                    Total leave cost: {calculation.data.totalDeductibleDays ?? 0} days
                  </div>
                  {!!calculation.data.days?.length && (
                    <div className="max-h-48 overflow-y-auto">
                      <Table aria-label="Leave cost breakdown" className="text-xs">
                        <TableHeader>
                          <TableRow>
                            <TableHead scope="col">Date</TableHead>
                            <TableHead scope="col">Reason</TableHead>
                            <TableHead scope="col" className="text-right">
                              Days
                            </TableHead>
                          </TableRow>
                        </TableHeader>
                        <TableBody>
                          {calculation.data.days.map((day, index) => (
                            <TableRow key={day.date ?? index}>
                              <TableCell>{day.date ?? '-'}</TableCell>
                              <TableCell className="whitespace-normal">
                                {day.reason ?? '-'}
                              </TableCell>
                              <TableCell className="text-right tabular-nums">
                                {day.cost ?? '-'}
                              </TableCell>
                            </TableRow>
                          ))}
                        </TableBody>
                      </Table>
                    </div>
                  )}
                </AlertDescription>
              </Alert>
            )}
            {costReady && calculation.data && insufficientBalance ? (
              <Alert variant="destructive">
                <AlertDescription>
                  Insufficient balance (Available: {availableBalance}, Needed:{' '}
                  {calculation.data.totalDeductibleDays ?? 0}).
                </AlertDescription>
              </Alert>
            ) : null}
            {canCalculate && calculation.isError && (
              <Alert variant="destructive">
                <AlertDescription>Could not calculate leave days for these dates.</AlertDescription>
              </Alert>
            )}
          </DialogBody>

          <DialogFooter className="flex justify-end gap-2.5 pt-2">
            <Button
              type="button"
              variant="outline"
              size="sm"
              onClick={requestClose}
              className="cursor-pointer rounded-xl text-xs font-semibold"
            >
              Cancel
            </Button>
            <Button
              type="submit"
              size="sm"
              disabled={
                !canCalculate ||
                !calculation.data ||
                !costReady ||
                (calculation.data.totalDeductibleDays ?? 0) <= 0 ||
                insufficientBalance ||
                !reason.trim() ||
                createRequest.isPending ||
                uploadFile.isPending
              }
              className="cursor-pointer rounded-xl text-xs font-semibold"
            >
              {createRequest.isPending || uploadFile.isPending ? 'Submitting…' : 'Submit Request'}
            </Button>
          </DialogFooter>
        </form>
        {discardDialog}
      </DialogContent>
    </Dialog>
  );
};
