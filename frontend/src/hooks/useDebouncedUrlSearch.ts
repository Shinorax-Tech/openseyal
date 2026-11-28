import { useEffect, useRef, useState } from 'react';
import { useSearchParams } from 'react-router-dom';

/** Keep typing immediate while debouncing URL updates and honoring external navigation. */
export function useDebouncedUrlSearch(searchKey = 'search', delay = 300) {
  const [params, setParams] = useSearchParams();
  const search = params.get(searchKey) || '';
  const [input, setInput] = useState(search);
  const lastWrittenSearch = useRef(search);

  useEffect(() => {
    // An external search change replaces the draft; our own URL echo must not
    // overwrite characters entered since the debounce callback ran.
    if (search !== lastWrittenSearch.current) {
      lastWrittenSearch.current = search;
      setInput(search);
      return;
    }

    if (input === search) return;

    const timer = setTimeout(() => {
      lastWrittenSearch.current = input;
      setParams(
        (previous) => {
          const next = new URLSearchParams(previous);
          if (input) next.set(searchKey, input);
          else next.delete(searchKey);
          next.set('page', '1');
          return next;
        },
        { replace: true },
      );
    }, delay);

    return () => clearTimeout(timer);
  }, [delay, input, search, searchKey, setParams]);

  return [input, setInput] as const;
}
