import { createContext, useContext, type ReactNode } from 'react';
import { createPortal } from 'react-dom';

const PageHeaderActionsContext = createContext<HTMLDivElement | null>(null);

export const PageHeaderActionsProvider = PageHeaderActionsContext.Provider;

export function PageHeaderActions({ children }: { children: ReactNode }) {
  const target = useContext(PageHeaderActionsContext);

  return target
    ? createPortal(<div className="flex flex-wrap items-center gap-2">{children}</div>, target)
    : null;
}
