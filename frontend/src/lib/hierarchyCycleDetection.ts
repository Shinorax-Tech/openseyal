/**
 * Graph & Cycle Detection Utilities for Designations Hierarchy
 */

export interface HierarchyNode {
  id?: string;
  title?: string;
  parentDesignationId?: string | null;
  level?: number;
  subDesignations?: HierarchyNode[];
}

/**
 * Checks if candidateParentId is self or a descendant of targetNodeId.
 * If true, re-parenting targetNodeId under candidateParentId would produce a cycle.
 */
export function wouldCreateCycle(
  targetNodeId: string,
  candidateParentId: string | null | undefined,
  allNodes: Array<{ id?: string; parentDesignationId?: string | null }>,
): boolean {
  if (!candidateParentId || !targetNodeId) return false;
  if (targetNodeId === candidateParentId) return true;

  const parentMap = new Map<string, string | null | undefined>();
  for (const node of allNodes) {
    if (node.id) {
      parentMap.set(node.id, node.parentDesignationId);
    }
  }

  let curr: string | null | undefined = candidateParentId;
  const visited = new Set<string>();

  while (curr) {
    if (visited.has(curr)) break;
    visited.add(curr);

    const parent = parentMap.get(curr);
    if (parent === targetNodeId) {
      return true;
    }
    curr = parent;
  }

  return false;
}

/**
 * Collects all descendant IDs of a node recursively.
 */
export function getAllDescendantIds(
  rootId: string,
  allNodes: Array<{ id?: string; parentDesignationId?: string | null }>,
): Set<string> {
  const childrenMap = new Map<string, string[]>();
  for (const node of allNodes) {
    if (node.parentDesignationId && node.id) {
      const existing = childrenMap.get(node.parentDesignationId) || [];
      existing.push(node.id);
      childrenMap.set(node.parentDesignationId, existing);
    }
  }

  const descendants = new Set<string>();
  const stack = [...(childrenMap.get(rootId) || [])];

  while (stack.length > 0) {
    const next = stack.pop()!;
    if (!descendants.has(next)) {
      descendants.add(next);
      const kids = childrenMap.get(next) || [];
      stack.push(...kids);
    }
  }

  return descendants;
}

/**
 * Flattens a nested hierarchy tree into an array with depth information.
 */
export function flattenHierarchyTree(
  roots: HierarchyNode[],
  depth = 0,
): Array<HierarchyNode & { depth: number }> {
  const result: Array<HierarchyNode & { depth: number }> = [];

  for (const node of roots) {
    result.push({ ...node, depth });
    if (node.subDesignations && node.subDesignations.length > 0) {
      result.push(...flattenHierarchyTree(node.subDesignations, depth + 1));
    }
  }

  return result;
}
