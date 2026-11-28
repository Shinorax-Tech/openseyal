import { useState, useEffect, useRef, FormEvent } from 'react';
import { useAuth, useSignUp } from '@clerk/react';
import { Navigate, useNavigate, useSearchParams, Link } from 'react-router-dom';
import {
  Lock,
  Mail,
  User,
  Eye,
  EyeOff,
  AlertCircle,
  KeyRound,
  CheckCircle2,
  Loader2,
} from '@/components/ui/icons';
import { AuthLayout } from './AuthLayout';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Button } from '@/components/ui/button';
import { Alert, AlertDescription } from '@/components/ui/alert';

function errorMessage(error: unknown, fallback: string) {
  if (error && typeof error === 'object' && 'longMessage' in error) {
    const message = error.longMessage;
    if (typeof message === 'string') return message;
  }
  if (error instanceof Error) return error.message;
  return fallback;
}

export function CustomSignUpPage() {
  const { isLoaded } = useAuth();
  const { signUp, fetchStatus } = useSignUp();
  const navigate = useNavigate();
  const [searchParams] = useSearchParams();
  const ticket = searchParams.get('__clerk_ticket') || searchParams.get('ticket');
  const isSsoCompletion = searchParams.get('sso') === '1';

  const [verifying, setVerifying] = useState(false);
  const [firstName, setFirstName] = useState('');
  const [lastName, setLastName] = useState('');
  const [emailAddress, setEmailAddress] = useState('');
  const [password, setPassword] = useState('');
  const [showPassword, setShowPassword] = useState(false);
  const [code, setCode] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [ticketLoaded, setTicketLoaded] = useState(false);
  const initializedTicket = useRef<string | null>(null);
  const isSubmitting = fetchStatus === 'fetching';

  const finishSignUp = async () => {
    const { error: finalizeError } = await signUp.finalize({
      navigate: ({ decorateUrl }) => {
        const destination = decorateUrl('/dashboard');
        if (destination.startsWith('http')) window.location.href = destination;
        else navigate(destination);
      },
    });
    if (finalizeError) throw finalizeError;
  };

  useEffect(() => {
    if (!isLoaded || !ticket || initializedTicket.current === ticket) return;
    initializedTicket.current = ticket;
    const initializeInvitation = async () => {
      try {
        const result = await signUp.ticket({ ticket });
        if (result.error) {
          const message = errorMessage(result.error, 'Invalid or expired invitation link.');
          const errorCode =
            result.error && typeof result.error === 'object' && 'code' in result.error
              ? result.error.code
              : undefined;
          if (
            errorCode === 'form_identifier_exists' ||
            /already exists|identifier exists/i.test(message)
          ) {
            navigate(`/sign-in?__clerk_ticket=${encodeURIComponent(ticket)}&invite=existing`);
          } else {
            setError(message);
          }
          return;
        }
        setTicketLoaded(true);
      } catch (err) {
        setError(errorMessage(err, 'Invalid or expired invitation link.'));
      }
    };
    void initializeInvitation();
  }, [isLoaded, signUp, ticket, navigate]);

  useEffect(() => {
    if (!ticket || !ticketLoaded) return;
    setEmailAddress(signUp.emailAddress || '');
  }, [signUp, ticket, ticketLoaded]);

  useEffect(() => {
    if (!isLoaded || !isSsoCompletion) return;
    setFirstName(signUp.firstName || '');
    setLastName(signUp.lastName || '');
    setEmailAddress(signUp.emailAddress || '');
  }, [isLoaded, isSsoCompletion, signUp]);

  const handleGoogleSignUp = async () => {
    setError(null);
    try {
      const result = await signUp.sso({
        strategy: 'oauth_google',
        redirectUrl: '/dashboard',
        redirectCallbackUrl: '/sso-callback',
      });
      if (result.error) throw result.error;
    } catch (err) {
      setError(errorMessage(err, 'Unable to continue with Google.'));
    }
  };

  const handleSignUp = async (event: FormEvent) => {
    event.preventDefault();
    setError(null);
    try {
      if (isSsoCompletion) {
        const updated = await signUp.update(
          ticket ? { emailAddress } : { firstName, lastName, emailAddress },
        );
        if (updated.error) throw updated.error;
      } else if (ticket) {
        const passwordResult = await signUp.password({ password });
        if (passwordResult.error) throw passwordResult.error;
      } else {
        const result = await signUp.password({ emailAddress, password, firstName, lastName });
        if (result.error) throw result.error;
      }

      if (signUp.status === 'complete') {
        await finishSignUp();
      } else if (!ticket && signUp.unverifiedFields.includes('email_address')) {
        const sent = await signUp.verifications.sendEmailCode();
        if (sent.error) throw sent.error;
        setVerifying(true);
      } else if (signUp.status === 'missing_requirements') {
        setError('Please complete the required account details.');
      } else {
        setVerifying(true);
      }
    } catch (err) {
      setError(errorMessage(err, 'Failed to create account.'));
    }
  };

  const handleVerifyEmail = async (event: FormEvent) => {
    event.preventDefault();
    setError(null);
    try {
      const result = await signUp.verifications.verifyEmailCode({ code });
      if (result.error) throw result.error;
      if (signUp.status === 'complete') await finishSignUp();
      else setError('Verification is incomplete. Please check the code.');
    } catch (err) {
      setError(errorMessage(err, 'Invalid verification code.'));
    }
  };

  if (!ticket && !isSsoCompletion) return <Navigate to="/sign-in" replace />;

  return (
    <AuthLayout
      title={
        verifying ? 'Verify your email' : ticket ? 'Accept your invitation' : 'Create your account'
      }
      subtitle={
        verifying
          ? `We sent a verification code to ${emailAddress}`
          : ticket
            ? 'Set your password to join your workspace'
            : 'Get started with your enterprise HRMS workspace'
      }
    >
      {error && (
        <Alert variant="destructive" className="mb-4">
          <AlertCircle className="size-4" />
          <AlertDescription>{error}</AlertDescription>
        </Alert>
      )}

      {!verifying && !ticket && (
        <>
          <Button
            type="button"
            variant="outline"
            onClick={handleGoogleSignUp}
            disabled={!isLoaded || isSubmitting}
            className="mb-4 h-9 w-full cursor-pointer gap-2.5 font-semibold text-foreground shadow-xs"
          >
            <GoogleMark />
            <span>Continue with Google</span>
          </Button>
          <div className="relative my-4 flex items-center justify-center">
            <div className="w-full border-t border-border" />
            <span className="absolute bg-card px-3 text-[11px] font-medium tracking-wider text-muted-foreground uppercase">
              or email
            </span>
          </div>
        </>
      )}

      <form onSubmit={verifying ? handleVerifyEmail : handleSignUp} className="space-y-3.5">
        {!verifying && (
          <>
            {!ticket && (
              <div className="grid grid-cols-2 gap-3">
                <div className="space-y-1.5">
                  <Label htmlFor="firstName" className="text-xs font-semibold text-foreground">
                    First Name
                  </Label>
                  <div className="relative">
                    <User className="absolute top-2.5 left-3 h-4 w-4 text-muted-foreground" />
                    <Input
                      id="firstName"
                      value={firstName}
                      onChange={(event) => setFirstName(event.target.value)}
                      placeholder="Jane"
                      required
                      className="h-9 pl-9"
                    />
                  </div>
                </div>
                <div className="space-y-1.5">
                  <Label htmlFor="lastName" className="text-xs font-semibold text-foreground">
                    Last Name
                  </Label>
                  <Input
                    id="lastName"
                    value={lastName}
                    onChange={(event) => setLastName(event.target.value)}
                    placeholder="Doe"
                    required
                    className="h-9"
                  />
                </div>
              </div>
            )}

            <div className="space-y-1.5">
              <div className="flex items-center justify-between">
                <Label htmlFor="workEmail" className="text-xs font-semibold text-foreground">
                  Work Email
                </Label>
              </div>
              {ticket && emailAddress ? (
                <div className="flex h-9 items-center gap-2.5 rounded-md border border-input bg-muted/40 px-3 text-sm text-muted-foreground">
                  <Mail className="h-4 w-4 shrink-0" />
                  <span>{emailAddress}</span>
                </div>
              ) : (
                <div className="relative">
                  <Mail className="absolute top-2.5 left-3 h-4 w-4 text-muted-foreground" />
                  <Input
                    id="workEmail"
                    type="email"
                    value={emailAddress}
                    onChange={(event) => setEmailAddress(event.target.value)}
                    placeholder="jane.doe@organization.com"
                    required
                    className="h-9 pl-9"
                  />
                </div>
              )}
            </div>

            <div className="space-y-1.5">
              <Label htmlFor="signupPassword" className="text-xs font-semibold text-foreground">
                {isSsoCompletion
                  ? 'Password (optional)'
                  : ticket
                    ? 'Set Account Password'
                    : 'Password'}
              </Label>
              <div className="relative">
                <Lock className="absolute top-2.5 left-3 h-4 w-4 text-muted-foreground" />
                <Input
                  id="signupPassword"
                  type={showPassword ? 'text' : 'password'}
                  value={password}
                  onChange={(event) => setPassword(event.target.value)}
                  placeholder="••••••••"
                  required={!isSsoCompletion}
                  minLength={8}
                  className="h-9 pr-9 pl-9"
                />
                <button
                  type="button"
                  onClick={() => setShowPassword(!showPassword)}
                  className="absolute top-2 right-2.5 cursor-pointer p-0.5 text-muted-foreground transition-colors hover:text-foreground"
                  aria-label={showPassword ? 'Hide password' : 'Show password'}
                >
                  {showPassword ? <EyeOff className="h-4 w-4" /> : <Eye className="h-4 w-4" />}
                </button>
              </div>
            </div>
            <div id="clerk-captcha" />
          </>
        )}

        {verifying && (
          <div className="space-y-1.5">
            <Label htmlFor="verificationCode" className="text-xs font-semibold text-foreground">
              Verification Code
            </Label>
            <div className="relative">
              <KeyRound className="absolute top-2.5 left-3 h-4 w-4 text-muted-foreground" />
              <Input
                id="verificationCode"
                value={code}
                onChange={(event) => setCode(event.target.value)}
                placeholder="Enter code"
                required
                autoFocus
                className="h-9 pl-9 text-center font-mono tracking-widest"
              />
            </div>
          </div>
        )}

        <Button
          type="submit"
          disabled={!isLoaded || isSubmitting || (Boolean(ticket) && !ticketLoaded)}
          className="mt-2 flex h-9 w-full cursor-pointer items-center justify-center gap-2 font-semibold shadow-xs"
        >
          {isSubmitting ? (
            <>
              <Loader2 className="h-4 w-4 animate-spin" />
              <span>Please wait...</span>
            </>
          ) : (
            <>
              <CheckCircle2 className="h-4 w-4" />
              <span>
                {verifying
                  ? 'Complete Registration'
                  : ticket
                    ? 'Accept & Join Workspace'
                    : 'Create Account'}
              </span>
            </>
          )}
        </Button>
      </form>

      <p className="mt-5 text-center text-xs text-muted-foreground">
        {verifying ? 'Already verified? ' : 'Already have an account? '}
        <Link
          to={ticket ? `/sign-in?__clerk_ticket=${encodeURIComponent(ticket)}` : '/sign-in'}
          className="font-semibold text-primary hover:underline"
        >
          Sign in
        </Link>
      </p>
    </AuthLayout>
  );
}

function GoogleMark() {
  return (
    <svg className="h-4 w-4" viewBox="0 0 24 24" aria-hidden="true">
      <path
        fill="#4285F4"
        d="M22.56 12.25c0-.78-.07-1.53-.2-2.25H12v4.26h5.92c-.18 1-.78 1.85-1.63 2.45v2.7h2.64c1.55-1.43 2.63-3.54 2.63-7.16z"
      />
      <path
        fill="#34A853"
        d="M12 23c2.97 0 5.46-.98 7.28-2.66l-2.64-2.7c-.98.66-2.23 1.06-3.64 1.06-2.86 0-5.29-1.93-6.16-4.53H4.18v2.84C5.99 20.53 8.7 23 12 23z"
      />
      <path
        fill="#FBBC05"
        d="M5.84 14.17c-.22-.66-.35-1.36-.35-2.17s.13-1.51.35-2.17V7.01H4.18C3.42 8.45 3 10.17 3 12s.42 3.55 1.18 4.99l2.66-2.82z"
      />
      <path
        fill="#EA4335"
        d="M12 5.38c1.62 0 3.06.56 4.21 1.64l3.15-3.15C17.45 2.09 14.97 1 12 1 8.7 1 5.99 3.47 4.18 7.01l2.66 2.82c.87-2.6 3.3-4.45 6.16-4.45z"
      />
    </svg>
  );
}
