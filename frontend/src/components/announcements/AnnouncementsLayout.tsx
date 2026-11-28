import { useEffect } from 'react';
import { Outlet } from 'react-router-dom';
import { useQueryClient } from '@tanstack/react-query';
import { useAnnouncementContext } from './shared';

export function AnnouncementsLayout() {
  const { scope, enabled } = useAnnouncementContext();
  const client = useQueryClient();
  useEffect(
    () => () => {
      void client.cancelQueries({ queryKey: scope });
      client.removeQueries({ queryKey: scope });
    },
    [client, scope],
  );
  return enabled ? <Outlet key={JSON.stringify(scope)} /> : null;
}
