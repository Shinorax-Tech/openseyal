import { ReactNode } from 'react';
import { useAuth } from '@clerk/react';
import { Navigate, useLocation } from 'react-router-dom';
import { Loader2 } from '@/components/ui/icons';
import { useSeyalFeaturesIdentityProfileGetMeEndpoint } from '../../api/endpoints/identity-access/identity-access';
import { canAccessScreen, screenPolicy } from '@/lib/access/screens';
import { AccessDenied } from './AccessDenied';
import { WorkspaceAccessSync } from './WorkspaceAccessSync';
import { WorkspaceBootstrap, WorkspaceAccessError } from './WorkspaceBootstrap';

interface ProtectedRouteProps {
  children?: ReactNode;
}

export function ProtectedRoute({ children }: Readonly<ProtectedRouteProps>) {
  const { isLoaded, isSignedIn } = useAuth();
  const location = useLocation();

  // 1. Clerk session loading
  if (!isLoaded) {
    return (
      <div className="flex min-h-screen flex-col items-center justify-center bg-background">
        <Loader2 className="mb-3 h-8 w-8 animate-spin text-primary" />
        <p className="text-xs font-medium text-muted-foreground">Loading session...</p>
      </div>
    );
  }

  // 2. Unauthenticated -> Redirect to sign-in
  if (!isSignedIn) {
    return <Navigate to="/sign-in" state={{ from: location }} replace />;
  }

  return (
    <WorkspaceBootstrap>
      <WorkspaceRoute>{children}</WorkspaceRoute>
    </WorkspaceBootstrap>
  );
}

function WorkspaceRoute({ children }: Readonly<ProtectedRouteProps>) {
  const location = useLocation();
  const {
    data: profile,
    isLoading: profileLoading,
    isError: profileError,
    refetch: refetchProfile,
  } = useSeyalFeaturesIdentityProfileGetMeEndpoint({
    query: {
      retry: false,
    },
  });

  // 3. Backend profile loading
  if (profileLoading) {
    return (
      <div className="flex min-h-screen flex-col items-center justify-center bg-background">
        <Loader2 className="mb-3 h-8 w-8 animate-spin text-primary" />
        <p className="text-xs font-medium text-muted-foreground">Verifying workspace access...</p>
      </div>
    );
  }

  if (profileError || !profile) {
    return <WorkspaceAccessError onRetry={() => void refetchProfile()} />;
  }

  const policy = screenPolicy(location.pathname);
  const permitted = Boolean(policy && canAccessScreen(location.pathname, profile));
  return <WorkspaceAccessSync>{permitted ? children : <AccessDenied />}</WorkspaceAccessSync>;
}
