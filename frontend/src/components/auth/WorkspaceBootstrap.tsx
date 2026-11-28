import type { ReactNode } from 'react';
import { useAuth, useClerk } from '@clerk/react';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { Loader2 } from '@/components/ui/icons';
import { Button } from '@/components/ui/button';
import { workspaceBootstrapOptions } from '@/lib/workspaceBootstrap';
import { SeyalInfrastructureAuthenticationIdentityBootstrapStatus as BootstrapStatus } from '@/api/models/seyalInfrastructureAuthenticationIdentityBootstrapStatus';

export function WorkspaceBootstrap({ children }: { children: ReactNode }) {
  return <SessionBootstrap>{children}</SessionBootstrap>;
}

function SessionBootstrap({ children }: { children: ReactNode }) {
  const { sessionId } = useAuth();
  const queryClient = useQueryClient();
  const bootstrap = useQuery(workspaceBootstrapOptions(queryClient, sessionId));

  if (bootstrap.isPending || bootstrap.isFetching) {
    return (
      <div
        role="status"
        className="flex min-h-screen flex-col items-center justify-center bg-background"
      >
        <Loader2 className="mb-3 h-8 w-8 animate-spin text-primary" />
        <p className="text-xs font-medium text-muted-foreground">Preparing your workspace...</p>
      </div>
    );
  }

  if (bootstrap.isError || bootstrap.data.status !== BootstrapStatus.Ready) {
    return (
      <WorkspaceAccessError
        workspaceUnprovisioned={bootstrap.data?.status === BootstrapStatus.WorkspaceUnprovisioned}
        invitationUnavailable={bootstrap.data?.status === BootstrapStatus.InvitationUnavailable}
        onRetry={() => void bootstrap.refetch()}
      />
    );
  }

  return children;
}

export function WorkspaceAccessError({
  invitationUnavailable = false,
  workspaceUnprovisioned = false,
  onRetry,
}: {
  invitationUnavailable?: boolean;
  workspaceUnprovisioned?: boolean;
  onRetry: () => void;
}) {
  const { signOut } = useClerk();
  return (
    <div role="alert" className="flex min-h-screen items-center justify-center bg-background p-6">
      <div className="max-w-md space-y-4 text-center">
        <h1 className="text-xl font-semibold text-foreground">
          {invitationUnavailable
            ? 'Unable to join your workspace'
            : 'Unable to load your workspace'}
        </h1>
        <p className="text-sm text-muted-foreground">
          {invitationUnavailable
            ? 'Ask your administrator for an invitation to this workspace.'
            : workspaceUnprovisioned
              ? 'Ask your administrator to finish setting up this workspace.'
              : 'Please try again to continue.'}
        </p>
        <div className="flex justify-center gap-2">
          <Button onClick={onRetry}>Try again</Button>
          <Button variant="outline" onClick={() => void signOut({ redirectUrl: '/sign-in' })}>
            Sign out
          </Button>
        </div>
      </div>
    </div>
  );
}
