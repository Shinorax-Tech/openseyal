import { NumberInput } from '@/components/common/NumberInput';
import { Label } from '@/components/ui/label';
import type { SeyalDomainEntitiesOnboardingOfferComponent as Component } from '@/api/models';
import { SeyalDomainEnumsPayslipLineItemType } from '@/api/models';
import { SearchSelect } from '@/components/common/SearchSelect';
import { OptionSelect } from '@/components/employees/onboarding/OptionSelect';
import { Button } from '@/components/ui/button';
import { getFieldOptions } from '@/schema';
import { GridifyQueryBuilder, ConditionalOperator } from '@/lib/gridify';
import { seyalFeaturesCoreHRPreOnboardingGetOnboardingCompensationOptionsEndpoint as compensationOptions } from '@/api/endpoints/core-hr/core-hr';
export function CompensationEditor({
  value,
  onChange,
  branchId,
  departmentId,
  allowAdd,
  componentNames,
}: {
  value: Component[];
  onChange: (v: Component[]) => void;
  branchId: string;
  departmentId: string;
  allowAdd: boolean;
  componentNames: Record<string, string>;
}) {
  return (
    <section className="space-y-3 border-t pt-5">
      <h3 className="font-medium">Payroll components (optional)</h3>
      {value.map((line, i) => {
        const set = (patch: Partial<Component>) =>
          onChange(value.map((r, j) => (i === j ? { ...r, ...patch } : r)));
        return (
          <div
            key={i}
            className="grid items-end gap-4 rounded-lg border p-4 sm:grid-cols-2 lg:grid-cols-4"
          >
            <OptionSelect
              label="Component category"
              value={line.componentType}
              options={[
                SeyalDomainEnumsPayslipLineItemType.Earning,
                SeyalDomainEnumsPayslipLineItemType.Deduction,
              ].map((v) => ({ value: v, label: v }))}
              onChange={(v) =>
                set({
                  componentType: v as Component['componentType'],
                  componentId: '',
                  calculationType: 'FlatAmount',
                })
              }
            />
            <div className="flex min-w-0 flex-col gap-1.5">
              <Label id={`salary-component-${i}`} className="text-xs leading-4 font-medium">
                Salary component
              </Label>
              <SearchSelect
                aria-labelledby={`salary-component-${i}`}
                aria-label="Salary component"
                placeholder="Salary component"
                value={line.componentId}
                initialOption={
                  componentNames[line.componentId]
                    ? { value: line.componentId, label: componentNames[line.componentId] }
                    : null
                }
                disabled={!allowAdd}
                loadOptions={async (search, signal) => {
                  const query = new GridifyQueryBuilder();
                  if (search)
                    query.addCondition('name', ConditionalOperator.Contains, search, false);
                  const response = await compensationOptions(
                    {
                      ...query.setPage(1).setPageSize(30).build(),
                      branchId,
                      departmentId,
                      componentType: line.componentType,
                      page: 1,
                      pageSize: 30,
                    },
                    undefined,
                    signal,
                  );
                  return (response.components?.data ?? []).map((component) => ({
                    value: component.id!,
                    label: component.name ?? 'Component',
                  }));
                }}
                onValueChange={(v) => set({ componentId: v ?? '' })}
              />
            </div>
            <OptionSelect
              label="Calculation"
              value={line.calculationType}
              options={getFieldOptions('EarningComponents', 'valueType').filter(
                (o) => line.componentType !== 'Deduction' || o.value === 'FlatAmount',
              )}
              onChange={(v) => set({ calculationType: v as Component['calculationType'] })}
            />
            <Label className="flex min-w-0 flex-col items-stretch gap-1.5 text-xs leading-4 font-medium">
              Amount or percentage
              <NumberInput
                required
                min={0}
                step="any"
                value={line.value}
                onChange={(e) => set({ value: Number(e.target.value) })}
              />
            </Label>
            <Button
              type="button"
              variant="ghost"
              className="justify-self-end sm:col-span-2 lg:col-span-4"
              onClick={() => onChange(value.filter((_, j) => i !== j))}
            >
              Remove component
            </Button>
          </div>
        );
      })}
      <Button
        variant="outline"
        type="button"
        disabled={!allowAdd || !branchId || !departmentId}
        onClick={() =>
          onChange([
            ...value,
            { componentId: '', componentType: 'Earning', calculationType: 'FlatAmount', value: 0 },
          ])
        }
      >
        Add salary component
      </Button>
    </section>
  );
}
