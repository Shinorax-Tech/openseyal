import React from 'react';
import { IconComponent, ArrowLeft } from '@/components/ui/icons';
import { Card, CardHeader, CardTitle, CardContent } from '@/components/ui/card';
import { Button } from '@/components/ui/button';
import { Badge } from '@/components/ui/badge';

interface ModulePlaceholderViewProps {
  title: string;
  subtitle: string;
  icon: IconComponent;
  milestoneText?: string;
  features: string[];
  actionLabel?: string;
  onAction?: () => void;
  onBackToDashboard: () => void;
}

export const ModulePlaceholderView: React.FC<ModulePlaceholderViewProps> = ({
  title,
  subtitle,
  icon: Icon,
  milestoneText = 'Next Milestone Roadmap',
  features,
  actionLabel,
  onAction,
  onBackToDashboard,
}) => {
  return (
    <div className="mx-auto flex max-w-2xl flex-1 animate-in flex-col justify-center py-8 text-center fade-in">
      <div className="mx-auto mb-5 flex h-16 w-16 items-center justify-center rounded-3xl border border-primary/20 bg-linear-to-tr from-primary/20 to-primary/10 text-primary shadow-inner">
        <Icon className="h-8 w-8" />
      </div>

      <Badge variant="outline" className="mb-3 self-center px-3 py-1 text-xs font-semibold">
        {milestoneText}
      </Badge>

      <h2 className="mb-2 font-serif text-2xl font-bold tracking-tight text-foreground md:text-3xl">
        {title}
      </h2>
      <p className="mx-auto mb-8 max-w-md text-xs leading-relaxed text-muted-foreground md:text-sm">
        {subtitle}
      </p>

      {/* Feature Capabilities Grid */}
      <Card className="mb-8 border-border text-left shadow-xs">
        <CardHeader className="pb-2">
          <CardTitle className="flex items-center gap-1.5 text-xs font-bold tracking-wider text-foreground uppercase">
            <span>Planned Module Capabilities</span>
          </CardTitle>
        </CardHeader>
        <CardContent>
          <ul className="space-y-2">
            {features.map((feat) => (
              <li key={feat} className="flex items-start gap-2 text-xs text-muted-foreground">
                <span className="mt-1.5 h-1.5 w-1.5 shrink-0 rounded-full bg-primary" />
                <span>{feat}</span>
              </li>
            ))}
          </ul>
        </CardContent>
      </Card>

      <div className="flex items-center justify-center gap-3">
        <Button
          type="button"
          variant="outline"
          onClick={onBackToDashboard}
          className="cursor-pointer gap-2 text-xs font-semibold"
        >
          <ArrowLeft className="h-4 w-4" />
          <span>Back to Dashboard</span>
        </Button>

        {actionLabel && onAction && (
          <Button
            type="button"
            onClick={onAction}
            className="cursor-pointer text-xs font-semibold shadow-xs"
          >
            {actionLabel}
          </Button>
        )}
      </div>
    </div>
  );
};
