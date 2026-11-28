import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { UsersRound } from '@/components/ui/icons';
import { FilterSearch } from '@/components/common/filters';
import { GridifyPagination } from '@/components/common/GridifyPagination';
import { useDebounce } from '@/hooks/useDebounce';
import { createResourceQueryBuilder, ConditionalOperator as Op } from '@/lib/gridify';
import { previewRecipients, type AudiencePreviewInput } from './api';
import { ErrorNotice, requestHeaders, useAnnouncementContext } from './shared';

export function AudienceRecipients({
  signature,
  enabled,
}: {
  signature: string;
  enabled: boolean;
}) {
  const { scope } = useAnnouncementContext();
  const [search, setSearch] = useState('');
  const [page, setPage] = useState(1);
  const term = useDebounce(search, 250);
  const builder = createResourceQueryBuilder('AnnouncementAudienceRecipients')
    .setPage(page)
    .setPageSize(20)
    .addResourceOrderBy('name')
    .addResourceOrderBy('employeeId');
  if (term)
    builder
      .startGroup()
      .addResourceCondition('name', Op.Contains, term, false)
      .or()
      .addResourceCondition('employeeCode', Op.Contains, term, false)
      .endGroup();
  const params = builder.build();
  const query = useQuery({
    queryKey: [...scope, 'audience', 'preview-recipients', signature, params],
    queryFn: ({ signal }) =>
      previewRecipients(JSON.parse(signature) as AudiencePreviewInput, params, {
        ...requestHeaders(),
        signal,
      }),
    enabled,
    retry: false,
  });
  return (
    <section className="space-y-4" aria-label="Matching employees">
      <div>
        <h3 className="text-base font-semibold">Recipients</h3>
      </div>
      <FilterSearch
        className="w-full lg:w-full"
        value={search}
        onValueChange={(value) => {
          setSearch(value);
          setPage(1);
        }}
        placeholder="Find an employee…"
        aria-label="Search matching employees"
      />
      <ErrorNotice error={query.error} />
      {(!enabled || query.isFetching) && (
        <p role="status" className="py-4 text-sm text-muted-foreground">
          Updating recipients…
        </p>
      )}
      {enabled && !query.isFetching && !query.error && !query.data?.data?.length && (
        <div className="flex flex-col items-center gap-2 py-8 text-sm text-muted-foreground">
          <UsersRound className="size-6" />
          No matching employees.
        </div>
      )}
      {enabled && (
        <ul className="divide-y divide-border">
          {query.data?.data?.map((employee) => (
            <li key={employee.employeeId} className="py-3">
              <div className="flex items-baseline justify-between gap-2">
                <span className="text-sm font-medium">{employee.name}</span>
                <span className="text-xs text-muted-foreground">{employee.employeeCode}</span>
              </div>
              <p className="mt-1 text-xs text-muted-foreground">
                {employee.designationName ?? 'No designation'} ·{' '}
                {employee.departmentName ?? 'No department'} · {employee.branchName ?? 'No branch'}
              </p>
            </li>
          ))}
        </ul>
      )}
      {enabled && (query.data?.count ?? 0) > 20 && (
        <GridifyPagination
          compact
          showItemCount={false}
          page={page}
          pageSize={20}
          totalCount={query.data?.count ?? 0}
          onPageChange={setPage}
        />
      )}
    </section>
  );
}
