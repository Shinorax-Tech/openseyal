import { SeyalDomainEnumsCurrencyCode } from '@/api/models';
import { countryCodes } from '@/lib/countryCodes';
import type { SearchSelectOption } from '@/components/common/SearchSelect';

const countryNames = new Intl.DisplayNames(['en'], { type: 'region' });
const currencyNames = new Intl.DisplayNames(['en'], { type: 'currency' });

export const countryCodeOptions: SearchSelectOption[] = [...countryCodes]
  .map((code) => ({ value: code, label: `${countryNames.of(code) ?? code} (${code})` }))
  .sort((a, b) => a.label.localeCompare(b.label));

export const currencyCodeOptions: SearchSelectOption[] = Object.values(SeyalDomainEnumsCurrencyCode)
  .map((code) => ({ value: code, label: `${currencyNames.of(code) ?? code} (${code})` }))
  .sort((a, b) => a.value.localeCompare(b.value));
