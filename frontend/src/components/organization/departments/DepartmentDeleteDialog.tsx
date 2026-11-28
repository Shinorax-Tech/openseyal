import { ConfirmDialog } from '@/components/common/ConfirmDialog';

interface DepartmentDeleteDialogProps {
  open: boolean;
  departmentName?: string;
  onOpenChange: (open: boolean) => void;
  onConfirm: () => Promise<void>;
}

export function DepartmentDeleteDialog({
  open,
  departmentName,
  onOpenChange,
  onConfirm,
}: DepartmentDeleteDialogProps) {
  return (
    <ConfirmDialog
      open={open}
      onOpenChange={onOpenChange}
      title="Delete Department"
      description={
        <>
          Are you sure you want to delete <strong>{departmentName}</strong>? This action may be
          blocked while employees or designations are assigned.
        </>
      }
      confirmLabel="Delete Department"
      onConfirm={onConfirm}
    />
  );
}
