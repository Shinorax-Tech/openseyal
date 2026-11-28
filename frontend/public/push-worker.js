/* global self */
self.addEventListener('install', (event) => {
  event.waitUntil(self.skipWaiting());
});

self.addEventListener('activate', (event) => {
  event.waitUntil(self.clients.claim());
});

function notificationUrl(value) {
  try {
    const url = new URL(typeof value === 'string' ? value : '/dashboard', self.location.origin);
    if (url.origin === self.location.origin) return url.href;
  } catch {
    // Invalid targets open the dashboard.
  }
  return new URL('/dashboard', self.location.origin).href;
}

self.addEventListener('push', (event) => {
  let payload = {};
  try {
    const data = event.data?.json();
    if (data && typeof data === 'object') payload = data;
  } catch {
    // Display a generic notification if the payload cannot be read.
  }
  event.waitUntil(
    self.registration.showNotification(
      typeof payload.title === 'string' ? payload.title : 'Seyal',
      {
        body: typeof payload.body === 'string' ? payload.body : 'You have a new notification.',
        icon: '/seyal_icon.svg',
        data: { url: notificationUrl(payload.url) },
      },
    ),
  );
});

self.addEventListener('notificationclick', (event) => {
  event.notification.close();
  const url = notificationUrl(event.notification.data?.url);
  event.waitUntil(
    (async () => {
      const clients = await self.clients.matchAll({ type: 'window', includeUncontrolled: true });
      const client = clients.find((item) => new URL(item.url).origin === self.location.origin);
      if (client) {
        const navigated = await client.navigate(url);
        if (navigated) return navigated.focus();
      }
      return self.clients.openWindow(url);
    })(),
  );
});
