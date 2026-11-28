import type { Announcement, Audience, AudienceGroupInput, EditorInput, Target } from './api';

export type TargetKind = 'branches' | 'departments' | 'designations';
export type GroupKind = TargetKind | 'team';
export type AudienceChoice = {
  id: string;
  name: string;
  branchId?: string | null;
  departmentId?: string | null;
  branchName?: string | null;
  departmentName?: string | null;
};
export type AudienceGroup = {
  key: string;
  kind: GroupKind;
  targetSubordinatesOnly: boolean;
  branches: AudienceChoice[];
  departments: AudienceChoice[];
  designations: AudienceChoice[];
};
export type AudienceDraft = { everyone: boolean; groups: AudienceGroup[] };

export const targetLabels: Record<TargetKind, string> = {
  branches: 'Branches',
  departments: 'Departments',
  designations: 'Designations',
};
export const groupLabels: Record<GroupKind, string> = { ...targetLabels, team: 'My team' };
export const targetKinds: TargetKind[] = ['branches', 'departments', 'designations'];

export function newAudienceGroup(kind: GroupKind): AudienceGroup {
  return {
    key: crypto.randomUUID(),
    kind,
    targetSubordinatesOnly: kind === 'team',
    branches: [],
    departments: [],
    designations: [],
  };
}

export function groupInput(group: AudienceGroup): AudienceGroupInput {
  return {
    targetSubordinatesOnly: group.targetSubordinatesOnly,
    branchIds: group.branches.map((target) => target.id),
    departmentIds: group.departments.map((target) => target.id),
    designationIds: group.designations.map((target) => target.id),
  };
}

export function draftInput(draft: AudienceDraft): Audience {
  return {
    targetAllEmployees: draft.everyone,
    audienceGroups: draft.everyone ? [] : draft.groups.map(groupInput),
  };
}

export function groupComplete(group: AudienceGroup) {
  return group.kind === 'team' ? group.targetSubordinatesOnly : group[group.kind].length > 0;
}

export function audienceValid(draft: AudienceDraft, maxTargets: number, maxGroups: number) {
  return (
    draft.everyone ||
    (draft.groups.length > 0 &&
      draft.groups.length <= maxGroups &&
      draft.groups.every(groupComplete) &&
      targetKinds.every(
        (kind) =>
          draft.groups.reduce((total, group) => total + group[kind].length, 0) <= maxTargets,
      ))
  );
}

export function targetContext(target: AudienceChoice) {
  return [target.departmentName, target.branchName].filter(Boolean).join(' · ');
}

export function groupSummary(group: AudienceGroup) {
  if (!groupComplete(group))
    return `Choose ${group.kind === 'team' ? 'a team' : group.kind} to complete this group`;
  const describe = (target: AudienceChoice) =>
    targetContext(target) ? `${target.name} (${targetContext(target)})` : target.name;
  const parts: string[] = [];
  if (group.designations.length) parts.push(group.designations.map(describe).join(', '));
  else if (group.departments.length)
    parts.push(`Everyone in ${group.departments.map(describe).join(', ')}`);
  else if (group.branches.length)
    parts.push(`Everyone in ${group.branches.map((target) => target.name).join(', ')}`);
  else if (!group.targetSubordinatesOnly) return 'Choose who to include';
  if (group.designations.length && group.departments.length)
    parts.push(`in ${group.departments.map(describe).join(', ')}`);
  if ((group.designations.length || group.departments.length) && group.branches.length)
    parts.push(`at ${group.branches.map((target) => target.name).join(', ')}`);
  if (group.targetSubordinatesOnly)
    parts.push(parts.length ? 'within the author’s team' : 'Everyone in the author’s team');
  return parts.join(' ');
}

export function initialAudience(input: EditorInput, item?: Announcement): AudienceDraft {
  function choices(ids: string[] | undefined, labels: Target[] | undefined): AudienceChoice[] {
    return (ids ?? []).map((id) => {
      const target = labels?.find((choice) => choice.id === id);
      return {
        id,
        name: target?.name ?? 'Unavailable target',
        branchName: target?.branchName,
        departmentName: target?.departmentName,
      };
    });
  }
  return {
    everyone: Boolean(input.targetAllEmployees),
    groups: (input.audienceGroups ?? []).map((source, index) => {
      const labels = item?.audienceGroups?.[index];
      return {
        key: crypto.randomUUID(),
        kind: source.designationIds?.length
          ? 'designations'
          : source.departmentIds?.length
            ? 'departments'
            : source.branchIds?.length
              ? 'branches'
              : 'team',
        targetSubordinatesOnly: Boolean(source.targetSubordinatesOnly),
        branches: choices(source.branchIds, labels?.branchTargets),
        departments: choices(source.departmentIds, labels?.departmentTargets),
        designations: choices(source.designationIds, labels?.designationTargets),
      };
    }),
  };
}
