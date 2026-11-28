import { usePermissions } from '@/hooks/usePermissions';
import { AccessAction } from '@/components/auth/AccessAction';
import { denied } from '@/lib/access/permissions';
import { ProfileAvatar } from '@/components/ui/avatar';
import React, { useState, useMemo } from 'react';
import {
  Plus,
  Edit2,
  Trash2,
  Camera,
  ZoomIn,
  ZoomOut,
  RotateCcw,
  GripVertical,
  ShieldAlert,
  Loader2,
  Building2,
  Layers,
} from '@/components/ui/icons';
import { Button } from '@/components/ui/button';
import { Badge } from '@/components/ui/badge';
import {
  SeyalFeaturesCoreHRDesignationsDesignationResponse,
  SeyalFeaturesCoreHRDepartmentsDepartmentResponse,
} from '@/api/models';
import { wouldCreateCycle } from '@/lib/hierarchyCycleDetection';
import { ConfirmDialog } from '@/components/common/ConfirmDialog';

interface OrgChartViewProps {
  hierarchy: SeyalFeaturesCoreHRDesignationsDesignationResponse[];
  allDesignations: SeyalFeaturesCoreHRDesignationsDesignationResponse[];
  departments?: SeyalFeaturesCoreHRDepartmentsDepartmentResponse[];
  selectedDepartmentId?: string | null;
  onAddChild: (parent: SeyalFeaturesCoreHRDesignationsDesignationResponse) => void;
  onEdit: (designation: SeyalFeaturesCoreHRDesignationsDesignationResponse) => void;
  onDelete: (designation: SeyalFeaturesCoreHRDesignationsDesignationResponse) => void;
  onReparent: (
    draggedId: string,
    targetParentId: string | null,
    concurrencyToken?: string,
  ) => Promise<void>;
  onTriggerImageUpload: (desigId: string) => void;
}

const LEVEL_STYLES: Record<number, { border: string; bg: string; badge: string; text: string }> = {
  1: {
    border: 'border-primary/40 hover:border-primary',
    bg: 'bg-primary-soft/30',
    badge: 'bg-primary-soft text-primary border-primary/30',
    text: 'text-primary',
  },
  2: {
    border: 'border-info/40 hover:border-info',
    bg: 'bg-info-soft/30',
    badge: 'bg-info-soft text-info border-info/30',
    text: 'text-info',
  },
  3: {
    border: 'border-success/40 hover:border-success',
    bg: 'bg-success-soft/30',
    badge: 'bg-success-soft text-success border-success/30',
    text: 'text-success',
  },
  4: {
    border: 'border-warning/40 hover:border-warning',
    bg: 'bg-warning-soft/30',
    badge: 'bg-warning-soft text-warning border-warning/30',
    text: 'text-warning',
  },
  5: {
    border: 'border-destructive/40 hover:border-destructive',
    bg: 'bg-destructive-soft/30',
    badge: 'bg-destructive-soft text-destructive border-destructive/30',
    text: 'text-destructive',
  },
};

export const OrgChartView: React.FC<OrgChartViewProps> = ({
  hierarchy,
  allDesignations,
  departments = [],
  selectedDepartmentId,
  onAddChild,
  onEdit,
  onDelete,
  onReparent,
  onTriggerImageUpload,
}) => {
  const { check } = usePermissions();
  const [zoom, setZoom] = useState(1);
  const [draggedNodeId, setDraggedNodeId] = useState<string | null>(null);
  const [dropTargetId, setDropTargetId] = useState<string | null>(null);
  const [cycleWarning, setCycleWarning] = useState<string | null>(null);
  const [isReparenting, setIsReparenting] = useState(false);
  const [reparentingNodeId, setReparentingNodeId] = useState<string | null>(null);
  const [targetDelete, setTargetDelete] =
    useState<SeyalFeaturesCoreHRDesignationsDesignationResponse | null>(null);

  // Group root nodes by departmentId to create clustered department sections
  const departmentClusters = useMemo(() => {
    const map = new Map<
      string,
      {
        departmentId: string;
        departmentName: string;
        branchName?: string;
        roots: SeyalFeaturesCoreHRDesignationsDesignationResponse[];
      }
    >();

    for (const root of hierarchy) {
      if (selectedDepartmentId && root.departmentId !== selectedDepartmentId) {
        continue;
      }

      const deptId = root.departmentId || 'unassigned';
      if (!map.has(deptId)) {
        const matchingDept = departments.find((d) => d.id === deptId);
        map.set(deptId, {
          departmentId: deptId,
          departmentName: root.departmentName || matchingDept?.name || 'General Operations',
          branchName: root.branchName,
          roots: [],
        });
      }
      map.get(deptId)!.roots.push(root);
    }

    return Array.from(map.values());
  }, [hierarchy, selectedDepartmentId, departments]);

  const handleDragStart = (e: React.DragEvent, id: string) => {
    const node = allDesignations.find((item) => item.id === id);
    if (!node || node.deletedAt || !check('designations.manage', node).allowed) {
      e.preventDefault();
      return;
    }
    e.dataTransfer.setData('text/plain', id);
    setDraggedNodeId(id);
    setCycleWarning(null);
  };

  const handleDragOver = (e: React.DragEvent, targetId: string) => {
    e.preventDefault();
    if (!draggedNodeId) return;

    const sourceNode = allDesignations.find((d) => d.id === draggedNodeId);
    const targetNode = allDesignations.find((d) => d.id === targetId);
    if (
      !sourceNode ||
      !targetNode ||
      sourceNode.deletedAt ||
      targetNode.deletedAt ||
      !check('designations.manage', sourceNode).allowed ||
      !check('designations.manage', targetNode).allowed
    ) {
      e.dataTransfer.dropEffect = 'none';
      setDropTargetId(null);
      return;
    }

    // Disallow cross-department, cross-branch reporting or cycle
    if (
      draggedNodeId === targetId ||
      (sourceNode?.departmentId &&
        targetNode?.departmentId &&
        sourceNode.departmentId !== targetNode.departmentId) ||
      (sourceNode?.branchId &&
        targetNode?.branchId &&
        sourceNode.branchId !== targetNode.branchId) ||
      wouldCreateCycle(draggedNodeId, targetId, allDesignations)
    ) {
      e.dataTransfer.dropEffect = 'none';
      setDropTargetId(null);
    } else {
      e.dataTransfer.dropEffect = 'move';
      setDropTargetId(targetId);
    }
  };

  const handleDragLeave = () => {
    setDropTargetId(null);
  };

  const handleDrop = async (e: React.DragEvent, targetParentId: string) => {
    e.preventDefault();
    setDropTargetId(null);
    if (isReparenting) return;

    const sourceId = e.dataTransfer.getData('text/plain') || draggedNodeId;
    if (!sourceId || sourceId === targetParentId) return;

    const sourceNode = allDesignations.find((d) => d.id === sourceId);
    const targetNode = allDesignations.find((d) => d.id === targetParentId);
    if (
      !sourceNode ||
      !targetNode ||
      sourceNode.deletedAt ||
      targetNode.deletedAt ||
      !check('designations.manage', sourceNode).allowed ||
      !check('designations.manage', targetNode).allowed
    )
      return;

    // Strict Department Boundary Guard
    if (
      sourceNode?.departmentId &&
      targetNode?.departmentId &&
      sourceNode.departmentId !== targetNode.departmentId
    ) {
      setCycleWarning(
        'Cross-department reporting is blocked: A designation can only report to another designation within the same department.',
      );
      setTimeout(() => setCycleWarning(null), 5000);
      return;
    }

    // Branch Guard
    if (
      sourceNode?.branchId &&
      targetNode?.branchId &&
      sourceNode.branchId !== targetNode.branchId
    ) {
      setCycleWarning(
        'Cross-branch reporting is blocked: Designations can only report to roles within the same office branch.',
      );
      setTimeout(() => setCycleWarning(null), 4500);
      return;
    }

    if (wouldCreateCycle(sourceId, targetParentId, allDesignations)) {
      setCycleWarning('Cannot move role: A designation cannot report to its own subordinate.');
      setTimeout(() => setCycleWarning(null), 4000);
      return;
    }

    try {
      setIsReparenting(true);
      setReparentingNodeId(sourceId);
      await onReparent(sourceId, targetParentId, sourceNode?.concurrencyToken);
    } finally {
      setIsReparenting(false);
      setReparentingNodeId(null);
      setDraggedNodeId(null);
    }
  };

  const handleDropOnCanvas = async (e: React.DragEvent) => {
    e.preventDefault();
    setDropTargetId(null);
    if (isReparenting) return;
    const sourceId = e.dataTransfer.getData('text/plain') || draggedNodeId;
    if (!sourceId) return;

    // Promote to top level of its department (parent = null)
    const sourceNode = allDesignations.find((d) => d.id === sourceId);
    if (
      sourceNode?.parentDesignationId &&
      !sourceNode.deletedAt &&
      check('designations.manage', sourceNode).allowed
    ) {
      try {
        setIsReparenting(true);
        setReparentingNodeId(sourceId);
        await onReparent(sourceId, null, sourceNode.concurrencyToken);
      } finally {
        setIsReparenting(false);
        setReparentingNodeId(null);
        setDraggedNodeId(null);
      }
    } else {
      setDraggedNodeId(null);
    }
  };

  const renderNode = (node: SeyalFeaturesCoreHRDesignationsDesignationResponse) => {
    const backendLevel = typeof node.level === 'number' ? node.level : 0;
    const displayLevel = backendLevel + 1;
    const style = LEVEL_STYLES[Math.min(displayLevel, 5)] || LEVEL_STYLES[5];
    const subCount = node.subDesignations?.length || 0;
    const isTarget = dropTargetId === node.id;
    const isDragging = draggedNodeId === node.id;
    const isNodeReparenting = reparentingNodeId === node.id;
    const title = node.title || 'Title missing';
    const nodeAccess = node.deletedAt
      ? denied('This designation is archived.')
      : check('designations.manage', node);

    return (
      <div key={node.id} className="flex flex-col items-center">
        {/* Node Card */}
        <div
          draggable={nodeAccess.allowed && !isReparenting}
          onDragStart={(e) => !isReparenting && node.id && handleDragStart(e, node.id)}
          onDragOver={(e) => !isReparenting && node.id && handleDragOver(e, node.id)}
          onDragLeave={handleDragLeave}
          onDrop={(e) => !isReparenting && node.id && handleDrop(e, node.id)}
          className={`group relative w-64 cursor-move rounded-xl border bg-card p-3.5 text-foreground shadow-xs transition-all duration-200 ${style.border} ${style.bg} ${
            isTarget ? 'scale-105 bg-primary/10 ring-2 ring-primary ring-offset-2' : ''
          } ${isDragging ? 'border-dashed opacity-40' : ''} ${
            isNodeReparenting ? 'pointer-events-none opacity-80 ring-2 ring-primary/60' : ''
          }`}
        >
          {isNodeReparenting && (
            <div className="backdrop-blur-2xs absolute inset-0 z-20 flex items-center justify-center gap-2 rounded-xl bg-background/85">
              <Loader2 className="h-4 w-4 animate-spin text-primary" />
              <span className="text-xs font-semibold text-foreground">Moving role...</span>
            </div>
          )}

          {/* Top row: drag handle, level badge, child count */}
          <div className="mb-2 flex items-center justify-between gap-1">
            <div className="flex items-center gap-1 text-muted-foreground">
              <GripVertical className="h-3.5 w-3.5 opacity-60 group-hover:opacity-100" />
              <Badge
                variant="outline"
                className={`px-1.5 py-0 text-[10px] font-bold ${style.badge}`}
              >
                L{displayLevel}
              </Badge>
            </div>

            <div className="flex items-center gap-1">
              {subCount > 0 && (
                <Badge variant="secondary" className="bg-muted px-1.5 py-0 text-[10px] font-medium">
                  {subCount} {subCount === 1 ? 'sub-role' : 'sub-roles'}
                </Badge>
              )}
            </div>
          </div>

          {/* Node Identity: Avatar + Title */}
          <div className="flex items-center gap-2.5">
            <div className="group/avatar relative shrink-0">
              <ProfileAvatar
                src={node.profileImageUrl}
                className="size-9 rounded-xl after:rounded-xl"
              />
              <AccessAction access={nodeAccess} className="absolute inset-0">
                <button
                  type="button"
                  onClick={() => node.id && onTriggerImageUpload(node.id)}
                  className="flex size-full cursor-pointer items-center justify-center rounded-xl bg-black/60 text-white opacity-0 transition-opacity group-hover/avatar:opacity-100"
                  title="Upload Badge Image"
                >
                  <Camera className="h-3.5 w-3.5" />
                </button>
              </AccessAction>
            </div>

            <div className="min-w-0 flex-1">
              <h5 className="truncate text-xs font-bold text-foreground" title={title}>
                {title}
              </h5>
              <p className="truncate text-[10px] text-muted-foreground">
                {node.parentDesignationId ? 'Reports to Parent' : 'Department Head / Root'}
              </p>
            </div>
          </div>

          {/* Action Toolbar on Node Card */}
          <div className="mt-3 flex items-center justify-between border-t border-border/60 pt-2">
            <Button
              type="button"
              variant="ghost"
              size="xs"
              disabled={isReparenting}
              access={nodeAccess}
              onClick={() => onAddChild(node)}
              className="h-6 cursor-pointer gap-1 px-1.5 text-[11px] font-semibold text-primary hover:text-primary"
              title="Add Subordinate Role in Department"
            >
              <Plus className="h-3 w-3" />
              <span>Add Child</span>
            </Button>

            <div className="flex items-center gap-1">
              <Button
                type="button"
                variant="ghost"
                size="icon-xs"
                disabled={isReparenting}
                access={nodeAccess}
                onClick={() => onEdit(node)}
                className="h-6 w-6 cursor-pointer text-muted-foreground hover:text-foreground"
                title="Edit Designation"
              >
                <Edit2 className="h-3.5 w-3.5" />
              </Button>
              <Button
                type="button"
                variant="ghost"
                size="icon-xs"
                disabled={isReparenting}
                access={nodeAccess}
                onClick={() => setTargetDelete(node)}
                className="h-6 w-6 cursor-pointer text-muted-foreground hover:text-destructive"
                title="Remove Designation"
              >
                <Trash2 className="h-3.5 w-3.5" />
              </Button>
            </div>
          </div>
        </div>

        {/* Tree Branch Connectors */}
        {subCount > 0 && (
          <div className="flex w-full flex-col items-center">
            <div className="h-6 w-0.5 bg-border" />

            <div className="relative flex justify-center gap-6 pt-0">
              {subCount > 1 && (
                <div
                  className="absolute top-0 h-0.5 bg-border"
                  style={{
                    left: '50%',
                    transform: 'translateX(-50%)',
                    width: `calc(100% - 16rem)`,
                  }}
                />
              )}

              {node.subDesignations!.map((child) => (
                <div key={child.id} className="relative flex flex-col items-center">
                  <div className="h-6 w-0.5 bg-border" />
                  {renderNode(child)}
                </div>
              ))}
            </div>
          </div>
        )}
      </div>
    );
  };

  return (
    <div className="space-y-4">
      <ConfirmDialog
        open={Boolean(targetDelete)}
        onOpenChange={(open) => !open && setTargetDelete(null)}
        title="Delete Designation"
        description={
          <>
            Are you sure you want to delete <strong>{targetDelete?.title}</strong>? Employees or
            subordinate roles may prevent deletion.
          </>
        }
        confirmLabel="Delete Designation"
        onConfirm={async () => {
          if (targetDelete) await onDelete(targetDelete);
          setTargetDelete(null);
        }}
      />
      {/* Pan & Zoom Controls */}
      <div className="flex items-center justify-between px-2">
        <div className="flex items-center gap-2.5">
          {isReparenting && (
            <Badge
              variant="outline"
              className="animate-pulse gap-1.5 border-primary/30 bg-primary/10 text-[11px] font-medium text-primary"
            >
              <Loader2 className="h-3 w-3 animate-spin" />
              <span>Saving reporting changes...</span>
            </Badge>
          )}
        </div>

        <div className="flex items-center gap-1.5 rounded-lg border border-border bg-card p-1 shadow-xs">
          <Button
            type="button"
            variant="ghost"
            size="icon-xs"
            onClick={() => setZoom((z) => Math.max(0.6, z - 0.1))}
            className="h-7 w-7 cursor-pointer text-muted-foreground hover:text-foreground"
            title="Zoom Out"
          >
            <ZoomOut className="h-3.5 w-3.5" />
          </Button>
          <span className="px-1 font-mono text-[11px] font-semibold text-muted-foreground">
            {Math.round(zoom * 100)}%
          </span>
          <Button
            type="button"
            variant="ghost"
            size="icon-xs"
            onClick={() => setZoom((z) => Math.min(1.4, z + 0.1))}
            className="h-7 w-7 cursor-pointer text-muted-foreground hover:text-foreground"
            title="Zoom In"
          >
            <ZoomIn className="h-3.5 w-3.5" />
          </Button>
          <Button
            type="button"
            variant="ghost"
            size="icon-xs"
            onClick={() => setZoom(1)}
            className="h-7 w-7 cursor-pointer text-muted-foreground hover:text-foreground"
            title="Reset Zoom"
          >
            <RotateCcw className="h-3.5 w-3.5" />
          </Button>
        </div>
      </div>

      {/* Cycle / Cross-Department Block Warning */}
      {cycleWarning && (
        <div className="flex items-center gap-2 rounded-xl border border-destructive/30 bg-destructive-soft p-3 text-xs text-destructive">
          <ShieldAlert className="h-4 w-4 shrink-0" />
          <span>{cycleWarning}</span>
        </div>
      )}

      {/* Org Chart Canvas with Department Clusters */}
      <div
        onDragOver={(e) => {
          e.preventDefault();
          e.dataTransfer.dropEffect = 'move';
        }}
        onDrop={handleDropOnCanvas}
        className="flex min-h-[500px] w-full flex-col items-center justify-start overflow-auto rounded-xl border border-border bg-muted/20 p-8 shadow-inner"
      >
        <div
          style={{ transform: `scale(${zoom})`, transformOrigin: 'top center' }}
          className="flex w-full flex-col items-center gap-12 transition-transform duration-150"
        >
          {departmentClusters.length === 0 ? (
            <div className="py-16 text-center text-xs text-muted-foreground">
              No designations found for the selected filter. Create designations under a department
              to render the org chart.
            </div>
          ) : (
            departmentClusters.map((cluster) => (
              <div
                key={cluster.departmentId}
                className="flex w-full flex-col items-center gap-6 rounded-xl border border-border/80 bg-background/50 p-6 shadow-xs"
              >
                {/* Department Cluster Banner */}
                <div className="flex items-center gap-2.5 rounded-full border border-border bg-card px-4 py-1.5 shadow-2xs">
                  <Layers className="h-4 w-4 text-primary" />
                  <span className="text-xs font-bold text-foreground">
                    {cluster.departmentName}
                  </span>
                  {cluster.branchName && (
                    <Badge
                      variant="secondary"
                      className="gap-1 bg-muted/80 px-1.5 py-0 text-[10px]"
                    >
                      <Building2 className="h-2.5 w-2.5 text-muted-foreground" />
                      <span>{cluster.branchName}</span>
                    </Badge>
                  )}
                  <Badge variant="outline" className="font-mono text-[10px] text-muted-foreground">
                    {cluster.roots.length}{' '}
                    {cluster.roots.length === 1 ? 'Root Track' : 'Root Tracks'}
                  </Badge>
                </div>

                {/* Trees under this department */}
                <div className="flex w-full flex-wrap justify-center gap-12 pt-2">
                  {cluster.roots.map((root) => renderNode(root))}
                </div>
              </div>
            ))
          )}
        </div>
      </div>
    </div>
  );
};
