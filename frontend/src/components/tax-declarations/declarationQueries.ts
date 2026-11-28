import type { QueryClient } from '@tanstack/react-query';
import { getSeyalFeaturesPayrollTaxDeclarationsGetTaxDeclarationsEndpointQueryKey as listKey } from '@/api/endpoints/tax-declarations-poi/tax-declarations-poi';
import {
  SeyalDomainEnumsInvestmentDeclarationStatus as Status,
  SeyalDomainEnumsSectionCategory as Section,
  type SeyalFeaturesPayrollTaxDeclarationsTaxDeclarationResponse as Declaration,
} from '@/api/models';
import { usePermissions } from '@/hooks/usePermissions';

export function sectionLabel(section?: Section) {
  if (!section) return '—';
  if (section === Section.Section24b) return 'Section 24(b)';
  if (section === Section.Section80Ccd1b) return 'Section 80CCD(1B)';
  if (section === Section.Section10_13A) return 'Section 10(13A)';
  return 'Section ' + section.slice('Section'.length).replaceAll('_', '/').toUpperCase();
}

export function refreshDeclarations(client: QueryClient) {
  const root = listKey()[0];
  return client.invalidateQueries({
    predicate: ({ queryKey: [path] }) =>
      typeof path === 'string' &&
      (path === root || path.startsWith(root + '/')) &&
      path !== root + '/form-requirements',
  });
}

export function useDeclarationReview() {
  const { check, scopeFor, profile } = usePermissions();
  const permission = 'tax_declarations.approve';
  const canReview = check(permission).allowed;
  const canAct = (row: Declaration) => {
    if (!canReview || !row.id || !row.concurrencyToken || row.deletedAt) return false;
    const decision = check(permission, row);
    return (
      decision.allowed ||
      (decision.status === 'unknown' && Boolean(scopeFor(permission)?.directReportsOnly))
    );
  };
  return {
    canReview,
    canApprove: (row: Declaration) =>
      row.status === Status.Submitted &&
      canAct(row) &&
      (row.employeeId !== profile?.employeeId || Boolean(scopeFor(permission)?.isGlobal)),
    canReject: (row: Declaration) =>
      (row.status === Status.Submitted || row.status === Status.Reviewed) && canAct(row),
  };
}
