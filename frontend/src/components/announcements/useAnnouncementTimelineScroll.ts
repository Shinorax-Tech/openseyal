import { useCallback, useEffect, useLayoutEffect, useRef } from 'react';
import type { Announcement } from './api';

function scrollContainer(element: HTMLElement) {
  for (let parent = element.parentElement; parent; parent = parent.parentElement) {
    if (/(auto|scroll)/.test(getComputedStyle(parent).overflowY)) return parent;
  }
  return document.scrollingElement as HTMLElement;
}

export function useAnnouncementTimelineScroll({
  enabled,
  items,
  loading,
  hasOlder,
  loadingOlder,
  error,
  loadOlder,
}: {
  enabled: boolean;
  items: Announcement[];
  loading: boolean;
  hasOlder: boolean;
  loadingOlder: boolean;
  error: unknown;
  loadOlder: () => void;
}) {
  const list = useRef<HTMLDivElement>(null);
  const top = useRef<HTMLDivElement>(null);
  const bottom = useRef<HTMLDivElement>(null);
  const initialized = useRef(false);
  const followingLatest = useRef(true);
  const lastPost = useRef<string | undefined>(undefined);
  const anchor = useRef<{ element: HTMLElement; top: number; id: string | null } | null>(null);

  const requestOlder = useCallback(() => {
    if (!hasOlder || loadingOlder) return;
    const first = list.current?.querySelector<HTMLElement>('article[data-announcement-id]');
    if (first)
      anchor.current = {
        element: first,
        top: first.getBoundingClientRect().top,
        id: first.getAttribute('data-announcement-id'),
      };
    loadOlder();
  }, [hasOlder, loadingOlder, loadOlder]);

  useLayoutEffect(() => {
    if (!enabled || loading || !items.length || !list.current) return;
    const pending = anchor.current;
    if (pending && pending.id !== items[0].id) {
      if (pending.element.isConnected) {
        const scroller = scrollContainer(list.current);
        scroller.scrollTop += pending.element.getBoundingClientRect().top - pending.top;
      }
      anchor.current = null;
    } else if (
      !initialized.current ||
      (lastPost.current !== items.at(-1)?.id && followingLatest.current)
    ) {
      bottom.current?.scrollIntoView({ block: 'end' });
    }
    initialized.current = true;
    lastPost.current = items.at(-1)?.id;
  }, [enabled, loading, items]);

  useEffect(() => {
    if (!enabled || !list.current) return;
    const scroller = scrollContainer(list.current);
    const target = scroller === document.scrollingElement ? window : scroller;
    function onScroll() {
      followingLatest.current =
        scroller.scrollHeight - scroller.scrollTop - scroller.clientHeight < 80;
      if (anchor.current) anchor.current.top = anchor.current.element.getBoundingClientRect().top;
    }
    target.addEventListener('scroll', onScroll, { passive: true });
    return () => target.removeEventListener('scroll', onScroll);
  }, [enabled, loading]);

  useEffect(() => {
    if (
      !enabled ||
      loading ||
      loadingOlder ||
      error ||
      !hasOlder ||
      !top.current ||
      !initialized.current
    )
      return;
    const observer = new IntersectionObserver(
      ([entry]) => {
        if (entry.isIntersecting) requestOlder();
      },
      { rootMargin: '120px 0px 0px' },
    );
    observer.observe(top.current);
    return () => observer.disconnect();
  }, [enabled, loading, loadingOlder, error, hasOlder, requestOlder]);

  return { list, top, bottom, requestOlder };
}
