import { useCallback, useEffect, useRef, useState } from 'react';
import {
  browserPushUnavailableReason,
  decodePushPublicKey,
  disableBrowserPushNotifications,
  getBrowserPushSubscription,
  registerBrowserPushWorker,
  saveBrowserPushSubscription,
} from '@/lib/browserPush';
import { getErrorMessage } from '@/lib/errorUtils';
import { toast } from '@/components/ui/toast';

type PushStatus = 'checking' | 'off' | 'enabled' | 'blocked' | 'unavailable';

export function useBrowserPushNotifications() {
  const unavailableReason = browserPushUnavailableReason();
  const [status, setStatus] = useState<PushStatus>(unavailableReason ? 'unavailable' : 'checking');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const working = useRef(false);
  const mounted = useRef(false);
  const confirmedEndpoint = useRef<string | null>(null);

  const refresh = useCallback(
    async (syncWithServer = false) => {
      if (unavailableReason || working.current) return;
      working.current = true;
      setBusy(true);
      if (syncWithServer) setError('');
      try {
        if (Notification.permission === 'denied') {
          confirmedEndpoint.current = null;
          if (mounted.current) setStatus('blocked');
          return;
        }
        const subscription = await getBrowserPushSubscription();
        if (!mounted.current) return;
        if (subscription && Notification.permission === 'granted') {
          if (syncWithServer) {
            await saveBrowserPushSubscription(subscription);
            confirmedEndpoint.current = subscription.endpoint;
          }
          if (mounted.current) {
            setStatus(confirmedEndpoint.current === subscription.endpoint ? 'enabled' : 'off');
          }
        } else {
          confirmedEndpoint.current = null;
          if (mounted.current) setStatus('off');
        }
      } catch (cause) {
        if (mounted.current) {
          setStatus('off');
          setError(
            getErrorMessage(cause, 'Could not check browser notifications. Please try again.'),
          );
        }
      } finally {
        working.current = false;
        if (mounted.current) setBusy(false);
      }
    },
    [unavailableReason],
  );

  useEffect(() => {
    mounted.current = true;
    void refresh(true);
    const onFocus = () => {
      void refresh();
    };
    const onVisible = () => {
      if (document.visibilityState === 'visible') void refresh();
    };
    window.addEventListener('focus', onFocus);
    document.addEventListener('visibilitychange', onVisible);
    return () => {
      mounted.current = false;
      window.removeEventListener('focus', onFocus);
      document.removeEventListener('visibilitychange', onVisible);
    };
  }, [refresh]);

  const enable = async (publicKey: string) => {
    if (working.current || unavailableReason) return;
    working.current = true;
    setBusy(true);
    setError('');
    let created: PushSubscription | null = null;
    try {
      const permission = await Notification.requestPermission();
      if (!mounted.current) return;
      if (permission !== 'granted') {
        setStatus(permission === 'denied' ? 'blocked' : 'off');
        if (permission === 'default')
          setError('Permission was not granted. Choose Enable notifications to try again.');
        return;
      }
      const registration = await registerBrowserPushWorker();
      if (!mounted.current) return;
      let subscription = await registration.pushManager.getSubscription();
      if (!subscription) {
        subscription = await registration.pushManager.subscribe({
          userVisibleOnly: true,
          applicationServerKey: decodePushPublicKey(publicKey),
        });
        created = subscription;
      }
      if (!mounted.current) {
        if (created) await created.unsubscribe();
        return;
      }
      await saveBrowserPushSubscription(subscription);
      confirmedEndpoint.current = subscription.endpoint;
      if (mounted.current) setStatus('enabled');
      toast.add({ title: 'Browser notifications enabled', type: 'success' });
    } catch (cause) {
      if (created) await created.unsubscribe().catch(() => false);
      if (mounted.current) {
        setStatus(Notification.permission === 'denied' ? 'blocked' : 'off');
        setError(
          getErrorMessage(cause, 'Could not enable browser notifications. Please try again.'),
        );
      }
    } finally {
      working.current = false;
      if (mounted.current) setBusy(false);
    }
  };

  const disable = async () => {
    if (working.current || unavailableReason) return;
    working.current = true;
    setBusy(true);
    setError('');
    try {
      await disableBrowserPushNotifications();
      confirmedEndpoint.current = null;
      if (mounted.current) setStatus('off');
      toast.add({ title: 'Browser notifications turned off', type: 'success' });
    } catch (cause) {
      if (mounted.current)
        setError(getErrorMessage(cause, 'Could not turn off notifications. Please try again.'));
    } finally {
      working.current = false;
      if (mounted.current) setBusy(false);
    }
  };

  return { status, busy, error, unavailableReason, enable, disable, refresh };
}
