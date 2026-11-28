import React from 'react';
import { useNavigate } from 'react-router-dom';
import { Wallet } from '@/components/ui/icons';
import {
  Dialog,
  DialogContent,
  DialogHeader,
  DialogTitle,
  DialogFooter,
} from '@/components/ui/dialog';
import { Button } from '@/components/ui/button';

export interface ExpenseClaimModalProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
}

export const ExpenseClaimModal: React.FC<ExpenseClaimModalProps> = ({ open, onOpenChange }) => {
  const navigate = useNavigate();
  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent layout="one-column">
        <DialogHeader>
          <div className="flex items-center gap-2">
            <Wallet className="size-5 text-primary" />
            <DialogTitle className="font-serif text-base font-bold text-foreground">
              Submit Expense Claim
            </DialogTitle>
          </div>
        </DialogHeader>

        <DialogFooter className="flex justify-end gap-2.5 pt-4">
          <Button
            type="button"
            variant="outline"
            size="sm"
            onClick={() => onOpenChange(false)}
            className="cursor-pointer rounded-xl text-xs font-semibold"
          >
            Cancel
          </Button>
          <Button
            type="button"
            size="sm"
            onClick={() => {
              onOpenChange(false);
              navigate('/reimbursements');
            }}
            className="cursor-pointer rounded-xl text-xs font-semibold"
          >
            Open reimbursements
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
};
