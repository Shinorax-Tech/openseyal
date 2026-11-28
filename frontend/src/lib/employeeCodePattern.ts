/**
 * Employee Code Pattern Engine
 * Supports tokens: {BRANCH_CODE}, {COMPANY_CODE}, {COMPANY_NAME:N}, {YYYY}, {YY}, {MM}, {SEQ}, {SEQ:N}
 */

export interface CodePatternContext {
  branchCode?: string;
  organizationCode?: string;
  organizationName?: string;
  date?: Date;
  sampleSeq?: number;
}

export const COMMON_PATTERN_TOKENS = [
  { token: '{BRANCH_CODE}', label: 'Branch Code', description: 'e.g. NYC, LON' },
  { token: '{YYYY}', label: 'Full Year', description: 'e.g. 2026' },
  { token: '{YY}', label: '2-Digit Year', description: 'e.g. 26' },
  { token: '{MM}', label: '2-Digit Month', description: 'e.g. 09' },
  { token: '{COMPANY_CODE}', label: 'Organization Code', description: 'e.g. CORP' },
  { token: '{COMPANY_NAME}', label: 'Organization Name (4 chars)', description: 'e.g. ACME' },
  { token: '{SEQ:4}', label: 'Padded Sequence', description: 'e.g. 0001' },
  { token: '{SEQ:5}', label: '5-Digit Seq', description: 'e.g. 00001' },
];

/**
 * Live preview evaluation for employee code patterns.
 */
export function evaluateCodePatternPreview(
  pattern: string,
  context: CodePatternContext = {},
): string {
  if (!pattern || !pattern.trim()) {
    return '';
  }

  const date = context.date || new Date();
  const yyyy = date.getFullYear().toString();
  const yy = yyyy.slice(-2);
  const mm = String(date.getMonth() + 1).padStart(2, '0');
  const branchCode = (context.branchCode || 'NYC').toUpperCase();
  const organizationCode = (context.organizationCode || 'CORP').toUpperCase();
  const rawOrganizationName = context.organizationName || context.organizationCode || 'CORP';
  const cleanOrganizationName = rawOrganizationName.replace(/[^a-zA-Z0-9]/g, '').toUpperCase();
  const seq = context.sampleSeq ?? 1;

  let result = pattern;
  result = result.replace(/{BRANCH_CODE}/gi, branchCode);
  result = result.replace(/{COMPANY_CODE}/gi, organizationCode);
  result = result.replace(/{COMPANY_NAME(?::(\d+))?}/gi, (_, len) => {
    const l = len ? parseInt(len, 10) : 4;
    return cleanOrganizationName.slice(0, l);
  });
  result = result.replace(/{YYYY}/gi, yyyy);
  result = result.replace(/{YY}/gi, yy);
  result = result.replace(/{MM}/gi, mm);
  result = result.replace(/{SEQ(?::(\d+))?}/gi, (_, pad) => {
    const padding = pad ? parseInt(pad, 10) : 4;
    return String(seq).padStart(padding, '0');
  });

  return result;
}

/**
 * Validates employee code pattern according to backend invariant rules.
 * Requires at least {SEQ} or {SEQ:N} for uniqueness.
 */
export function validateCodePattern(pattern: string): { valid: boolean; error?: string } {
  if (!pattern || !pattern.trim()) {
    return { valid: false, error: 'Employee code pattern is required.' };
  }

  if (!/{SEQ(?::\d+)?}/i.test(pattern)) {
    return {
      valid: false,
      error: 'Pattern must contain a sequential counter token such as {SEQ} or {SEQ:4}.',
    };
  }

  return { valid: true };
}
