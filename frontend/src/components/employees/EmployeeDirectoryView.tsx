import React from 'react';
import { Routes, Route } from 'react-router-dom';
import { EmployeeDirectoryLayout, EmployeeDirectoryLayoutProps } from './EmployeeDirectoryLayout';
import { EmployeeRosterTab } from './EmployeeRosterTab';
import { EmployeeInvitationsTab } from './EmployeeInvitationsTab';
import { EmployeeSeparationsTab } from './EmployeeSeparationsTab';

export { EmployeeDirectoryLayout } from './EmployeeDirectoryLayout';
export { EmployeeRosterTab } from './EmployeeRosterTab';

export interface EmployeeDirectoryViewProps extends EmployeeDirectoryLayoutProps {}

export const EmployeeDirectoryView: React.FC<EmployeeDirectoryViewProps> = (props) => {
  return (
    <Routes>
      <Route path="/" element={<EmployeeDirectoryLayout {...props} />}>
        <Route index element={<EmployeeRosterTab onOpenInviteModal={props.onOpenInviteModal} />} />
        <Route
          path="invitations"
          element={<EmployeeInvitationsTab onOpenInviteModal={props.onOpenInviteModal} />}
        />
        <Route path="separations" element={<EmployeeSeparationsTab />} />
      </Route>
      <Route path="/employees" element={<EmployeeDirectoryLayout {...props} />}>
        <Route index element={<EmployeeRosterTab onOpenInviteModal={props.onOpenInviteModal} />} />
        <Route
          path="invitations"
          element={<EmployeeInvitationsTab onOpenInviteModal={props.onOpenInviteModal} />}
        />
        <Route path="separations" element={<EmployeeSeparationsTab />} />
      </Route>
    </Routes>
  );
};

export default EmployeeDirectoryView;
