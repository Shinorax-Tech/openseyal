import { useEffect, useRef } from 'react';

type VisibilityState =
  | { status: 'hidden'; receiptKey: string; intersecting: boolean }
  | { status: 'dwell_timing'; receiptKey: string; timer: ReturnType<typeof setTimeout> }
  | { status: 'attempted'; receiptKey: string };

export function useAnnouncementReadVisibility({
  enabled,
  receiptKey,
  onRead,
  onDwellChange,
}: {
  enabled: boolean;
  receiptKey: string;
  onRead: () => void;
  onDwellChange?: (active: boolean) => void;
}) {
  const element = useRef<HTMLElement>(null);
  const callbacks = useRef({ onRead, onDwellChange });
  const runtime = useRef<VisibilityState>({ status: 'hidden', receiptKey, intersecting: false });
  useEffect(() => {
    callbacks.current = { onRead, onDwellChange };
  }, [onRead, onDwellChange]);

  useEffect(() => {
    if (runtime.current.receiptKey !== receiptKey)
      runtime.current = { status: 'hidden', receiptKey, intersecting: false };
    if (!enabled || !element.current || runtime.current.status === 'attempted') return;
    const reset = (intersecting: boolean) => {
      if (runtime.current.status === 'dwell_timing') {
        clearTimeout(runtime.current.timer);
        callbacks.current.onDwellChange?.(false);
      }
      runtime.current = { status: 'hidden', receiptKey, intersecting };
    };
    const update = (intersecting: boolean) => {
      if (runtime.current.status === 'attempted') return;
      if (!intersecting || document.visibilityState !== 'visible') {
        reset(intersecting);
        return;
      }
      if (runtime.current.status === 'dwell_timing') return;
      const timer = setTimeout(() => {
        if (document.visibilityState !== 'visible') {
          reset(true);
          return;
        }
        runtime.current = { status: 'attempted', receiptKey };
        callbacks.current.onDwellChange?.(false);
        callbacks.current.onRead();
      }, 5000);
      runtime.current = { status: 'dwell_timing', receiptKey, timer };
      callbacks.current.onDwellChange?.(true);
    };
    const observer = new IntersectionObserver(([entry]) => {
      update(
        entry.isIntersecting &&
          entry.intersectionRect.width > 0 &&
          entry.intersectionRect.height > 0,
      );
    });
    const onVisibilityChange = () => {
      const state = runtime.current;
      update(state.status === 'dwell_timing' || (state.status === 'hidden' && state.intersecting));
    };
    observer.observe(element.current);
    document.addEventListener('visibilitychange', onVisibilityChange);
    return () => {
      if (runtime.current.status !== 'attempted') reset(false);
      observer.disconnect();
      document.removeEventListener('visibilitychange', onVisibilityChange);
    };
  }, [enabled, receiptKey]);
  return element;
}
