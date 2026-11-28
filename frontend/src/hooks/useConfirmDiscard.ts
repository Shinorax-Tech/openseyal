import { createElement, useEffect, useState } from 'react';
import { ConfirmDialog } from '@/components/common/ConfirmDialog';

interface UseConfirmDiscardOptions {
  isDirty: boolean;
  onClose: () => void;
  disabled?: boolean;
  active?: boolean;
}

export function useConfirmDiscard({
  isDirty,
  onClose,
  disabled = false,
  active = true,
}: UseConfirmDiscardOptions) {
  const [showConfirm, setShowConfirm] = useState(false);

  useEffect(() => {
    if (!active || !isDirty) {
      setShowConfirm(false);
      return;
    }
    const guard = (event: BeforeUnloadEvent) => {
      event.preventDefault();
      event.returnValue = '';
    };
    window.addEventListener('beforeunload', guard);
    return () => window.removeEventListener('beforeunload', guard);
  }, [active, isDirty]);

  const requestClose = () => {
    if (!active || disabled) return;
    if (isDirty) setShowConfirm(true);
    else onClose();
  };

  const discardDialog = createElement(ConfirmDialog, {
    open: active && isDirty && showConfirm,
    onOpenChange: setShowConfirm,
    title: 'Discard unsaved changes?',
    description: 'Your changes have not been saved.',
    confirmLabel: 'Discard changes',
    cancelLabel: 'Keep editing',
    confirmDisabled: disabled,
    onConfirm: () => {
      if (!active || disabled) return false;
      setShowConfirm(false);
      onClose();
    },
  });

  return {
    requestClose,
    handleOpenChange: (open: boolean) => {
      if (!open) requestClose();
    },
    discardDialog,
  };
}
