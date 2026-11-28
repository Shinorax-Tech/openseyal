import { Link } from 'react-router-dom';

export function AccessDenied() {
  return (
    <div
      role="alert"
      className="flex flex-1 flex-col items-center justify-center gap-3 p-8 text-center"
    >
      <h1 className="text-lg font-semibold">You don’t have access to this page</h1>
      <p className="text-sm text-muted-foreground">
        Contact your administrator if you need access.
      </p>
      <Link to="/dashboard" className="text-sm text-primary underline">
        Back to dashboard
      </Link>
    </div>
  );
}
