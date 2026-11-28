import type { ReactNode } from 'react';

type Tone = 'positive' | 'negative' | 'neutral';

export interface MetricItem {
  id?: string;
  label: string;
  value: ReactNode;
  /** Small icon shown beside the label. */
  icon?: ReactNode;
  /** Change indicator, e.g. "+12.4%". */
  delta?: string;
  /** Colors the delta. Defaults to neutral. */
  tone?: Tone;
  /** Secondary line under the value, e.g. "vs last 30 days". */
  hint?: ReactNode;
  /** Makes the cell a link. */
  href?: string;
}

interface MetricStripProps {
  items: MetricItem[];
  loading?: boolean;
  /** Placeholder cell count while loading. */
  skeletonCount?: number;
  className?: string;
}

const toneStyles: Record<Tone, string> = {
  positive: 'text-emerald-600 dark:text-emerald-400',
  negative: 'text-red-600 dark:text-red-400',
  neutral: 'text-muted-foreground',
};

const toneArrow: Record<Tone, string> = {
  positive: '▲',
  negative: '▼',
  neutral: '',
};

function getColumnClasses(count: number) {
  if (count <= 2) return 'sm:grid-cols-2';
  if (count === 3) return 'sm:grid-cols-3';
  if (count === 4) return 'sm:grid-cols-4';
  return 'sm:grid-cols-3 xl:grid-cols-4';
}

const cellBase = 'min-w-0 border-b border-l border-border px-3 py-3 sm:px-4';

function Cell({ item }: { item: MetricItem }) {
  const tone = item.tone ?? 'neutral';

  const content = (
    <>
      <dt className="flex items-center gap-1.5 text-xs text-muted-foreground">
        {item.icon && <span className="shrink-0 [&>svg]:size-3.5">{item.icon}</span>}
        <span className="wrap-break-word">{item.label}</span>
      </dt>
      <dd className="mt-1 flex flex-wrap items-baseline gap-x-2">
        <span className="text-xl font-semibold wrap-break-word text-foreground tabular-nums">
          {item.value}
        </span>
        {item.delta && (
          <span className={`text-xs font-medium tabular-nums ${toneStyles[tone]}`}>
            {toneArrow[tone]} {item.delta}
          </span>
        )}
      </dd>
      {item.hint && <p className="mt-0.5 text-xs text-muted-foreground">{item.hint}</p>}
    </>
  );

  if (item.href) {
    return (
      <a
        href={item.href}
        className={`${cellBase} block transition-colors hover:bg-muted/50 focus-visible:bg-muted/50 focus-visible:outline-none`}
      >
        {content}
      </a>
    );
  }

  return <div className={cellBase}>{content}</div>;
}

function SkeletonCell() {
  return (
    <div className={cellBase} aria-hidden>
      <div className="h-3 w-16 animate-pulse rounded bg-muted" />
      <div className="mt-2 h-6 w-24 animate-pulse rounded bg-muted" />
    </div>
  );
}

export function MetricStrip({
  items,
  loading = false,
  skeletonCount = 4,
  className,
}: MetricStripProps) {
  const count = loading ? skeletonCount : items.length;
  if (count === 0) return null;

  return (
    <div
      className={`min-w-0 overflow-hidden border-y border-border ${className ?? ''}`}
      aria-busy={loading}
    >
      <dl className={`-mb-px -ml-px grid min-w-0 grid-cols-2 ${getColumnClasses(count)}`}>
        {loading
          ? Array.from({ length: skeletonCount }, (_, i) => <SkeletonCell key={i} />)
          : items.map((item) => <Cell key={item.id ?? item.label} item={item} />)}
      </dl>
    </div>
  );
}
