import React from 'react';
import { OrganizationLayout, OrganizationLayoutProps } from './OrganizationLayout';

export { OrganizationLayout } from './OrganizationLayout';
export { BranchesTab } from './branches/BranchesTab';
export { DepartmentsTab } from './departments/DepartmentsTab';
export { DesignationsTab } from './designations/DesignationsTab';

export interface OrganizationViewProps extends OrganizationLayoutProps {}

export const OrganizationView: React.FC<OrganizationViewProps> = (props) => {
  return <OrganizationLayout {...props} />;
};

export default OrganizationView;
