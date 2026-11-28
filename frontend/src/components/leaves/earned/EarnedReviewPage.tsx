import { useTabState } from '@/hooks/useTabState';
import { useState } from 'react';
import { useSeyalFeaturesLeaveManagementLeavePoliciesListStatutoryLeaveReviewIssuesEndpoint as useIssues } from '@/api/endpoints/leave-policies/leave-policies';
import type {
  GridifyPagingOfSeyalFeaturesLeaveManagementLeavePoliciesStatutoryLeaveReviewIssueResponse as Issues,
  SeyalFeaturesLeaveManagementLeavePoliciesStatutoryLeaveReviewIssueResponse as Issue,
} from '@/api/models';
import { PageHeader } from '@/components/common/PageHeader';
import { PageHeaderButton } from '@/components/common/PageHeaderButton';
import { PageTabs } from '@/components/common/PageTabs';
import { FilterBar } from '@/components/common/filters/FilterBar';
import { usePermissions } from '@/hooks/usePermissions';
import { useGridifyUrlParams } from '@/hooks/useGridifyUrlParams';
import { AssessmentWorkspace } from './AssessmentWorkspace';
import { CheckField, enumLabel, readOptions, ScopeField } from './EarnedFields';
import { BranchName, EmployeeName } from './EarnedIdentity';
import { EarnedTable, listParams } from './EarnedTable';
import { StatutoryGrants } from './StatutoryGrants';
import { FormXX } from './FormXX';

export function EarnedReviewPage() {
  const url = useGridifyUrlParams();
  const { check, scopeFor } = usePermissions();
  const global = !!scopeFor('leaves.manage')?.isGlobal;
  const tab = useTabState({
    storageKey: 'earned-review',
    tabs: ['queue', ...(global ? ['grants'] : []), 'form-xx'],
    defaultTab: 'queue',
  });
  const [assessment, setAssessment] = useState<Issue | true | null>(() =>
    url.getParam('assessment') === 'true' ? true : null,
  );
  const tabs = [
    { value: 'queue', label: 'Review Queue' },
    ...(global ? [{ value: 'grants', label: 'Grants' }] : []),
    { value: 'form-xx', label: 'Form XX' },
  ];
  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title="Earned Leave Review"
        actions={
          tab === 'queue' &&
          check('leaves.manage').allowed && (
            <PageHeaderButton permission="leaves.manage" onClick={() => setAssessment(true)}>
              New assessment
            </PageHeaderButton>
          )
        }
      />
      <PageTabs
        value={tab}
        tabs={tabs}
        onValueChange={(value) =>
          url.setParams({
            tab: value,
            orderBy: null,
            branchId: null,
            source: null,
            lot: null,
          })
        }
      />
      {tab === 'queue' ? (
        <ReviewQueue onOpen={setAssessment} />
      ) : tab === 'grants' ? (
        <StatutoryGrants />
      ) : (
        <FormXX />
      )}
      {assessment && (
        <AssessmentWorkspace
          issue={assessment === true ? undefined : assessment}
          defaults={{
            employeeId: url.getParam('employeeId') ?? undefined,
            branchId: url.getParam('branchId') ?? undefined,
            through: url.getParam('through') ?? undefined,
            separation: url.getParam('separation') === 'true',
          }}
          close={() => {
            setAssessment(null);
            if (url.getParam('assessment'))
              url.setParams({ assessment: null, through: null, separation: null }, false);
          }}
        />
      )}
    </div>
  );
}

function ReviewQueue({ onOpen }: { onOpen: (issue: Issue) => void }) {
  const url = useGridifyUrlParams({ defaultOrderBy: 'through desc' });
  const employeeId = url.getParam('employeeId');
  const branchId = url.getParam('branchId');
  const includeResolved = url.getParam('includeResolved') === 'true';
  const query = useIssues<Issues, unknown>(
    { ...listParams(url, { employeeId, branchId }), includeResolved },
    readOptions,
  );
  return (
    <>
      <FilterBar
        actions={
          <CheckField
            label="Include resolved"
            checked={includeResolved}
            onChange={(checked) => url.setParam('includeResolved', checked ? 'true' : null)}
          />
        }
      >
        <ScopeField
          kind="employee"
          label="Employee"
          value={employeeId}
          empty="All employees"
          onChange={(value) => url.setParam('employeeId', value)}
        />
        <ScopeField
          kind="branch"
          label="Branch"
          value={branchId}
          empty="All branches"
          onChange={(value) => url.setParam('branchId', value)}
        />
      </FilterBar>
      <EarnedTable
        query={query}
        url={url}
        empty={
          includeResolved
            ? 'No review issues match these filters.'
            : 'No open review issues match these filters.'
        }
        onOpen={onOpen}
        columns={[
          { label: 'Employee', render: (row) => <EmployeeName id={row.employeeId} /> },
          { label: 'Branch', render: (row) => <BranchName id={row.branchId} /> },
          {
            label: 'Assessment period',
            field: 'assessmentYear',
            render: (row) => row.assessmentYear,
          },
          { label: 'Regime', field: 'regime', render: (row) => enumLabel(row.regime) },
          { label: 'Reviewed through', field: 'through', render: (row) => row.through },
          {
            label: 'Reason',
            render: (row) => <span className="block min-w-48 whitespace-normal">{row.reason}</span>,
          },
          { label: 'Status', render: (row) => (row.resolvedAt ? 'Resolved' : 'Open') },
        ]}
      />
    </>
  );
}
