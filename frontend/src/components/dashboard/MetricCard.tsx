import React from 'react';
import { IconComponent } from '@/components/ui/icons';
import { Card } from '@/components/ui/card';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';

export interface MetricCardProps {
  title: string;
  value: string | number;
  subtitle?: string;
  badgeText?: string;
  badgeVariant?: 'primary' | 'success' | 'warning' | 'neutral';
  icon: IconComponent;
  variant?: 'luxury-dark' | 'clean-white';
  actionLabel?: string;
  onAction?: () => void;
}

export const MetricCard: React.FC<MetricCardProps> = ({
  title,
  value,
  subtitle,
  badgeText,
  badgeVariant = 'primary',
  icon: Icon,
  variant = 'clean-white',
  actionLabel,
  onAction,
}) => {
  const badgeClasses = {
    primary: 'text-primary bg-primary-soft border-primary/20',
    success: 'text-success bg-success-soft border-success/20',
    warning: 'text-warning bg-warning-soft border-warning/20',
    neutral: 'text-muted-foreground bg-muted border-border',
  };

  if (variant === 'luxury-dark') {
    return (
      <Card className="group relative flex min-h-[190px] flex-col justify-between overflow-hidden border border-sidebar-border bg-sidebar p-5 text-sidebar-foreground shadow-lg transition-all hover:border-sidebar-accent md:p-6">
        <div className="flex items-start justify-between">
          {badgeText && (
            <Badge
              variant="outline"
              className="rounded-full border-primary/40 bg-primary/20 px-2.5 py-0.5 text-[10px] font-semibold tracking-wider text-primary-foreground/90 uppercase"
            >
              {badgeText}
            </Badge>
          )}
          <div className="flex size-9 items-center justify-center rounded-lg border border-sidebar-border bg-sidebar-accent text-primary shadow-xs">
            <Icon className="size-4" />
          </div>
        </div>

        <div className="mt-4">
          <p className="mb-1 text-xs font-medium text-sidebar-foreground/70">{title}</p>
          <div className="flex items-baseline justify-between gap-2">
            <h3 className="font-serif text-2xl font-bold tracking-tight text-sidebar-foreground md:text-3xl">
              {value}
            </h3>
            {actionLabel && (
              <Button
                variant="link"
                size="sm"
                onClick={onAction}
                className="h-auto cursor-pointer p-0 text-xs font-semibold text-primary hover:underline"
              >
                {actionLabel} &rarr;
              </Button>
            )}
          </div>
          {subtitle && <p className="mt-1 text-[11px] text-sidebar-foreground/70">{subtitle}</p>}
        </div>
      </Card>
    );
  }

  return (
    <Card className="flex flex-col justify-between border border-border bg-card p-5 text-card-foreground shadow-xs transition-all hover:border-primary/40 hover:shadow-md">
      <div className="mb-3 flex items-start justify-between">
        <div className="flex size-9 items-center justify-center rounded-lg border border-primary/20 bg-primary/10 text-primary shadow-2xs">
          <Icon className="size-4" />
        </div>
        {badgeText && (
          <Badge
            variant="outline"
            className={`rounded-full border px-2 py-0.5 text-[10px] font-semibold ${badgeClasses[badgeVariant]}`}
          >
            {badgeText}
          </Badge>
        )}
      </div>

      <div>
        <p className="mb-0.5 text-xs font-medium text-muted-foreground">{title}</p>
        <div className="flex items-baseline justify-between gap-2">
          <h3 className="font-serif text-xl font-bold tracking-tight text-foreground md:text-2xl">
            {value}
          </h3>
          {actionLabel && (
            <Button
              variant="link"
              size="sm"
              onClick={onAction}
              className="h-auto cursor-pointer p-0 text-xs font-semibold text-primary hover:text-primary/80"
            >
              {actionLabel} &rarr;
            </Button>
          )}
        </div>
        {subtitle && <p className="mt-1 text-[11px] text-muted-foreground">{subtitle}</p>}
      </div>
    </Card>
  );
};
