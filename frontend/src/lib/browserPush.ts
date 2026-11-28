import { isTauri } from '@tauri-apps/api/core';
import {
  seyalFeaturesNotificationsPushSubscribePushEndpoint,
  seyalFeaturesNotificationsPushUnsubscribePushEndpoint,
} from '@/api/endpoints/push-notifications/push-notifications';

export function browserPushUnavailableReason(): string | null {
  if (isTauri()) return 'Open Seyal in a supported browser to enable browser notifications.';
  if (!window.isSecureContext) return 'Open Seyal over HTTPS to enable browser notifications.';
  if (
    !('Notification' in window) ||
    !('serviceWorker' in navigator) ||
    !('PushManager' in window)
  ) {
    return 'Browser notifications are unavailable here. Try a supported browser.';
  }
  return null;
}

export async function getBrowserPushSubscription() {
  const registration = await navigator.serviceWorker.getRegistration('/');
  return (await registration?.pushManager.getSubscription()) ?? null;
}

export async function registerBrowserPushWorker() {
  await navigator.serviceWorker.register('/push-worker.js', { scope: '/' });
  let timeout: ReturnType<typeof setTimeout> | undefined;
  try {
    return await Promise.race([
      navigator.serviceWorker.ready,
      new Promise<never>((_, reject) => {
        timeout = setTimeout(
          () => reject(new Error('Notification setup took too long. Please try again.')),
          20000,
        );
      }),
    ]);
  } finally {
    clearTimeout(timeout);
  }
}

export function decodePushPublicKey(publicKey: string) {
  const base64 = publicKey.replace(/-/g, '+').replace(/_/g, '/');
  const decoded = atob(base64.padEnd(Math.ceil(base64.length / 4) * 4, '='));
  const bytes = new Uint8Array(decoded.length);
  for (let index = 0; index < decoded.length; index++) bytes[index] = decoded.charCodeAt(index);
  return bytes;
}

export async function saveBrowserPushSubscription(subscription: PushSubscription) {
  const { keys } = subscription.toJSON();
  if (!keys?.p256dh || !keys.auth)
    throw new Error('Could not register this browser. Please try again.');
  await seyalFeaturesNotificationsPushSubscribePushEndpoint(
    { endpoint: subscription.endpoint, p256dh: keys.p256dh, auth: keys.auth },
    { timeout: 10000 },
  );
}

export async function removeLocalBrowserPushSubscription() {
  if (browserPushUnavailableReason()) return;
  const subscription = await getBrowserPushSubscription();
  if (subscription && !(await subscription.unsubscribe()) && (await getBrowserPushSubscription())) {
    throw new Error('Could not disconnect browser notifications. Please try again.');
  }
  const registration = await navigator.serviceWorker.getRegistration('/');
  const notifications = await registration?.getNotifications();
  notifications?.forEach((notification) => notification.close());
}

export async function disableBrowserPushNotifications() {
  if (browserPushUnavailableReason()) return;
  const subscription = await getBrowserPushSubscription();
  if (subscription) {
    await seyalFeaturesNotificationsPushUnsubscribePushEndpoint(
      { endpoint: subscription.endpoint },
      { timeout: 10000 },
    );
  }
  await removeLocalBrowserPushSubscription();
}

export async function disconnectBrowserPushOnSignOut() {
  try {
    await disableBrowserPushNotifications();
  } catch {
    // An offline sign-out must still revoke the browser's delivery endpoint.
    await removeLocalBrowserPushSubscription();
  }
}
