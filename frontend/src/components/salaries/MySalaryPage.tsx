import { useSeyalFeaturesPayrollSalariesGetMySalaryEndpoint as useMySalary } from '@/api/endpoints/salaries-compensation/salaries-compensation';
import { PageHeader } from '@/components/common/PageHeader';
import { getErrorStatus } from '@/lib/errorUtils';
import { SalaryDetails } from './SalaryDetails';

export function MySalaryPage() {
  const query = useMySalary({ query: { retry: false } });
  return (
    <div className="flex flex-col gap-6">
      <PageHeader title="My Salary" />
      {query.isPending ? (
        <p className="text-sm text-muted-foreground">Loading salary…</p>
      ) : query.isError ? (
        <p
          role="alert"
          className={
            getErrorStatus(query.error) === 404
              ? 'text-sm text-muted-foreground'
              : 'text-sm text-destructive'
          }
        >
          {getErrorStatus(query.error) === 404 ? 'No salary found.' : 'Could not load salary.'}
        </p>
      ) : (
        query.data && (
          <div className="rounded-xl border bg-card p-5">
            <SalaryDetails salary={query.data} showEmployee={false} />
          </div>
        )
      )}
    </div>
  );
}
