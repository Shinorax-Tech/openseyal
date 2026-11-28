import { useEffect, useRef, useState, createContext, useContext, type ReactNode } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import {
  getSeyalFeaturesIdentityProfileGetMeEndpointQueryKey,
  useSeyalFeaturesIdentityProfileGetMeEndpoint,
} from '@/api/endpoints/identity-access/identity-access';
import { useAppStore } from '@/store';
import { markDeniedRefresh, workspaceDataFilter } from '@/lib/access/cache';
import { accessFingerprint } from '@/lib/access/permissions';

export const ACCESS_DENIED_EVENT = 'seyal:access-denied';

const AccessSyncContext = createContext(false);

export function WorkspaceAccessSync({ children }: { children: ReactNode }) {
  const active = useContext(AccessSyncContext);
  return active ? children : <WorkspaceAccessOwner>{children}</WorkspaceAccessOwner>;
}

/** Revalidate effective access and discard cached data when its scope changes. */
function WorkspaceAccessOwner({ children }: { children: ReactNode }) {
  const client = useQueryClient();
  const { data } = useSeyalFeaturesIdentityProfileGetMeEndpoint({
    query: { refetchOnWindowFocus: 'always', retry: false },
  });
  const signature = accessFingerprint(data);
  const [readySignature, setReadySignature] = useState<string | null>(null);
  const refreshing = useRef(false);
  const deniedRefreshes = useRef(new Map<string, string>());
  const [refreshPending, setRefreshPending] = useState(false);
  useEffect(() => {
    if (readySignature === signature) return;
    let active = true;
    const filters = workspaceDataFilter(getSeyalFeaturesIdentityProfileGetMeEndpointQueryKey());
    useAppStore.getState().closeModal();
    void client.cancelQueries(filters).then(() => {
      if (!active) return;
      client.removeQueries(filters);
      setReadySignature(signature);
    });
    return () => {
      active = false;
    };
  }, [client, signature, readySignature]);
  useEffect(() => {
    const refresh = (event: Event) => {
      if (refreshing.current) return;
      if (event.type === ACCESS_DENIED_EVENT) {
        const url = (event as CustomEvent<{ url?: string }>).detail?.url ?? 'unknown';
        if (!markDeniedRefresh(deniedRefreshes.current, url, signature)) return;
      }
      refreshing.current = true;
      setRefreshPending(true);
      setReadySignature(null);
      void client
        .invalidateQueries({ queryKey: getSeyalFeaturesIdentityProfileGetMeEndpointQueryKey() })
        .finally(() => {
          refreshing.current = false;
          setRefreshPending(false);
        });
    };
    const confirmed = (event: Event) => {
      const url = (event as CustomEvent<{ url?: string }>).detail?.url;
      if (url) deniedRefreshes.current.delete(url);
    };
    window.addEventListener('seyal:access-confirmed', confirmed);
    window.addEventListener(ACCESS_DENIED_EVENT, refresh);
    window.addEventListener('seyal:access-refresh', refresh);
    return () => {
      window.removeEventListener('seyal:access-confirmed', confirmed);
      window.removeEventListener(ACCESS_DENIED_EVENT, refresh);
      window.removeEventListener('seyal:access-refresh', refresh);
    };
  }, [client, signature]);
  return readySignature === signature && !refreshPending ? (
    <AccessSyncContext.Provider value={true}>{children}</AccessSyncContext.Provider>
  ) : (
    <div
      role="status"
      className="flex min-h-screen items-center justify-center text-sm text-muted-foreground"
    >
      Updating workspace access…
    </div>
  );
}
