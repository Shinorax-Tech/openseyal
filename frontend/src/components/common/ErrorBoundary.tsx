import { Component, type ErrorInfo, type ReactNode } from 'react';
import { AlertTriangle } from '@/components/ui/icons';
import { Button } from '@/components/ui/button';

interface ErrorBoundaryProps {
  children: ReactNode;
}

interface ErrorBoundaryState {
  hasError: boolean;
}

export class ErrorBoundary extends Component<ErrorBoundaryProps, ErrorBoundaryState> {
  state: ErrorBoundaryState = { hasError: false };

  static getDerivedStateFromError(): ErrorBoundaryState {
    return { hasError: true };
  }

  componentDidCatch(error: Error, info: ErrorInfo) {
    console.error('Application render error:', error, info.componentStack);
  }

  private retry = () => this.setState({ hasError: false });

  render() {
    if (this.state.hasError) {
      return (
        <main className="flex min-h-screen flex-col items-center justify-center px-6 text-center">
          <AlertTriangle className="size-10 text-destructive" />
          <h1 className="mt-4 text-xl font-semibold">Something went wrong</h1>
          <p className="mt-2 text-sm text-muted-foreground">
            Try again. If the problem continues, reload the page.
          </p>
          <Button className="mt-5" variant="outline" onClick={this.retry}>
            Try again
          </Button>
        </main>
      );
    }

    return this.props.children;
  }
}
