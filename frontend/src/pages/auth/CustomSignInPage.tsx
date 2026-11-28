import { useState, useEffect, type FormEvent } from 'react';
import { useNavigate, useSearchParams } from 'react-router-dom';
import {
  Lock,
  Mail,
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
import { useSignInFlow } from './useSignInFlow';

export function CustomSignInPage() {
  const navigate = useNavigate();
  const [searchParams] = useSearchParams();
  const ticket = searchParams.get('__clerk_ticket') || searchParams.get('ticket');
  const isSsoCompletion = searchParams.get('sso') === '1';
  const existingInviteAccount = searchParams.get('invite') === 'existing';

  const flow = useSignInFlow(ticket, isSsoCompletion);
  const { state, isLoaded, error, busy: isSubmitting } = flow;
  const step =
    state.status === 'mfa_challenge' || state.status === 'submitting_mfa'
      ? 'mfa'
      : state.status === 'reset_code'
        ? 'reset-code'
        : state.status === 'new_password'
          ? 'new-password'
          : 'credentials';
  const factorStrategy =
    state.status === 'mfa_challenge' || state.status === 'submitting_mfa' ? state.strategy : null;
  const isStartingGoogle = state.status === 'oauth_redirect';
  const [emailAddress, setEmailAddress] = useState('');
  const [password, setPassword] = useState('');
  const [code, setCode] = useState('');
  const [showPassword, setShowPassword] = useState(false);
  useEffect(() => {
    if (!ticket || existingInviteAccount) return;
    const query = new URLSearchParams(searchParams);
    navigate(`/sign-up?${query.toString()}`, { replace: true });
  }, [ticket, existingInviteAccount, navigate, searchParams]);

  const handleSubmit = (event: FormEvent) => {
    event.preventDefault();
    if (step === 'mfa') void flow.verifyMfa(code);
    else if (step === 'reset-code') void flow.verifyReset(code);
    else if (step === 'new-password') void flow.newPassword(password);
    else void flow.password(emailAddress, password);
  };

  const title =
    step === 'mfa'
      ? 'Verify your identity'
      : step.startsWith('reset') || step === 'new-password'
        ? 'Reset your password'
        : 'Sign in to Seyal HRMS';
  const subtitle =
    step === 'mfa'
      ? `Enter the code for ${factorStrategy?.replace('_', ' ')} verification`
      : step === 'reset-code'
        ? `Enter the reset code sent to ${emailAddress}`
        : step === 'new-password'
          ? 'Choose a new password for your account'
          : ticket
            ? 'Sign in with your existing account to accept your invitation'
            : 'Sign in to access your dashboard and manage operations';

  if (
    state.status === 'complete' ||
    (state.status === 'submitting_credentials' && state.operation === 'sso')
  ) {
    return (
      <AuthLayout title="Completing sign in" subtitle="Securing your session…">
        <div role="status" className="flex justify-center py-6">
          <Loader2 className="size-5 animate-spin" />
        </div>
      </AuthLayout>
    );
  }

  return (
    <AuthLayout title={title} subtitle={subtitle}>
      {error && (
        <Alert variant="destructive" className="mb-4">
          <AlertCircle className="size-4" />
          <AlertDescription>{error}</AlertDescription>
        </Alert>
      )}

      {step === 'credentials' && !ticket && (
        <>
          <Button
            type="button"
            variant="outline"
            onClick={() => void flow.google()}
            disabled={!isLoaded || isSubmitting}
            className="mb-4 h-9 w-full cursor-pointer gap-2.5 font-semibold text-foreground shadow-xs"
          >
            {isStartingGoogle ? <Loader2 className="size-4 animate-spin" /> : <GoogleMark />}
            <span>{isStartingGoogle ? 'Connecting to Google...' : 'Continue with Google'}</span>
          </Button>
          <div className="relative my-4 flex items-center justify-center">
            <div className="w-full border-t border-border" />
            <span className="absolute bg-card px-3 text-[11px] font-medium tracking-wider text-muted-foreground uppercase">
              or email
            </span>
          </div>
        </>
      )}

      <form onSubmit={handleSubmit} className="space-y-4">
        <fieldset disabled={!isLoaded || isSubmitting} className="space-y-4">
          {(step === 'credentials' || step === 'reset-code') && (
            <div className="space-y-1.5">
              <Label htmlFor="email" className="text-xs font-semibold text-foreground">
                Work Email
              </Label>
              <div className="relative">
                <Mail className="absolute top-2.5 left-3 h-4 w-4 text-muted-foreground" />
                <Input
                  id="email"
                  type="email"
                  readOnly={step === 'reset-code'}
                  value={emailAddress}
                  onChange={(event) => setEmailAddress(event.target.value)}
                  placeholder="name@organization.com"
                  required
                  className="h-9 pl-9"
                />
              </div>
            </div>
          )}

          {step === 'credentials' && (!ticket || existingInviteAccount) && (
            <>
              <PasswordField
                value={password}
                onChange={setPassword}
                show={showPassword}
                onToggle={() => setShowPassword(!showPassword)}
              />
              <div id="clerk-captcha" />
              {!ticket && (
                <button
                  type="button"
                  onClick={() => void flow.reset(emailAddress)}
                  disabled={!emailAddress || isSubmitting}
                  className="text-xs font-semibold text-primary hover:underline"
                >
                  Forgot password?
                </button>
              )}
            </>
          )}

          {(step === 'mfa' || step === 'reset-code') && (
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

          {step === 'new-password' && (
            <PasswordField
              value={password}
              onChange={setPassword}
              show={showPassword}
              onToggle={() => setShowPassword(!showPassword)}
              label="New Password"
            />
          )}

          <Button
            type="submit"
            disabled={!isLoaded || isSubmitting}
            className="flex h-9 w-full cursor-pointer items-center justify-center gap-2 font-semibold shadow-xs"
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
                  {step === 'mfa'
                    ? 'Verify & Sign In'
                    : step === 'reset-code'
                      ? 'Verify Code'
                      : step === 'new-password'
                        ? 'Update Password'
                        : 'Sign In'}
                </span>
              </>
            )}
          </Button>
        </fieldset>
      </form>

      {step !== 'credentials' && (
        <button
          type="button"
          disabled={isSubmitting}
          onClick={() => {
            flow.back();
            setCode('');
            setPassword('');
          }}
          className="mt-4 w-full text-center text-xs font-semibold text-primary hover:underline"
        >
          Back to sign in
        </button>
      )}
    </AuthLayout>
  );
}

function PasswordField({
  value,
  onChange,
  show,
  onToggle,
  label = 'Password',
}: {
  value: string;
  onChange: (value: string) => void;
  show: boolean;
  onToggle: () => void;
  label?: string;
}) {
  return (
    <div className="space-y-1.5">
      <Label htmlFor="password" className="text-xs font-semibold text-foreground">
        {label}
      </Label>
      <div className="relative">
        <Lock className="absolute top-2.5 left-3 h-4 w-4 text-muted-foreground" />
        <Input
          id="password"
          type={show ? 'text' : 'password'}
          value={value}
          onChange={(event) => onChange(event.target.value)}
          placeholder="••••••••"
          required
          className="h-9 pr-9 pl-9"
        />
        <button
          type="button"
          onClick={onToggle}
          className="absolute top-2 right-2.5 cursor-pointer p-0.5 text-muted-foreground transition-colors hover:text-foreground"
          aria-label={show ? 'Hide password' : 'Show password'}
        >
          {show ? <EyeOff className="h-4 w-4" /> : <Eye className="h-4 w-4" />}
        </button>
      </div>
    </div>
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
