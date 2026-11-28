import { HandleSSOCallback } from '@clerk/react';
import { useNavigate } from 'react-router-dom';
import { Card, CardHeader, CardTitle, CardDescription, CardContent } from '@/components/ui/card';

export function SSOCallbackPage() {
  const navigate = useNavigate();

  return (
    <div className="flex min-h-screen items-center justify-center bg-linear-to-br from-background via-background to-muted/40 p-6 text-foreground">
      <Card className="w-full max-w-md border-border bg-card p-4 text-center shadow-xl sm:p-6">
        <CardHeader className="flex flex-col items-center pb-2">
          <div className="mb-4 flex h-12 w-12 items-center justify-center rounded-xl bg-linear-to-tr from-primary to-primary/80 text-xl font-bold text-primary-foreground shadow-md ring-1 ring-white/10">
            S
          </div>
          <CardTitle className="font-serif text-xl font-bold text-foreground">
            Completing Sign In...
          </CardTitle>
          <CardDescription className="mt-1.5 text-xs text-muted-foreground">
            Securing session with authentication provider...
          </CardDescription>
        </CardHeader>
        <CardContent className="pt-4">
          <HandleSSOCallback
            navigateToApp={({ decorateUrl }) => {
              const destination = decorateUrl('/dashboard');
              if (destination.startsWith('http')) {
                window.location.href = destination;
              } else {
                navigate(destination);
              }
            }}
            navigateToSignIn={() => navigate('/sign-in?sso=1')}
            navigateToSignUp={() => navigate('/sign-up?sso=1')}
          />
        </CardContent>
      </Card>
    </div>
  );
}
