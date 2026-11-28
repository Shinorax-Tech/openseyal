import { useEffect } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { AXIOS_INSTANCE } from '@/api/axios-client';
import {
  getSeyalFeaturesNotificationsInboxInboxSummaryEndpointQueryKey,
  getSeyalFeaturesNotificationsInboxListInboxEndpointQueryKey,
  getSeyalFeaturesNotificationsInboxStreamInboxEndpointQueryKey,
} from '@/api/endpoints/notification-inbox/notification-inbox';

export const inboxListKey = getSeyalFeaturesNotificationsInboxListInboxEndpointQueryKey();
export const inboxSummaryKey = getSeyalFeaturesNotificationsInboxInboxSummaryEndpointQueryKey();

export function invalidateInbox(client: ReturnType<typeof useQueryClient>) {
  return Promise.all([
    client.invalidateQueries({ queryKey: inboxListKey }),
    client.invalidateQueries({ queryKey: inboxSummaryKey }),
  ]);
}

export function useInboxUpdates() {
  const client = useQueryClient();

  useEffect(() => {
    const controller = new AbortController();
    const { signal } = controller;
    let reconnect: ReturnType<typeof setTimeout>;
    let refresh: ReturnType<typeof setTimeout> | undefined;

    const scheduleRefresh = () => {
      if (refresh !== undefined) return;
      refresh = setTimeout(() => {
        refresh = undefined;
        void invalidateInbox(client);
      }, 150);
    };

    async function connect() {
      try {
        const { data } = await AXIOS_INSTANCE.get<ReadableStream<Uint8Array>>(
          getSeyalFeaturesNotificationsInboxStreamInboxEndpointQueryKey()[0],
          {
            adapter: 'fetch',
            responseType: 'stream',
            headers: { Accept: 'text/event-stream', 'Content-Type': undefined },
            signal,
          },
        );
        const reader = data.getReader();
        const decoder = new TextDecoder();
        try {
          let buffer = '';
          while (!signal.aborted) {
            const { done, value } = await reader.read();
            if (done || signal.aborted) break;
            buffer += decoder.decode(value, { stream: true });
            const events = buffer.split(/\r?\n\r?\n/);
            buffer = events.pop() ?? '';
            if (
              events.some((event) =>
                /^event: ?(?:snapshot|heartbeat|notification\.created|notification\.updated|inbox\.synced)\r?$/m.test(
                  event,
                ),
              )
            ) {
              scheduleRefresh();
            }
          }
        } finally {
          await reader.cancel();
          reader.releaseLock();
        }
      } catch {
        // Recover through the REST queries while the stream reconnects.
      } finally {
        if (!signal.aborted) {
          scheduleRefresh();
          reconnect = setTimeout(() => void connect(), 15_000);
        }
      }
    }

    void connect();
    return () => {
      controller.abort();
      clearTimeout(reconnect);
      clearTimeout(refresh);
    };
  }, [client]);
}
