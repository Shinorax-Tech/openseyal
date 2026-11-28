import { useEffect } from 'react';
import { useDesktopNavigation } from '@/hooks/useDesktopNavigation';

const isEditable = (target: EventTarget | null) => {
  if (!(target instanceof HTMLElement)) return false;
  return Boolean(
    target.closest('input, textarea, select, [contenteditable="true"], [role="textbox"]'),
  );
};

export function DesktopNavigationShortcuts() {
  const { goBack, goForward } = useDesktopNavigation();

  useEffect(() => {
    const onMouseDown = (event: MouseEvent) => {
      if (event.button === 3) {
        event.preventDefault();
        goBack();
      } else if (event.button === 4) {
        event.preventDefault();
        goForward();
      }
    };
    const onAuxClick = (event: MouseEvent) => {
      if (event.button === 3 || event.button === 4) event.preventDefault();
    };
    const onKeyDown = (event: KeyboardEvent) => {
      if (isEditable(event.target) && !event.altKey && !event.metaKey) return;
      const isMac = /Mac|iPhone|iPad/.test(navigator.platform);
      const back =
        (event.altKey && event.key === 'ArrowLeft') ||
        (isMac && event.metaKey && event.key === '[');
      const forward =
        (event.altKey && event.key === 'ArrowRight') ||
        (isMac && event.metaKey && event.key === ']');
      if (!back && !forward) return;
      event.preventDefault();
      if (back) goBack();
      else goForward();
    };

    window.addEventListener('mousedown', onMouseDown);
    window.addEventListener('auxclick', onAuxClick);
    window.addEventListener('keydown', onKeyDown);
    return () => {
      window.removeEventListener('mousedown', onMouseDown);
      window.removeEventListener('auxclick', onAuxClick);
      window.removeEventListener('keydown', onKeyDown);
    };
  }, [goBack, goForward]);

  return null;
}
