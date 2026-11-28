import { useCallback, useEffect, useRef, useState } from 'react';
import { useLocation, useNavigate, useNavigationType } from 'react-router-dom';
import { useAppStore } from '@/store';

interface NavigationSnapshot {
  index: number;
  entries: string[];
}

const getHistoryIndex = () => {
  const index = window.history.state?.idx;
  return typeof index === 'number' ? index : 0;
};

export function useDesktopNavigation() {
  const location = useLocation();
  const navigationType = useNavigationType();
  const navigate = useNavigate();
  const activeModal = useAppStore((state) => state.activeModal);
  const closeModal = useAppStore((state) => state.closeModal);
  const snapshot = useRef<NavigationSnapshot>({ index: getHistoryIndex(), entries: [] });
  const [canGo, setCanGo] = useState({ back: getHistoryIndex() > 0, forward: false });

  useEffect(() => {
    const index = getHistoryIndex();
    const entries = snapshot.current.entries.slice();
    if (navigationType === 'PUSH') {
      entries.length = index;
      entries[index] = location.key;
    } else if (navigationType === 'REPLACE') {
      entries[index] = location.key;
    } else {
      entries[index] = location.key;
    }
    snapshot.current = { index, entries };
    setCanGo({ back: index > 0, forward: index < entries.length - 1 });
  }, [location.key, navigationType]);

  const closeTopOverlay = useCallback(() => {
    if (activeModal) {
      closeModal();
      return true;
    }

    const overlays = Array.from(
      document.querySelectorAll<HTMLElement>(
        '[data-slot="dialog-content"][data-open], [data-slot="sheet-content"][data-open]',
      ),
    );
    if (!overlays.length) return false;
    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
    return true;
  }, [activeModal, closeModal]);

  const goBack = useCallback(() => {
    if (closeTopOverlay()) return;
    if (snapshot.current.index > 0) navigate(-1);
  }, [closeTopOverlay, navigate]);

  const goForward = useCallback(() => {
    if (snapshot.current.index < snapshot.current.entries.length - 1) navigate(1);
  }, [navigate]);

  return { canGoBack: canGo.back, canGoForward: canGo.forward, goBack, goForward };
}
