import type { Dispatch, SetStateAction } from 'react';
import { Button } from '@/components/ui/button';
import { Label } from '@/components/ui/label';
import { Plus, Trash2 } from '@/components/ui/icons';
import { SearchSelect } from '@/components/common/SearchSelect';
import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import {
  SeyalDomainEntitiesSupervisorType,
  type SeyalFeaturesCoreHRInvitationsOnboardingSupervisorInput as Supervisor,
} from '@/api/models';
import { OptionSelect } from './OptionSelect';

export type SupervisorDraft = Supervisor & { id: string };
const { loadEmployeeOptions: loadSupervisors } = createLookupLoaders(
  LookupContext.OnboardingTarget,
);

export function SupervisorEditor({
  value,
  onChange,
  disabled,
}: {
  value: SupervisorDraft[];
  onChange: Dispatch<SetStateAction<SupervisorDraft[]>>;
  disabled: boolean;
}) {
  return (
    <>
      <div className="flex items-center justify-between">
        <Label>
          Supervisors <span className="text-muted-foreground">(optional)</span>
        </Label>
        <Button
          type="button"
          size="xs"
          variant="outline"
          onClick={() =>
            onChange((items) => [
              ...items,
              {
                id: crypto.randomUUID(),
                supervisorId: '',
                type: SeyalDomainEntitiesSupervisorType.Primary,
              },
            ])
          }
        >
          <Plus className="size-3" />
          Add supervisor
        </Button>
      </div>
      {value.map((item) => (
        <div
          key={item.id}
          className="grid grid-cols-[minmax(0,1fr)_110px_auto] items-end gap-2 sm:grid-cols-[minmax(0,1fr)_140px_auto]"
        >
          <SearchSelect
            disabled={disabled}
            aria-label="Supervisor"
            value={item.supervisorId || null}
            onValueChange={(value) =>
              onChange((items) =>
                items.map((current) =>
                  current.id === item.id ? { ...current, supervisorId: value || '' } : current,
                ),
              )
            }
            loadOptions={loadSupervisors}
            placeholder="Select supervisor"
            clearable={false}
          />
          <OptionSelect
            disabled={disabled}
            label="Type"
            value={item.type}
            options={Object.values(SeyalDomainEntitiesSupervisorType).map((type) => ({
              value: type,
              label: type,
            }))}
            onChange={(value) =>
              onChange((items) =>
                items.map((current) =>
                  current.id === item.id
                    ? { ...current, type: value as Supervisor['type'] }
                    : current,
                ),
              )
            }
          />
          <Button
            type="button"
            variant="ghost"
            size="icon-sm"
            aria-label="Remove supervisor"
            onClick={() => onChange((items) => items.filter((current) => current.id !== item.id))}
          >
            <Trash2 className="size-4" />
          </Button>
        </div>
      ))}
    </>
  );
}
