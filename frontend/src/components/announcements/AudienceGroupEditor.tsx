import { Checkbox } from '@/components/ui/checkbox';
import type { AudienceOptions } from './api';
import {
  groupLabels,
  targetKinds,
  targetLabels,
  type AudienceGroup,
  type TargetKind,
} from './audienceModel';
import { AudienceTargetPicker, AudienceTargetSelect } from './AudienceTargetPicker';

export function AudienceGroupEditor({
  group,
  onChange,
  options,
  teamLabel,
}: {
  group: AudienceGroup;
  onChange: (group: AudienceGroup) => void;
  options: AudienceOptions;
  teamLabel: string;
}) {
  const primary = group.kind;
  const branchIds = group.branches.map((target) => target.id);
  const departmentIds = group.departments.map((target) => target.id);
  const scopes: TargetKind[] =
    primary === 'team'
      ? [...targetKinds]
      : primary === 'designations'
        ? ['branches', 'departments']
        : primary === 'departments'
          ? ['branches']
          : [];
  // Keep any populated restriction editable, including a group opened from an existing draft.
  for (const kind of targetKinds) {
    if (kind !== primary && group[kind].length && !scopes.includes(kind)) scopes.push(kind);
  }
  return (
    <section className="space-y-4" aria-label="Edit audience group">
      <div>
        <h3 className="text-base font-semibold">
          {primary === 'team' ? teamLabel : groupLabels[primary]}
        </h3>
      </div>
      {scopes.length > 0 && (
        <div className="grid gap-3 sm:grid-cols-2">
          {scopes.map((kind) => (
            <div key={kind} className="min-w-0 space-y-1.5">
              <p className="text-xs font-medium">Within {targetLabels[kind].toLowerCase()}</p>
              <AudienceTargetSelect
                kind={kind}
                selected={group[kind]}
                limit={options.maxTargetsPerDimension}
                branchIds={kind === 'branches' ? [] : branchIds}
                departmentIds={kind === 'designations' ? departmentIds : []}
                onChange={(selected) => onChange({ ...group, [kind]: selected })}
              />
            </div>
          ))}
        </div>
      )}
      {primary !== 'team' && (
        <AudienceTargetPicker
          key={JSON.stringify([
            group.key,
            primary === 'branches' ? [] : branchIds,
            primary === 'designations' ? departmentIds : [],
          ])}
          kind={primary}
          selected={group[primary]}
          limit={options.maxTargetsPerDimension}
          branchIds={primary === 'branches' ? [] : branchIds}
          departmentIds={primary === 'designations' ? departmentIds : []}
          onChange={(selected) => onChange({ ...group, [primary]: selected })}
        />
      )}
      {primary !== 'team' && options.canTargetSubordinates && (
        <label className="flex items-center gap-2 border-t pt-3 text-sm">
          <Checkbox
            checked={group.targetSubordinatesOnly}
            onCheckedChange={(checked) => onChange({ ...group, targetSubordinatesOnly: checked })}
          />
          Only within the author’s team
        </label>
      )}
    </section>
  );
}
