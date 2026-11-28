import { ConfirmDialog } from '@/components/common/ConfirmDialog';

interface DesignationDeleteDialogProps {
  open: boolean;
  designationTitle?: string;
  onOpenChange: (open: boolean) => void;
  onConfirm: () => Promise<void>;
}

export function DesignationDeleteDialog({
  open,
  designationTitle,
  onOpenChange,
  onConfirm,
}: DesignationDeleteDialogProps) {
  return (
    <ConfirmDialog
      open={open}
      onOpenChange={onOpenChange}
      title="Delete Designation"
      description={
        <>
          Are you sure you want to delete <strong>{designationTitle}</strong>? Employees or
          subordinate roles may prevent deletion.
        </>
      }
      confirmLabel="Delete Designation"
      onConfirm={onConfirm}
    />
  );
}
