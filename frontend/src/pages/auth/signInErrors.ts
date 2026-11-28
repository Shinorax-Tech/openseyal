function errorDetails(error: unknown): Record<string, unknown> | undefined {
  if (!error || typeof error !== 'object') return;
  if ('errors' in error && Array.isArray(error.errors)) {
    return errorDetails(error.errors[0]);
  }
  return error as Record<string, unknown>;
}

export function signInErrorMessage(
  error: unknown,
  fallback: string,
  passwordStrategies?: readonly string[],
): string {
  const details = errorDetails(error);
  if (details?.code === 'strategy_for_user_invalid' && passwordStrategies) {
    const alternatives: string[] = [];
    if (passwordStrategies.includes('oauth_google')) alternatives.push('continue with Google');
    if (passwordStrategies.includes('reset_password_email_code')) {
      alternatives.push('use “Forgot password?” to reset your password');
    }
    return alternatives.length
      ? `Password sign-in isn't available for this account. You can ${alternatives.join(' or ')}.`
      : 'Password sign-in isn’t available for this account. Use the method you signed up with.';
  }
  for (const message of [details?.longMessage, details?.long_message, details?.message]) {
    if (typeof message === 'string' && message.trim()) return message;
  }
  return fallback;
}
