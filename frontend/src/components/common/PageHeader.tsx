import type { ReactNode } from 'react';

interface PageHeaderProps {
  title: string;
  actions?: ReactNode;
  className?: string;
}

export function PageHeader({ title, actions, className = '' }: PageHeaderProps) {
  return (
    <header
      className={`flex flex-col items-start justify-between gap-3 sm:flex-row sm:items-center ${className}`}
    >
      <h1 className="font-serif text-3xl font-bold text-foreground">{title}</h1>
      {actions && (
        <div className="flex w-full min-w-0 flex-wrap items-center gap-2 sm:w-auto sm:justify-end">
          {actions}
        </div>
      )}
    </header>
  );
}
