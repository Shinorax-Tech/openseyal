import { PageHeaderButton } from '@/components/common/PageHeaderButton';
import { Pencil } from '@/components/ui/icons';
import { TableActionButton } from '@/components/common/TableActionButton';
import { useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { useSearchParams } from 'react-router-dom';
import { useSeyalFeaturesCoreHRPreOnboardingListDocumentRequirementEndpoint } from '@/api/endpoints/core-hr/core-hr';
import type { SeyalFeaturesCoreHRPreOnboardingRequirementResponse as Requirement } from '@/api/models';
import { ConfigurationForm } from '@/components/pre-onboarding/ConfigurationForm';
import { Badge } from '@/components/ui/badge';
import { PageHeader } from '@/components/common/PageHeader';
import { FilterBar } from '@/components/common/filters/FilterBar';
import { FilterSearch } from '@/components/common/filters/FilterSearch';
import { SortableTableHead } from '@/components/common/SortableTableHead';
import {
  Table,
  TableHeader,
  TableBody,
  TableRow,
  TableHead,
  TableCell,
} from '@/components/ui/table';
import { Spinner } from '@/components/ui/spinner';
import { Empty, EmptyDescription } from '@/components/ui/empty';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { useDebounce } from '@/hooks/useDebounce';
import { FilterSelect } from '@/components/common/filters/FilterSelect';
import { GridifyPagination } from '@/components/common/GridifyPagination';
import { ConditionalOperator, createResourceQueryBuilder } from '@/lib/gridify';
import { getEnumLabel, getFieldLabel } from '@/schema';
import { usePermissions } from '@/hooks/usePermissions';
import { useInspectorPage } from './InspectorShared';
import { invalidateDocuments } from '@/components/documents/documentQueries';

export function BranchDocumentRequirements({ id }: { id: string }) {
  const [params, setParams] = useSearchParams();
  const client = useQueryClient();
  const { page, setPage } = useInspectorPage('inspectDocumentsPage');
  const organizationScope = params.get('inspectDocumentScope') === 'organization';
  const branchId = organizationScope ? null : id;
  const search = params.get('inspectDocumentSearch') ?? '';
  const debouncedSearch = useDebounce(search);
  const columns = ['name', 'isMandatory', 'allowedFileTypes', 'maxFileSizeMb'] as const;
  const sortField = columns.find((field) => field === params.get('inspectDocumentSort')) ?? 'name';
  const sortDirection = params.get('inspectDocumentDirection') === 'desc' ? 'desc' : 'asc';
  const patch = (values: Record<string, string>) =>
    setParams(
      (previous) => {
        const next = new URLSearchParams(previous);
        Object.entries(values).forEach(([key, value]) =>
          value ? next.set(key, value) : next.delete(key),
        );
        next.delete('inspectDocumentsPage');
        return next;
      },
      { replace: true },
    );
  const builder = createResourceQueryBuilder('BranchDocumentRequirements').addResourceCondition(
    'branchId',
    ConditionalOperator.Equal,
    branchId ?? 'null',
  );
  if (debouncedSearch)
    builder.and().addResourceCondition('name', ConditionalOperator.Contains, debouncedSearch);
  const listParams = {
    ...builder
      .addResourceOrderBy(sortField, sortDirection === 'desc')
      .setPage(page)
      .setPageSize(10)
      .build(),
    includeDeleted: false,
  };
  const { check } = usePermissions();
  const access = check('employees.manage', { branchId, global: organizationScope });
  const [editing, setEditing] = useState<Requirement | null | undefined>();
  const query = useSeyalFeaturesCoreHRPreOnboardingListDocumentRequirementEndpoint(listParams, {
    query: { queryKey: ['pre-onboarding', 'requirements', listParams] },
  });
  return (
    <section className="space-y-4">
      <PageHeader
        title="Document requirements"
        actions={
          <PageHeaderButton access={access} onClick={() => setEditing(null)}>
            Add requirement
          </PageHeaderButton>
        }
      />
      <FilterBar>
        <FilterSearch
          aria-label="Search document requirements"
          placeholder="Search requirements…"
          value={search}
          onValueChange={(value) => patch({ inspectDocumentSearch: value })}
        />
        <FilterSelect
          aria-label="Requirement scope"
          clearable={false}
          value={organizationScope ? 'organization' : 'branch'}
          options={[
            { value: 'branch', label: 'This branch' },
            { value: 'organization', label: 'Organization defaults' },
          ]}
          onValueChange={(scope) => {
            setEditing(undefined);
            patch({ inspectDocumentScope: scope });
          }}
        />
      </FilterBar>
      <div className="overflow-clip rounded-xl border">
        <Table>
          <TableHeader>
            <TableRow>
              {columns.map((field) => (
                <TableHead key={field}>
                  <SortableTableHead
                    field={field}
                    label={getFieldLabel('BranchDocumentRequirements', field)}
                    sortField={sortField}
                    sortDirection={sortDirection}
                    onSort={(next) =>
                      patch({
                        inspectDocumentSort: next,
                        inspectDocumentDirection:
                          next === sortField && sortDirection === 'asc' ? 'desc' : 'asc',
                      })
                    }
                  />
                </TableHead>
              ))}
              <TableHead className="text-right">Actions</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {query.isPending || query.isError || !query.data?.data?.length ? (
              <TableRow>
                <TableCell colSpan={5}>
                  {query.isPending ? (
                    <div role="status" className="flex items-center justify-center gap-2 p-6">
                      <Spinner />
                      Loading requirements…
                    </div>
                  ) : query.isError ? (
                    <Alert variant="destructive">
                      <AlertDescription>Could not load document requirements.</AlertDescription>
                    </Alert>
                  ) : (
                    <Empty>
                      <EmptyDescription>No document requirements found.</EmptyDescription>
                    </Empty>
                  )}
                </TableCell>
              </TableRow>
            ) : (
              query.data.data.map((requirement) => (
                <TableRow key={requirement.id}>
                  <TableCell>
                    <span className="font-medium">{requirement.name}</span>
                    {requirement.description && (
                      <p className="mt-1 text-xs text-muted-foreground">
                        {requirement.description}
                      </p>
                    )}
                  </TableCell>
                  <TableCell>
                    <Badge variant="outline">
                      {requirement.isMandatory ? 'Required' : 'Optional'}
                    </Badge>
                  </TableCell>
                  <TableCell>
                    {requirement.allowedFileTypes
                      ?.split(',')
                      .map((value) =>
                        getEnumLabel(
                          'BranchDocumentRequirements',
                          'allowedFileTypes',
                          value.trim(),
                        ),
                      )
                      .join(', ')}
                  </TableCell>
                  <TableCell>{requirement.maxFileSizeMb} MB</TableCell>
                  <TableCell className="space-x-1 text-right">
                    <TableActionButton
                      access={access}
                      onClick={() => setEditing(requirement)}
                      label="Edit"
                    >
                      <Pencil aria-hidden="true" />
                    </TableActionButton>
                  </TableCell>
                </TableRow>
              ))
            )}
          </TableBody>
        </Table>
        <GridifyPagination
          sticky
          page={page}
          pageSize={10}
          totalCount={query.data?.count ?? 0}
          onPageChange={setPage}
          compact
        />
      </div>
      <p className="text-xs text-muted-foreground">
        Applies to candidates and employees. Organization defaults apply when a branch has no
        requirements.
      </p>
      {editing !== undefined && (
        <ConfigurationForm
          key={editing?.id ?? 'new'}
          kind="requirements"
          branchScope={branchId}
          record={editing ?? undefined}
          onDone={() => {
            setEditing(undefined);
            void invalidateDocuments(client);
          }}
        />
      )}
    </section>
  );
}
