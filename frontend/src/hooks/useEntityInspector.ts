import { useLocation, useNavigate, useSearchParams } from 'react-router-dom';
import {
  entityKey,
  parseEntity,
  pushEntity,
  readInspectorStack,
  writeInspectorStack,
  type InspectorEntity,
  type EntityType,
  inspectorEntities,
} from '@/lib/entityInspector';
import { usePermissions } from './usePermissions';

export function useEntityInspector() {
  const [params, setParams] = useSearchParams();
  const location = useLocation();
  const navigate = useNavigate();
  const { canAny, scopeFor, profile } = usePermissions();
  const stack = readInspectorStack(params);
  const active = stack.at(-1);
  const permitted = (type: EntityType) =>
    type === 'role'
      ? Boolean(scopeFor('roles.manage')?.isGlobal)
      : type === 'leaveRequest'
        ? Boolean(profile?.employeeId)
        : canAny(inspectorEntities[type].permissions);
  const setStack = (next: InspectorEntity[], replace = false) => {
    setParams(writeInspectorStack(params, next), {
      replace,
      preventScrollReset: true,
      state: { inspectorPrevious: stack.map(entityKey).join(',') },
    });
  };
  return {
    stack,
    active,
    permitted,
    inspect: (type: EntityType, id: string) => {
      const entity = parseEntity(`${type}:${id}`);
      if (!entity || !permitted(type)) return;
      const next = pushEntity(stack, entity);
      if (next.map(entityKey).join(',') !== stack.map(entityKey).join(',')) setStack(next);
    },
    close: () => setStack([]),
    back: () => {
      const next = stack.slice(0, -1);
      if (location.state?.inspectorPrevious === next.map(entityKey).join(',')) navigate(-1);
      else setStack(next, true);
    },
    goTo: (index: number) => setStack(stack.slice(0, index + 1)),
    params,
    setParam: (key: string, value: string) =>
      setParams(
        (previous) => {
          const next = new URLSearchParams(previous);
          next.set(key, value);
          if (key === 'inspectSearch') next.set('inspectRosterPage', '1');
          return next;
        },
        { replace: true, preventScrollReset: true, state: location.state },
      ),
  };
}
