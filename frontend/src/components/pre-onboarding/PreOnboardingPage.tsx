import { useEffect } from 'react';
import { useAppStore } from '@/store';
import { PageHeaderButton } from '@/components/common/PageHeaderButton';
import { loadTemplateBranches } from '@/components/settings/notification-templates/templateUtils';
import { useTabState } from '@/hooks/useTabState';
import { FilterSelect } from '@/components/common/filters/FilterSelect';
import { Spinner } from '@/components/ui/spinner';
import { Empty, EmptyDescription } from '@/components/ui/empty';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { useDebounce } from '@/hooks/useDebounce';
import { FilterSearch } from '@/components/common/filters/FilterSearch';
import { useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import * as api from './api';
import { PageHeader } from '@/components/common/PageHeader';
import { PageTabs } from '@/components/common/PageTabs';
import { FilterBar } from '@/components/common/filters/FilterBar';
import { GridifyPagination } from '@/components/common/GridifyPagination';
import { SortableTableHead } from '@/components/common/SortableTableHead';
import { SearchSelect } from '@/components/common/SearchSelect';
import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
const { loadBranchOptions } = createLookupLoaders(LookupContext.CandidateFilter);
import {
  Table,
  TableHeader,
  TableBody,
  TableRow,
  TableHead,
  TableCell,
} from '@/components/ui/table';
import { getFieldOptions, getSchema, getEnumLabel } from '@/schema';
import { createResourceQueryBuilder, ConditionalOperator } from '@/lib/gridify';
import { CandidateForm } from './CandidateForm';
import { CandidateDetailSheet } from './CandidateDetailSheet';
import { ConfigurationForm } from './ConfigurationForm';
import { usePermissions } from '@/hooks/usePermissions';
import { getErrorMessage } from '@/lib/errorUtils';
import type {
  SeyalFeaturesCoreHRPreOnboardingRequirementResponse as Requirement,
  SeyalFeaturesCoreHRPreOnboardingLetterTemplateResponse as Template,
} from '@/api/models';
export function PreOnboardingPage() {
  const setLastTab = useAppStore((state) => state.setLastTab);
  useEffect(() => {
    setLastTab('employees', '/candidate-onboarding');
  }, [setLastTab]);
  const [params, setParams] = useSearchParams();
  const { can } = usePermissions();
  const tab = useTabState<'candidates' | 'templates'>({
    storageKey: 'pre-onboarding',
    tabs: [
      ...(can('employees.manage') ? (['candidates'] as const) : []),
      ...(can('notification_templates.manage') ? (['templates'] as const) : []),
    ],
    defaultTab: can('employees.manage') ? 'candidates' : 'templates',
  });
  const resource = tab === 'candidates' ? 'CandidateOnboardings' : 'OnboardingTemplates';
  const patch = (values: Record<string, string>) =>
    setParams((p) => {
      const next = new URLSearchParams(p);
      Object.entries(values).forEach(([k, v]) => (v ? next.set(k, v) : next.delete(k)));
      return next;
    });
  const [create, setCreate] = useState(false);
  const [record, setRecord] = useState<(Requirement & Template) | undefined>();
  const page = Math.max(1, Number(params.get('page')) || 1);
  const pageSize = Math.min(100, Math.max(1, Number(params.get('pageSize')) || 20));
  const search = params.get('search') ?? '';
  const branch = params.get('branch') ?? '';
  const status = params.get('status') ?? '';
  const sort = params.get('sort') ?? '';
  const debouncedSearch = useDebounce(search);
  const builder = createResourceQueryBuilder(resource);
  let conditions = 0;
  const add = (field: string, op: ConditionalOperator, value: string) => {
    if (conditions++) builder.and();
    builder.addResourceCondition(field as never, op, value);
  };
  if (debouncedSearch)
    add(tab === 'candidates' ? 'firstName' : 'name', ConditionalOperator.Contains, debouncedSearch);
  if (branch) add('branchId', ConditionalOperator.Equal, branch);
  if (status && tab === 'candidates') add('status', ConditionalOperator.Equal, status);
  const listParams = {
    ...builder.setPage(page).setPageSize(pageSize).build(),
    includeDeleted: false,
    orderBy: sort || undefined,
  };
  const allowed = can(tab === 'templates' ? 'notification_templates.manage' : 'employees.manage');
  const query = useQuery({
    enabled: allowed,
    queryKey: ['pre-onboarding', tab, listParams],
    queryFn: async () => {
      if (tab === 'candidates') return api.ListCandidateEndpoint(listParams);
      return api.ListLetterTemplateEndpoint(listParams);
    },
  });
  const columns =
    tab === 'candidates'
      ? ['firstName', 'email', 'status', 'proposedJoiningDate']
      : ['name', 'type', 'isDefault'];
  return (
    <div className="flex flex-col gap-5">
      <PageHeader
        title="Candidate Onboarding"
        actions={
          allowed && (
            <PageHeaderButton
              onClick={() => {
                setRecord(undefined);
                setCreate(true);
              }}
            >
              Add {tab === 'candidates' ? 'candidate' : 'template'}
            </PageHeaderButton>
          )
        }
      />
      <PageTabs
        value={tab}
        tabs={[
          ...(can('employees.manage') ? [{ value: 'candidates', label: 'Candidates' }] : []),
          { value: 'templates', label: 'Letter Templates' },
        ]}
        onValueChange={(v) => {
          setParams((current) => {
            const next = new URLSearchParams(current);
            next.set('tab', v);
            return next;
          });
        }}
      />
      <FilterBar>
        <FilterSearch
          aria-label="Search"
          placeholder="Search by name"
          value={search}
          onValueChange={(v) => patch({ search: v, page: '1' })}
        />
        <SearchSelect
          aria-label="Branch filter"
          placeholder="All branches"
          value={branch || null}
          loadOptions={tab === 'templates' ? loadTemplateBranches : loadBranchOptions}
          onValueChange={(v) => patch({ branch: v ?? '', page: '1' })}
        />
        {tab === 'candidates' && (
          <FilterSelect
            aria-label="Status"
            placeholder="All statuses"
            value={status || 'all'}
            options={[
              { value: 'all', label: 'All statuses' },
              ...getFieldOptions('CandidateOnboardings', 'status'),
            ]}
            onValueChange={(v) => patch({ status: v === 'all' ? '' : v, page: '1' })}
          />
        )}
      </FilterBar>
      <div className="overflow-hidden rounded-xl border">
        <Table>
          <TableHeader>
            <TableRow>
              {columns.map((col) => (
                <TableHead key={col}>
                  {getSchema(resource)?.fields[col]?.sortable ? (
                    <SortableTableHead
                      field={col}
                      label={getSchema(resource)?.fields[col]?.label ?? col}
                      sortField={sort.split(' ')[0]}
                      sortDirection={sort.endsWith(' desc') ? 'desc' : 'asc'}
                      onSort={(field) =>
                        patch({ sort: sort === field ? `${field} desc` : field, page: '1' })
                      }
                    />
                  ) : (
                    (getSchema(resource)?.fields[col]?.label ?? col)
                  )}
                </TableHead>
              ))}
            </TableRow>
          </TableHeader>
          <TableBody>
            {query.isPending || query.isError || !query.data?.data?.length ? (
              <TableRow>
                <TableCell colSpan={columns.length}>
                  {query.isPending ? (
                    <div role="status" className="flex items-center justify-center gap-2 p-6">
                      <Spinner />
                      Loading…
                    </div>
                  ) : query.isError ? (
                    <Alert variant="destructive">
                      <AlertDescription>
                        {getErrorMessage(query.error, 'Could not load records.')}
                      </AlertDescription>
                    </Alert>
                  ) : (
                    <Empty>
                      <EmptyDescription>No records found.</EmptyDescription>
                    </Empty>
                  )}
                </TableCell>
              </TableRow>
            ) : (
              query.data.data.map((row) => (
                <TableRow
                  key={row.id}
                  onActivate={() => {
                    if (tab === 'candidates') patch({ candidate: row.id ?? '' });
                    else {
                      if (allowed) {
                        setRecord(row as Requirement & Template);
                        setCreate(true);
                      }
                    }
                  }}
                >
                  {columns.map((col) => {
                    const val = (row as unknown as Record<string, unknown>)[col];
                    const label =
                      col === 'status'
                        ? getEnumLabel('CandidateOnboardings', 'status', String(val))
                        : col === 'type'
                          ? getEnumLabel('OnboardingTemplates', 'type', String(val))
                          : typeof val === 'boolean'
                            ? val
                              ? 'Yes'
                              : 'No'
                            : String(val ?? '-');
                    return <TableCell key={col}>{label}</TableCell>;
                  })}
                </TableRow>
              ))
            )}
          </TableBody>
        </Table>
        <GridifyPagination
          page={page}
          pageSize={pageSize}
          totalCount={query.data?.count ?? 0}
          onPageChange={(v) => patch({ page: String(v) })}
          onPageSizeChange={(v) => patch({ pageSize: String(v), page: '1' })}
        />
      </div>
      {create &&
        (tab === 'candidates' ? (
          <CandidateForm onDone={() => setCreate(false)} />
        ) : (
          <ConfigurationForm
            key={record?.id ?? 'new'}
            kind={tab}
            record={record}
            onDone={() => setCreate(false)}
          />
        ))}
      {tab === 'candidates' && params.get('tab') === tab && params.get('candidate') && (
        <CandidateDetailSheet
          key={params.get('candidate')}
          id={params.get('candidate')!}
          onClose={() => patch({ candidate: '', inspectTab: '', candidateSection: '' })}
        />
      )}
    </div>
  );
}
