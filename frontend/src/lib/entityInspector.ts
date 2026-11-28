import type { Permission } from '@/constants/permissions';

export const inspectorEntities = {
  employee: { label: 'Employee', path: '/employees', permissions: ['employees.read'] },
  branch: {
    label: 'Branch',
    path: '/organization/branches',
    permissions: [
      'employees.read',
      'organization.manage',
      'employees.manage',
      'attendance.manage',
      'payroll.read',
    ],
  },
  department: {
    label: 'Department',
    path: '/organization/departments',
    permissions: ['employees.read', 'departments.manage'],
  },
  designation: {
    label: 'Designation',
    path: '/organization/designations',
    permissions: ['employees.read', 'designations.manage'],
  },
  role: { label: 'Role', path: '/roles', permissions: ['roles.manage'] },
  shift: {
    label: 'Shift',
    path: '/attendance/policies?tab=shifts',
    permissions: ['attendance.read', 'attendance.manage'],
  },
  workWeekProfile: {
    label: 'Work week profile',
    path: '/attendance/policies?tab=work-weeks',
    permissions: ['attendance.read', 'attendance.manage'],
  },
  leavePolicy: {
    label: 'Leave policy',
    path: '/leaves/admin/policies',
    permissions: ['leaves.read'],
  },
  leaveRequest: {
    label: 'Leave request',
    path: '/approvals?requestType=Leave',
    permissions: ['leaves.read', 'leaves.approve'],
  },
} satisfies Record<string, { label: string; path: string; permissions: Permission[] }>;

export type EntityType = keyof typeof inspectorEntities;
export interface InspectorEntity {
  type: EntityType;
  id: string;
}
export const MAX_INSPECTOR_DEPTH = 10;
export const entityKey = ({ type, id }: InspectorEntity) => `${type}:${id}`;

export function parseEntity(value: string): InspectorEntity | null {
  const [type, id, extra] = value.split(':');
  if (
    extra !== undefined ||
    !Object.hasOwn(inspectorEntities, type) ||
    !/^[\da-f]{8}-(?:[\da-f]{4}-){3}[\da-f]{12}$/i.test(id ?? '')
  )
    return null;
  return { type: type as EntityType, id: id.toLowerCase() };
}

export function pushEntity(stack: InspectorEntity[], entity: InspectorEntity): InspectorEntity[] {
  const index = stack.findIndex((item) => entityKey(item) === entityKey(entity));
  return index >= 0 ? stack.slice(0, index + 1) : [...stack, entity].slice(-MAX_INSPECTOR_DEPTH);
}

export function readInspectorStack(params: URLSearchParams): InspectorEntity[] {
  const active = parseEntity(params.get('inspect') ?? '');
  if (!active) return [];
  const history = (params.get('inspectHistory') ?? '').split(',').slice(-(MAX_INSPECTOR_DEPTH - 1));
  return [...history, entityKey(active)].reduce<InspectorEntity[]>((stack, value) => {
    const entity = parseEntity(value);
    return entity ? pushEntity(stack, entity) : stack;
  }, []);
}

export function writeInspectorStack(
  params: URLSearchParams,
  stack: InspectorEntity[],
): URLSearchParams {
  const next = new URLSearchParams(params);
  for (const key of [...next.keys()]) if (key.startsWith('inspect')) next.delete(key);
  const bounded = stack.slice(-MAX_INSPECTOR_DEPTH);
  if (bounded.length) {
    next.set('inspect', entityKey(bounded[bounded.length - 1]));
    if (bounded.length > 1)
      next.set('inspectHistory', bounded.slice(0, -1).map(entityKey).join(','));
  }
  return next;
}

/** Audit logs store the backend entity class name. Only supported inspectors are linked. */
export function resolveAuditEntityType(value?: string | null): EntityType | null {
  if (!value) return null;
  return (
    (Object.keys(inspectorEntities) as EntityType[]).find(
      (type) => type.toLowerCase() === value.toLowerCase(),
    ) ?? null
  );
}
