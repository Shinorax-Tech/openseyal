import { Bell } from '@/components/ui/icons';
import { useSeyalFeaturesNotificationsPushGetVapidPublicKeyEndpoint } from '@/api/endpoints/push-notifications/push-notifications';
import { useBrowserPushNotifications } from '@/hooks/useBrowserPushNotifications';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';

export function BrowserPushCard() {
  const push = useBrowserPushNotifications();
  const key = useSeyalFeaturesNotificationsPushGetVapidPublicKeyEndpoint({
    query: { enabled: !push.unavailableReason, retry: false },
  });
  const keyUnavailable = key.isError || (key.isSuccess && !key.data.publicKey);
  const description =
    push.unavailableReason ||
    (push.status === 'enabled'
      ? 'Notifications are enabled in this browser. Choose which events to receive below.'
      : push.status === 'blocked'
        ? 'Notifications are blocked. Allow notifications in your browser’s site settings, then check again.'
        : push.status === 'checking'
          ? 'Checking this browser…'
          : 'Enable notifications here to receive the push events you select below.');
  return (
    <Card className="mb-4">
      <CardHeader>
        <CardTitle className="flex items-center gap-2 text-base">
          <Bell className="size-4" />
          This browser
        </CardTitle>
      </CardHeader>
      <CardContent className="space-y-3">
        <p className="text-sm text-muted-foreground" role="status">
          {description}
        </p>
        <p className="text-xs text-muted-foreground">
          This setting applies to this browser only. Turning it off or signing out disconnects
          notifications here.
        </p>
        {push.error && (
          <p role="alert" className="text-sm text-destructive">
            {push.error}
          </p>
        )}
        {keyUnavailable && (
          <p role="alert" className="text-sm text-destructive">
            Browser notifications are currently unavailable. Please try again.
          </p>
        )}
        {!push.unavailableReason && (
          <div className="flex flex-wrap gap-2">
            {push.status === 'enabled' ? (
              <Button variant="outline" disabled={push.busy} onClick={() => void push.disable()}>
                {push.busy ? 'Working…' : 'Turn off'}
              </Button>
            ) : (
              push.status !== 'blocked' && (
                <Button
                  disabled={push.busy || !key.data?.publicKey || key.isFetching}
                  onClick={() => {
                    if (key.data?.publicKey) void push.enable(key.data.publicKey);
                  }}
                >
                  {push.busy || key.isLoading ? 'Preparing…' : 'Enable notifications'}
                </Button>
              )
            )}
            {(push.status === 'blocked' || push.error || keyUnavailable) && (
              <Button
                variant="outline"
                disabled={push.busy || key.isFetching}
                onClick={() => {
                  void push.refresh(true);
                  if (keyUnavailable) void key.refetch();
                }}
              >
                {push.status === 'blocked' ? 'Check again' : 'Retry'}
              </Button>
            )}
          </div>
        )}
      </CardContent>
    </Card>
  );
}
