import { ProfileAvatar } from '@/components/ui/avatar';
import React from 'react';
import { UserPlus, Inbox, CheckCircle, Clock, XCircle, ArrowRight } from '@/components/ui/icons';
import { Card } from '@/components/ui/card';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';

export interface ActivityItem {
  id: string;
  name: string;
  employeeCode?: string | null;
  role: string;
  dept: string;
  avatar?: string;
  date: string;
  type: string;
  status: 'Approved' | 'Process' | 'Failed' | 'Pending';
  amount?: string;
}

interface RecentActivityListProps {
  items: ActivityItem[];
  searchQuery: string;
  onInviteFirst?: () => void;
  onViewAll?: () => void;
}

export const RecentActivityList: React.FC<RecentActivityListProps> = ({
  items,
  searchQuery,
  onInviteFirst,
  onViewAll,
}) => {
  const filtered = items.filter(
    (req) =>
      req.name.toLowerCase().includes(searchQuery.toLowerCase()) ||
      (req.employeeCode && req.employeeCode.toLowerCase().includes(searchQuery.toLowerCase())) ||
      req.dept.toLowerCase().includes(searchQuery.toLowerCase()) ||
      req.type.toLowerCase().includes(searchQuery.toLowerCase()),
  );

  return (
    <Card className="flex flex-1 flex-col border border-border bg-card p-5 text-card-foreground shadow-xs md:p-6">
      {/* Header */}
      <div className="mb-4 flex items-center justify-between">
        <div className="flex items-center gap-2">
          <h3 className="font-serif text-base font-bold tracking-tight text-foreground">
            Pending Requests & Claims
          </h3>
          <Badge
            variant="secondary"
            className="rounded-full px-2 py-0.5 text-[11px] font-semibold text-muted-foreground"
          >
            {filtered.length}
          </Badge>
        </div>

        {items.length > 0 && onViewAll && (
          <Button
            variant="ghost"
            size="sm"
            onClick={onViewAll}
            className="flex h-auto cursor-pointer items-center gap-1 p-1 text-xs font-semibold text-primary transition-colors hover:text-primary/80"
          >
            <span>View All</span>
            <ArrowRight className="size-3.5" />
          </Button>
        )}
      </div>

      {/* Empty State when no items exist */}
      {filtered.length === 0 ? (
        <div className="flex flex-1 flex-col items-center justify-center px-4 py-10 text-center">
          <div className="mb-3 flex size-12 items-center justify-center rounded-lg bg-muted text-muted-foreground">
            <Inbox className="size-6" />
          </div>
          <h4 className="mb-1 text-sm font-bold text-foreground">No Pending Requests</h4>
          <p className="mb-4 max-w-xs text-xs text-muted-foreground">
            {searchQuery
              ? `No requests match "${searchQuery}". Try a different keyword.`
              : 'Your workspace is initialized and ready! Team requests, overtime, and time-off claims will appear here.'}
          </p>
          {onInviteFirst && !searchQuery && (
            <Button
              onClick={onInviteFirst}
              className="flex cursor-pointer items-center gap-1.5 rounded-xl bg-primary text-xs font-semibold text-primary-foreground shadow-xs transition-colors hover:bg-primary/90"
            >
              <UserPlus className="size-3.5" />
              <span>Invite Team Members</span>
            </Button>
          )}
        </div>
      ) : (
        /* Requests Table / List */
        <div className="divide-y divide-border/60 overflow-x-auto">
          {filtered.map((req) => (
            <div
              key={req.id}
              className="flex items-center justify-between gap-4 rounded-xl px-2 py-3.5 transition-colors hover:bg-muted/40"
            >
              {/* Employee info */}
              <div className="flex min-w-[200px] items-center gap-3">
                <ProfileAvatar fallback="user" src={req.avatar} className="size-9" />
                <div>
                  <div className="flex items-center gap-1.5">
                    <p className="text-xs font-bold text-foreground">{req.name}</p>
                    {req.employeeCode && (
                      <span className="rounded border border-border bg-muted px-1.5 py-0.5 font-mono text-[9px] font-semibold text-muted-foreground">
                        {req.employeeCode}
                      </span>
                    )}
                  </div>
                  <p className="text-[11px] text-muted-foreground">
                    {req.role} &bull; {req.dept}
                  </p>
                </div>
              </div>

              {/* Request Type & Date */}
              <div className="hidden min-w-[140px] text-left sm:block">
                <p className="truncate text-xs font-medium text-foreground">{req.type}</p>
                <p className="text-[10px] text-muted-foreground">{req.date}</p>
              </div>

              {/* Status Badge */}
              <div className="flex items-center gap-2">
                {req.status === 'Approved' && (
                  <Badge
                    variant="outline"
                    className="flex items-center gap-1 rounded-full border-success/20 bg-success-soft px-2.5 py-0.5 text-[10px] font-bold text-success"
                  >
                    <CheckCircle className="size-3 text-success" />
                    <span>Approved</span>
                  </Badge>
                )}
                {(req.status === 'Process' || req.status === 'Pending') && (
                  <Badge
                    variant="outline"
                    className="flex items-center gap-1 rounded-full border-warning/20 bg-warning-soft px-2.5 py-0.5 text-[10px] font-bold text-warning"
                  >
                    <Clock className="size-3 text-warning" />
                    <span>In Review</span>
                  </Badge>
                )}
                {req.status === 'Failed' && (
                  <Badge
                    variant="destructive"
                    className="flex items-center gap-1 rounded-full px-2.5 py-0.5 text-[10px] font-bold"
                  >
                    <XCircle className="size-3" />
                    <span>Rejected</span>
                  </Badge>
                )}
              </div>

              {/* Amount if applicable */}
              {req.amount && (
                <span className="min-w-[70px] text-right font-mono text-xs font-bold text-foreground">
                  {req.amount}
                </span>
              )}
            </div>
          ))}
        </div>
      )}
    </Card>
  );
};
