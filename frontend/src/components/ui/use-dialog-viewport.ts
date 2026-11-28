import { useCallback, type Ref } from 'react';

/** Follow the visible viewport when a mobile keyboard reduces the usable height. */
export function useDialogViewport(forwardedRef: Ref<HTMLDivElement> | undefined) {
  return useCallback(
    (element: HTMLDivElement | null) => {
      const refCleanup = typeof forwardedRef === 'function' ? forwardedRef(element) : undefined;
      if (forwardedRef && typeof forwardedRef !== 'function') forwardedRef.current = element;
      if (!element) return;

      const viewport = window.visualViewport;
      const update = () => {
        element.style.setProperty(
          '--dialog-viewport-height',
          `${viewport?.height ?? window.innerHeight}px`,
        );
        element.style.setProperty('--dialog-viewport-top', `${viewport?.offsetTop ?? 0}px`);
      };
      update();
      viewport?.addEventListener('resize', update);
      viewport?.addEventListener('scroll', update);
      window.addEventListener('resize', update);
      return () => {
        viewport?.removeEventListener('resize', update);
        viewport?.removeEventListener('scroll', update);
        window.removeEventListener('resize', update);
        if (typeof refCleanup === 'function') refCleanup();
        else if (typeof forwardedRef === 'function') forwardedRef(null);
        else if (forwardedRef) forwardedRef.current = null;
      };
    },
    [forwardedRef],
  );
}
