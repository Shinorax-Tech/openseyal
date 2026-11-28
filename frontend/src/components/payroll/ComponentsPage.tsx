import { useState } from 'react';
import { PageHeader } from '@/components/common/PageHeader';
import { PageHeaderActionsProvider } from '@/components/common/PageHeaderActions';
import { EarningComponents } from './EarningComponents';
import { DeductionComponents } from './DeductionComponents';
import { BenefitComponents } from './BenefitComponents';
import { ReimbursementComponents } from './ReimbursementComponents';

const sections = {
  earnings: { title: 'Earning Components', component: EarningComponents },
  deductions: { title: 'Deduction Components', component: DeductionComponents },
  benefits: { title: 'Benefit Components', component: BenefitComponents },
  reimbursements: { title: 'Reimbursement Components', component: ReimbursementComponents },
} as const;

export function ComponentsPage({ section }: { section: keyof typeof sections }) {
  const [headerActions, setHeaderActions] = useState<HTMLDivElement | null>(null);
  const { title, component: Component } = sections[section];
  return (
    <PageHeaderActionsProvider value={headerActions}>
      <div className="flex flex-col gap-6">
        <PageHeader title={title} actions={<div ref={setHeaderActions} />} />
        <Component />
      </div>
    </PageHeaderActionsProvider>
  );
}
