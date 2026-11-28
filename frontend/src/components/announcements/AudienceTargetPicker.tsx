import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { ChevronDown, Loader2, X } from '@/components/ui/icons';
import { Button } from '@/components/ui/button';
import { Checkbox } from '@/components/ui/checkbox';
import { Popover, PopoverContent, PopoverTrigger } from '@/components/ui/popover';
import { FilterSearch } from '@/components/common/filters';
import { GridifyPagination } from '@/components/common/GridifyPagination';
import { GridifyQueryBuilder, ConditionalOperator as Op } from '@/lib/gridify';
import { useDebounce } from '@/hooks/useDebounce';
import { getBranches, getDepartments, getDesignations } from './api';
import { targetContext, targetLabels, type AudienceChoice, type TargetKind } from './audienceModel';
import { ErrorNotice, useAnnouncementContext } from './shared';

function choicesQuery(
  kind: TargetKind,
  search: string,
  branches: string[],
  departments: string[],
  page = 1,
) {
  const builder = new GridifyQueryBuilder()
    .setPage(page)
    .setPageSize(20)
    .addOrderBy('name')
    .addOrderBy('id');
  let conditions = 0;
  if (search) {
    builder.addCondition('name', Op.Contains, search, false);
    conditions++;
  }
  for (const [field, ids] of [
    [kind === 'branches' ? 'id' : 'branchId', branches],
    [kind === 'departments' ? 'id' : 'departmentId', kind === 'branches' ? [] : departments],
  ] as const) {
    if (!ids.length) continue;
    if (conditions++) builder.and();
    builder.startGroup();
    ids.forEach((id, index) => {
      if (index) builder.or();
      builder.addCondition(field, Op.Equal, id);
    });
    builder.endGroup();
  }
  return builder.build();
}

async function loadChoices(
  kind: TargetKind,
  params: ReturnType<typeof choicesQuery>,
  signal?: AbortSignal,
) {
  const result = await (
    kind === 'branches' ? getBranches : kind === 'departments' ? getDepartments : getDesignations
  )(params, undefined, signal);
  return {
    count: result.count ?? 0,
    data: (result.data ?? []).map((row): AudienceChoice => ({
      id: row.id ?? '',
      name: row.name ?? 'Unavailable target',
      branchId: row.branchId,
      branchName: row.branchName,
      departmentId:
        'departmentId' in row && typeof row.departmentId === 'string' ? row.departmentId : null,
      departmentName:
        'departmentName' in row && typeof row.departmentName === 'string'
          ? row.departmentName
          : null,
    })),
  };
}

export function AudienceTargetPicker({
  kind,
  selected,
  onChange,
  limit,
  branchIds = [],
  departmentIds = [],
}: {
  kind: TargetKind;
  selected: AudienceChoice[];
  onChange: (targets: AudienceChoice[]) => void;
  limit: number;
  branchIds?: string[];
  departmentIds?: string[];
}) {
  const { scope } = useAnnouncementContext();
  const [search, setSearch] = useState('');
  const [page, setPage] = useState(1);
  const term = useDebounce(search, 250);
  const queryParams = choicesQuery(kind, term, branchIds, departmentIds, page);
  const query = useQuery({
    queryKey: [...scope, 'audience', kind, queryParams],
    queryFn: ({ signal }) => loadChoices(kind, queryParams, signal),
  });
  return (
    <div className="min-w-0 space-y-3">
      {selected.length > 0 && (
        <div className="flex max-h-32 flex-wrap gap-1 overflow-y-auto">
          {selected.map((target) => (
            <span
              key={target.id}
              className="inline-flex max-w-full items-center gap-1 rounded-md bg-primary/5 px-2 py-1 text-xs"
            >
              <span className="min-w-0">
                <span className="block truncate">{target.name}</span>
                {targetContext(target) && (
                  <span className="block truncate text-[10px] text-muted-foreground">
                    {targetContext(target)}
                  </span>
                )}
              </span>
              <button
                type="button"
                className="shrink-0 rounded p-1 hover:bg-muted"
                aria-label={`Remove ${target.name}`}
                onClick={() => onChange(selected.filter((value) => value.id !== target.id))}
              >
                <X className="size-3" />
              </button>
            </span>
          ))}
        </div>
      )}
      <FilterSearch
        className="w-full lg:w-full"
        value={search}
        onValueChange={(value) => {
          setSearch(value);
          setPage(1);
        }}
        placeholder={`Find ${kind}…`}
        aria-label={`Search ${kind}`}
      />
      <ErrorNotice error={query.error} />
      {query.isFetching && (
        <p role="status" className="flex items-center gap-2 text-xs text-muted-foreground">
          <Loader2 className="size-3 animate-spin" />
          Loading…
        </p>
      )}
      <div className="max-h-64 space-y-1 overflow-y-auto">
        {query.data?.data.map((target) => {
          const checked = selected.some((value) => value.id === target.id);
          return (
            <label
              key={target.id}
              className={`flex cursor-pointer items-center gap-3 rounded-md px-2 py-2 hover:bg-muted/60 ${checked ? 'bg-primary/5' : ''}`}
            >
              <Checkbox
                checked={checked}
                disabled={!checked && selected.length >= limit}
                onCheckedChange={(value) =>
                  onChange(
                    value
                      ? [...selected, target]
                      : selected.filter((option) => option.id !== target.id),
                  )
                }
              />
              <span className="min-w-0 text-sm">
                <span className="block">{target.name}</span>
                {targetContext(target) && (
                  <span className="block text-xs text-muted-foreground">
                    {targetContext(target)}
                  </span>
                )}
              </span>
            </label>
          );
        })}
        {!query.isFetching && !query.error && !query.data?.data.length && (
          <p className="py-5 text-center text-sm text-muted-foreground">No matching {kind}.</p>
        )}
      </div>
      {(query.data?.count ?? 0) > 20 && (
        <GridifyPagination
          compact
          showItemCount={false}
          className="border-0 px-0"
          page={page}
          pageSize={20}
          totalCount={query.data?.count ?? 0}
          onPageChange={setPage}
        />
      )}
    </div>
  );
}

export function AudienceTargetSelect(props: Parameters<typeof AudienceTargetPicker>[0]) {
  return (
    <Popover>
      <PopoverTrigger
        render={
          <Button
            type="button"
            variant="outline"
            className="h-auto min-h-9 w-full justify-between gap-2 py-2 text-left"
            aria-label={`${targetLabels[props.kind]}: ${props.selected.length ? props.selected.map((target) => target.name).join(', ') : 'All'}`}
          />
        }
      >
        <span
          className="min-w-0 truncate"
          title={props.selected.map((target) => target.name).join(', ')}
        >
          {props.selected.length
            ? `${props.selected
                .slice(0, 2)
                .map((target) => target.name)
                .join(
                  ', ',
                )}${props.selected.length > 2 ? ` +${props.selected.length - 2} more` : ''}`
            : `All ${props.kind}`}
        </span>
        <ChevronDown className="size-3.5" />
      </PopoverTrigger>
      <PopoverContent align="start" className="w-[min(28rem,calc(100vw-2rem))] p-3">
        <h4 className="text-sm font-medium">Select {targetLabels[props.kind].toLowerCase()}</h4>
        <AudienceTargetPicker {...props} />
      </PopoverContent>
    </Popover>
  );
}
