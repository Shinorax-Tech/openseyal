import { ReactNode } from 'react';
import { ShieldCheck, Users, Clock } from '@/components/ui/icons';
import { Card, CardHeader, CardTitle, CardDescription, CardContent } from '@/components/ui/card';
import { Badge } from '@/components/ui/badge';

interface AuthLayoutProps {
  children: ReactNode;
  title: string;
  subtitle: string;
}

export function AuthLayout({ children, title, subtitle }: Readonly<AuthLayoutProps>) {
  return (
    <div className="flex min-h-screen flex-col bg-linear-to-br from-background via-background to-muted/40 text-foreground transition-colors lg:flex-row">
      {/* Left Branding Panel */}
      <div className="relative hidden flex-col justify-between overflow-hidden border-r border-sidebar-border bg-sidebar p-12 text-sidebar-foreground lg:flex lg:w-1/2">
        {/* Ambient Gradient Glows */}
        <div className="pointer-events-none absolute -top-32 -left-32 h-96 w-96 rounded-full bg-primary/15 blur-3xl" />
        <div className="pointer-events-none absolute -right-32 -bottom-32 h-96 w-96 rounded-full bg-primary/10 blur-3xl" />

        <div className="relative z-10 flex items-center justify-between">
          <div className="flex items-center gap-3">
            <div className="flex h-10 w-10 items-center justify-center rounded-xl bg-linear-to-tr from-primary to-primary/80 text-lg font-bold text-primary-foreground shadow-md ring-1 ring-white/10">
              S
            </div>
            <span className="font-serif text-xl font-bold tracking-tight text-sidebar-foreground">
              Seyal HRMS
            </span>
          </div>
          <Badge
            variant="outline"
            className="gap-1 border-sidebar-border bg-sidebar-accent/50 px-2.5 py-1 text-[11px] text-sidebar-foreground/80"
          >
            <ShieldCheck className="h-3 w-3 text-primary" />
            <span>Enterprise Edition</span>
          </Badge>
        </div>

        <div className="relative z-10 max-w-lg space-y-6">
          <h1 className="font-serif text-4xl leading-tight font-bold tracking-tight text-sidebar-foreground">
            Modern Workforce Management Built for Scale.
          </h1>
          <p className="font-sans text-sm leading-relaxed text-sidebar-foreground/70">
            Automate onboarding, employee directories, attendance, leave approvals, and payroll with
            enterprise-grade security and precision.
          </p>

          <div className="space-y-3.5 border-t border-sidebar-border pt-6">
            <div className="flex items-center gap-3 text-xs text-sidebar-foreground/80">
              <div className="flex h-6 w-6 shrink-0 items-center justify-center rounded-lg bg-primary/10 text-primary">
                <ShieldCheck className="h-4 w-4" />
              </div>
              <span>Role-Based Access Control & Permission Matrix</span>
            </div>
            <div className="flex items-center gap-3 text-xs text-sidebar-foreground/80">
              <div className="flex h-6 w-6 shrink-0 items-center justify-center rounded-lg bg-primary/10 text-primary">
                <Users className="h-4 w-4" />
              </div>
              <span>Automated Employee ID Counter & Organization Management</span>
            </div>
            <div className="flex items-center gap-3 text-xs text-sidebar-foreground/80">
              <div className="flex h-6 w-6 shrink-0 items-center justify-center rounded-lg bg-primary/10 text-primary">
                <Clock className="h-4 w-4" />
              </div>
              <span>Real-time Attendance, Leave Approvals & Payroll Tracking</span>
            </div>
          </div>
        </div>

        <div className="relative z-10 text-xs text-sidebar-foreground/50">
          © 2026 Seyal HRMS Inc. All rights reserved.
        </div>
      </div>

      {/* Right Form Panel */}
      <div className="relative flex flex-1 flex-col items-center justify-center p-6 sm:p-12">
        {/* Mobile Header */}
        <div className="mb-6 flex items-center gap-2.5 lg:hidden">
          <div className="flex h-9 w-9 items-center justify-center rounded-xl bg-linear-to-tr from-primary to-primary/80 text-base font-bold text-primary-foreground shadow-xs">
            S
          </div>
          <span className="font-serif text-lg font-bold tracking-tight text-foreground">
            Seyal HRMS
          </span>
        </div>

        <Card className="w-full max-w-md border-border bg-card p-2 shadow-xl sm:p-4">
          <CardHeader className="space-y-1.5 pb-4">
            <CardTitle className="font-serif text-2xl font-bold tracking-tight text-foreground">
              {title}
            </CardTitle>
            <CardDescription className="text-xs text-muted-foreground">{subtitle}</CardDescription>
          </CardHeader>
          <CardContent className="pt-0">{children}</CardContent>
        </Card>
      </div>
    </div>
  );
}
