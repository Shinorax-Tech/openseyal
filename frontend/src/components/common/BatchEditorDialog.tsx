import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { type ReactNode } from 'react';
import {
  DialogBody,
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { Button } from '@/components/ui/button';

export function BatchEditorDialog({
  title,
  description,
  busy,
  dirty,
  onClose,
  children,
  actions,
}: {
  title: string;
  description: string;
  busy: boolean;
  dirty: boolean;
  onClose: () => void;
  children: ReactNode;
  actions: ReactNode;
}) {
  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty: dirty,
    disabled: busy,
    onClose: onClose,
  });
  return (
    <Dialog open onOpenChange={handleOpenChange}>
      <DialogContent layout="wide">
        <DialogHeader className="shrink-0 border-b p-6 pr-14">
          <DialogTitle>{title}</DialogTitle>
          <DialogDescription>{description}</DialogDescription>
        </DialogHeader>
        <DialogBody className="space-y-4 p-6">{children}</DialogBody>
        <DialogFooter className="m-0 shrink-0 rounded-none p-4">
          <Button variant="outline" disabled={busy} onClick={requestClose}>
            Close
          </Button>
          {actions}
        </DialogFooter>
        {discardDialog}
      </DialogContent>
    </Dialog>
  );
}
