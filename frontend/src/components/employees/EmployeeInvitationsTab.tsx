import { PageHeaderButton } from '@/components/common/PageHeaderButton';
import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import { getErrorMessage } from '@/lib/errorUtils';
import { SortableTableHead } from '@/components/common/SortableTableHead';
import { InvitationDetails } from './InvitationDetails';
import { EntityLink } from '@/components/entity-inspector/EntityLink';
import React, { useEffect, useMemo, useState } from 'react';
import { Mail, UserPlus, Loader2, ShieldCheck } from '@/components/ui/icons';
import { useSeyalFeaturesCoreHRInvitationsGetInvitationsEndpoint } from '@/api/endpoints/core-hr/core-hr';
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table';
import { Button } from '@/components/ui/button';
import { useOutletContext, useSearchParams } from 'react-router-dom';
import { Badge } from '@/components/ui/badge';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { usePermissions } from '@/hooks/usePermissions';
import { SearchSelect } from '@/components/common/SearchSelect';

import { createResourceQueryBuilder, ConditionalOperator } from '@/lib/gridify';
import { FilterBar, FilterSearch, FilterSelect } from '@/components/common/filters';
import { PageHeaderActions } from '@/components/common/PageHeaderActions';
import { useDebounce } from '@/hooks/useDebounce';
import { getEnumLabel, getFieldOptions, getSchema } from '@/schema';
import { GridifyPagination } from '@/components/common/GridifyPagination';

const { loadBranchOptions } = createLookupLoaders(LookupContext.InvitationFilter);

export interface EmployeeInvitationsTabProps {
  onOpenInviteModal?: () => void;
}

export const EmployeeInvitationsTab: React.FC<EmployeeInvitationsTabProps> = ({
  onOpenInviteModal: onOpenInviteModalProp,
}) => {
  const outletCtx = useOutletContext<{ onOpenInviteModal?: () => void }>() || {};
  const onOpenInviteModal = onOpenInviteModalProp || outletCtx.onOpenInviteModal || (() => {});
  const { check } = usePermissions();
  const [searchParams, setSearchParams] = useSearchParams();
  const branchId = searchParams.get('branch') || '';
  const page = Math.max(1, Number(searchParams.get('page')) || 1);
  const requestedPageSize = Number(searchParams.get('pageSize')) || 20;
  const pageSize = [10, 20, 50, 100].includes(requestedPageSize) ? requestedPageSize : 20;
  const status = searchParams.get('status') || '';
  const searchQuery = searchParams.get('q') || '';
  const orderBy = searchParams.get('orderBy') || '';
  const sortParts = orderBy.split(',')[0].trim().split(/\s+/);
  const sortField = sortParts.length === 2 ? sortParts[0] : null;
  const sortDirection = sortParts[1] === 'asc' || sortParts[1] === 'desc' ? sortParts[1] : null;
  const [searchInput, setSearchInput] = useState(searchQuery);
  const debouncedSearch = useDebounce(searchInput, 300);
  useEffect(() => setSearchInput(searchQuery), [searchQuery]);

  useEffect(() => {
    if (debouncedSearch === searchInput && debouncedSearch !== searchQuery) {
      const next = new URLSearchParams(searchParams);
      if (debouncedSearch.trim()) next.set('q', debouncedSearch.trim());
      else next.delete('q');
      next.delete('page');
      setSearchParams(next, { replace: true });
    }
  }, [debouncedSearch, searchInput, searchParams, searchQuery, setSearchParams]);

  const updateParam = (key: string, value: string) => {
    const next = new URLSearchParams(searchParams);
    if (value) next.set(key, value);
    else next.delete(key);
    next.delete('page');
    setSearchParams(next, { replace: true });
  };

  const filter = useMemo(() => {
    const builder = createResourceQueryBuilder('Invitations');
    let hasCondition = false;

    if (branchId) {
      builder.addResourceCondition('branchId', ConditionalOperator.Equal, branchId);
      hasCondition = true;
    }
    if (status) {
      if (hasCondition) builder.and();
      builder.addResourceCondition('status', ConditionalOperator.Equal, status);
      hasCondition = true;
    }
    if (searchQuery.trim()) {
      if (hasCondition) builder.and();
      builder.addResourceCondition(
        'email',
        ConditionalOperator.Contains,
        searchQuery.trim(),
        false,
      );
    }

    return builder.build().filter || undefined;
  }, [branchId, searchQuery, status]);

  const toggleSort = (field: string) => {
    const schemaField = getSchema('Invitations')?.fields[field];
    if (!schemaField?.sortable) return;

    if (sortField !== field) updateParam('orderBy', `${field} asc`);
    else if (sortDirection === 'asc') updateParam('orderBy', `${field} desc`);
    else updateParam('orderBy', '');
  };

  const {
    data: invitationsResponse,
    isLoading,
    isError,
    error,
    refetch,
  } = useSeyalFeaturesCoreHRInvitationsGetInvitationsEndpoint({
    page,
    pageSize,
    filter,
    orderBy,
  });

  const invitations = invitationsResponse?.data ?? [];
  const setPage = (nextPage: number) => {
    const next = new URLSearchParams(searchParams);
    next.set('page', String(nextPage));
    setSearchParams(next, { replace: true });
  };
  const setPageSize = (nextPageSize: number) => {
    const next = new URLSearchParams(searchParams);
    next.set('pageSize', String(nextPageSize));
    next.set('page', '1');
    setSearchParams(next, { replace: true });
  };

  const openInvitation = (id?: string) => {
    if (!id) return;
    setSearchParams((current) => {
      const next = new URLSearchParams(current);
      next.set('invitation', id);
      return next;
    });
  };

  return (
    <div className="flex flex-1 animate-in flex-col gap-5 fade-in">
      {searchParams.get('invitation') && (
        <InvitationDetails
          id={searchParams.get('invitation')!}
          onClose={() =>
            setSearchParams((current) => {
              const next = new URLSearchParams(current);
              next.delete('invitation');
              return next;
            })
          }
        />
      )}
      <PageHeaderActions>
        {
          <PageHeaderButton
            access={check('employees.manage')}
            type="button"
            onClick={onOpenInviteModal}
          >
            <UserPlus />
            Send New Invite
          </PageHeaderButton>
        }
      </PageHeaderActions>
      <FilterBar>
        <FilterSearch
          value={searchInput}
          onValueChange={setSearchInput}
          placeholder="Search by email..."
          aria-label="Search invitations by email"
        />
        <SearchSelect
          value={branchId || null}
          onValueChange={(value) => {
            updateParam('branch', value || '');
          }}
          loadOptions={loadBranchOptions}
          initialOption={
            branchId
              ? {
                  value: branchId,
                  label:
                    invitations.find((invitation) => invitation.branchId === branchId)
                      ?.branchName || 'Selected branch',
                }
              : null
          }
          placeholder="All branches"
          defaultOption={{ value: null, label: 'All branches' }}
          searchPlaceholder="Search branches..."
          triggerClassName="w-44"
        />
        <FilterSelect
          value={status || 'all'}
          onValueChange={(value) => updateParam('status', value === 'all' ? '' : value)}
          placeholder="All statuses"
          width="w-40"
          options={[
            { value: 'all', label: 'All statuses' },
            ...getFieldOptions('Invitations', 'status'),
          ]}
        />
      </FilterBar>

      {isError ? (
        <Alert variant="destructive">
          <AlertDescription>
            {getErrorMessage(error, 'Could not load invitations.')}{' '}
            <Button type="button" variant="link" onClick={() => void refetch()}>
              Retry
            </Button>
          </AlertDescription>
        </Alert>
      ) : isLoading ? (
        <div className="flex flex-col items-center justify-center py-16 text-muted-foreground">
          <Loader2 className="mb-2 h-6 w-6 animate-spin text-primary" />
          <p className="text-xs">Loading invitation records...</p>
        </div>
      ) : (
        <div className="overflow-hidden rounded-xl border border-border bg-card shadow-xs">
          <div className="overflow-x-auto">
            <Table>
              <TableHeader>
                <TableRow className="text-[11px] font-semibold tracking-wider text-muted-foreground uppercase">
                  {[
                    ['Candidate Email', 'email'],
                    ['Branch', 'branchName'],
                    ['Invited By', 'invitedByName'],
                    ['Sent Date', 'createdAt'],
                    ['Expires', 'expiresAt'],
                    ['Status', 'status'],
                  ].map(([label, field]) => (
                    <TableHead key={field} className="font-semibold">
                      <SortableTableHead
                        field={field}
                        label={label}
                        sortField={sortField}
                        sortDirection={sortDirection}
                        onSort={toggleSort}
                        className="h-7 px-0 text-xs font-semibold"
                      />
                    </TableHead>
                  ))}
                  <TableHead>Roles</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {invitations.length === 0 ? (
                  <TableRow>
                    <TableCell colSpan={7} className="py-8 text-center text-muted-foreground">
                      <div className="flex flex-col items-center gap-2">
                        <Mail className="h-6 w-6" />
                        <span className="font-semibold text-foreground">No Invitations Sent</span>
                      </div>
                    </TableCell>
                  </TableRow>
                ) : null}
                {invitations.map((inv) => {
                  const sentDate = inv.createdAt
                    ? new Date(inv.createdAt).toLocaleDateString()
                    : '-';
                  const expireDate = inv.expiresAt
                    ? new Date(inv.expiresAt).toLocaleDateString()
                    : '-';

                  return (
                    <TableRow
                      key={inv.id}
                      className="cursor-pointer text-xs transition-colors hover:bg-muted/50 focus-visible:ring-2 focus-visible:ring-ring focus-visible:outline-none"
                      tabIndex={inv.id ? 0 : undefined}
                      aria-label={`View invitation for ${inv.email}`}
                      onActivate={() => openInvitation(inv.id)}
                    >
                      <TableCell className="py-3 font-semibold text-foreground">
                        <div className="flex items-center gap-2">
                          <Mail className="h-3.5 w-3.5 text-muted-foreground" />
                          <span>{inv.email}</span>
                          {inv.customEmployeeCode && (
                            <Badge
                              variant="outline"
                              className="border-border bg-muted/60 px-1 py-0 font-mono text-[10px]"
                            >
                              {inv.customEmployeeCode}
                            </Badge>
                          )}
                        </div>
                      </TableCell>
                      <TableCell className="py-3">
                        <EntityLink
                          type="branch"
                          id={inv.initialAssignment?.branchId || inv.branchId}
                          label={inv.branchName || 'Branch'}
                        />
                      </TableCell>
                      <TableCell className="py-3 text-muted-foreground">
                        {inv.invitedByName || 'Administrator'}
                      </TableCell>
                      <TableCell className="py-3 text-muted-foreground">{sentDate}</TableCell>
                      <TableCell className="py-3 text-muted-foreground">{expireDate}</TableCell>
                      <TableCell className="py-3">
                        <Badge variant="secondary">
                          {getEnumLabel('Invitations', 'status', inv.status || '')}
                        </Badge>
                      </TableCell>
                      <TableCell className="py-3">
                        <div className="flex flex-wrap gap-1">
                          {(inv.roleAssignments ?? []).map((grant, index) => (
                            <Badge key={index} variant="outline" className="gap-1 text-[10px]">
                              <ShieldCheck className="size-3" />
                              <EntityLink type="role" id={grant.roleId} label={grant.roleName} />
                              <span className="text-muted-foreground">
                                ·{' '}
                                {grant.directReportsOnly
                                  ? 'Direct reports'
                                  : grant.departmentId
                                    ? 'Department'
                                    : grant.branchId
                                      ? 'Branch'
                                      : 'Organization'}
                              </span>
                            </Badge>
                          ))}
                        </div>
                      </TableCell>
                    </TableRow>
                  );
                })}
              </TableBody>
            </Table>
          </div>
          <GridifyPagination
            page={page}
            pageSize={pageSize}
            totalCount={Number(invitationsResponse?.count ?? invitations.length)}
            onPageChange={setPage}
            onPageSizeChange={setPageSize}
          />
        </div>
      )}
    </div>
  );
};
