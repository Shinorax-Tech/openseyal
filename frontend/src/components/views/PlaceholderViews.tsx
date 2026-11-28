import React from 'react';
import { useNavigate } from 'react-router-dom';
import { CalendarCheck2, Wallet } from '@/components/ui/icons';
import { ModulePlaceholderView } from '@/components/common/ModulePlaceholderView';

export const AttendanceView: React.FC = () => {
  const navigate = useNavigate();
  return (
    <ModulePlaceholderView
      title="Attendance & Shift Operations"
      subtitle="Track real-time check-ins, automated timesheet generation, work-week profiles, and shift rosters."
      icon={CalendarCheck2}
      milestoneText="Milestone 3: Workforce Ops"
      features={[
        'Real-time punch-in / punch-out geofenced session logs',
        'Flexible, Morning, and Night shift roster scheduling',
        'Weekly timesheet review, overtime calculation, and manager approvals',
        'Automated productivity & idle time tracking statistics',
      ]}
      onBackToDashboard={() => navigate('/dashboard')}
    />
  );
};

export const PayrollView: React.FC = () => {
  const navigate = useNavigate();
  return (
    <ModulePlaceholderView
      title="Payroll & Compensation Ledger"
      subtitle="Execute monthly pay runs, manage salary breakdown components, tax deductions, and automated payslips."
      icon={Wallet}
      milestoneText="Milestone 5: Payroll"
      features={[
        'Configurable salary structure templates (Basic, HRA, Special Allowance)',
        'Statutory PF, ESI, TDS tax deduction compliance calculations',
        'One-click monthly payroll run disbursement vault',
        'Automated digital payslip generation & employee tax declaration portal',
      ]}
      onBackToDashboard={() => navigate('/dashboard')}
    />
  );
};

export { WorkspaceSettingsView } from '@/components/settings/WorkspaceSettingsView';
