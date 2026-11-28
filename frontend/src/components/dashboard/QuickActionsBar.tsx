import { PageHeaderButton } from '@/components/common/PageHeaderButton';
import { usePermissions } from '@/hooks/usePermissions';
import React from 'react';
import { Clock, UserPlus, CalendarHeart, Building2 } from '@/components/ui/icons';

interface QuickActionsBarProps {
  clockedIn: boolean;
  clockActionPending?: boolean;
  onClockToggle: () => void;
  onInviteMember: () => void;
  onApplyLeave: () => void;
  onManageDepts: () => void;
}

export const QuickActionsBar: React.FC<QuickActionsBarProps> = ({
  clockedIn,
  clockActionPending = false,
  onClockToggle,
  onInviteMember,
  onApplyLeave,
  onManageDepts,
}) => {
  const { check, screen } = usePermissions();
  return (
    <>
      {/* Clock In / Out Toggle Button */}
      <PageHeaderButton
        type="button"
        access={{ ...screen('/attendance/me'), mutation: true }}
        onClick={onClockToggle}
        disabled={clockActionPending}
      >
        <Clock />
        <span>{clockedIn ? 'Clock Out' : 'Clock In Now'}</span>
      </PageHeaderButton>

      {/* Invite Member */}
      <PageHeaderButton
        type="button"
        variant="outline"
        access={check('employees.manage')}
        onClick={onInviteMember}
      >
        <UserPlus />
        <span>Invite Team</span>
      </PageHeaderButton>

      {/* Apply Leave */}
      <PageHeaderButton
        type="button"
        variant="outline"
        access={{ ...screen('/leaves/my-leaves'), mutation: true }}
        onClick={onApplyLeave}
      >
        <CalendarHeart />
        <span>Request Leave</span>
      </PageHeaderButton>

      {/* Manage Organization */}
      <PageHeaderButton
        type="button"
        variant="outline"
        access={screen('/organization/departments')}
        onClick={onManageDepts}
      >
        <Building2 />
        <span>Departments</span>
      </PageHeaderButton>
    </>
  );
};
