import type { ReactNode } from 'react';
import { Button } from '@/components/ui/button';

export interface PageTabItem {
  value: string;
  label: string;
  icon?: ReactNode;
}

interface PageTabsProps {
  value: string;
  tabs: PageTabItem[];
  onValueChange: (value: string) => void;
  className?: string;
}

export function PageTabs({ value, tabs, onValueChange, className }: PageTabsProps) {
  return (
    <div
      role="group"
      aria-label="Page sections"
      className={`flex min-w-0 gap-5 overflow-x-auto border-b border-border ${className ?? ''}`}
    >
      {tabs.map((tab) => (
        <Button
          key={tab.value}
          type="button"
          aria-pressed={value === tab.value}
          variant="ghost"
          size="sm"
          onClick={() => onValueChange(tab.value)}
          className={`h-10 shrink-0 gap-2 rounded-none border-b-2 px-1 text-sm ${
            value === tab.value
              ? 'border-primary text-foreground hover:bg-transparent'
              : 'border-transparent text-muted-foreground hover:border-border hover:bg-transparent hover:text-foreground'
          }`}
        >
          {tab.icon}
          {tab.label}
        </Button>
      ))}
    </div>
  );
}
