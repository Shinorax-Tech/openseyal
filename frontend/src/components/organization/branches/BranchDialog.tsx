import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { getErrorStatus } from '@/lib/errorUtils';
import { getErrorMessage } from '@/lib/errorUtils';
import { allowed, denied } from '@/lib/access/permissions';
import { AccessAction } from '@/components/auth/AccessAction';
import { loadOnboardingReferenceOptions } from '@/components/employees/onboarding/options';
import { usePermissions } from '@/hooks/usePermissions';
import { PermissionButton } from '@/components/auth/PermissionButton';
import React, { useState, useEffect, useMemo } from 'react';
import {
  Building2,
  Save,
  Loader2,
  AlertTriangle,
  Globe,
  Coins,
  Calendar,
  Code2,
} from '@/components/ui/icons';
import {
  DialogBody,
  DialogGrid,
  Dialog,
  DialogContent,
  DialogHeader,
  DialogTitle,
  DialogFooter,
} from '@/components/ui/dialog';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Badge } from '@/components/ui/badge';
import { Checkbox } from '@/components/ui/checkbox';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { ConfirmDialog } from '@/components/common/ConfirmDialog';
import {
  useSeyalFeaturesCoreHRBranchesCreateBranchEndpoint,
  useSeyalFeaturesCoreHRBranchesUpdateBranchEndpoint,
} from '@/api/endpoints/core-hr/core-hr';
import {
  type SeyalDomainEnumsCurrencyCode,
  SeyalFeaturesCoreHRBranchesBranchResponse,
} from '@/api/models';
import {
  COMMON_PATTERN_TOKENS,
  evaluateCodePatternPreview,
  validateCodePattern,
} from '@/lib/employeeCodePattern';
import { getAllSupportedTimezones, getTimezoneDisplay } from '@/lib/timezone';
import { currencyCodeOptions } from '@/lib/codeOptions';
import { SearchSelect, SearchSelectOption } from '@/components/common/SearchSelect';
import { setConcurrencyToken } from '@/api/axios-client';
import { loadWorkWeekProfileOptions } from '@/api/searchLoaders';

interface BranchDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  branch: SeyalFeaturesCoreHRBranchesBranchResponse | null;
  existingHqBranch?: SeyalFeaturesCoreHRBranchesBranchResponse | null;
  onSuccess: () => void;
}

export const BranchDialog: React.FC<BranchDialogProps> = ({
  open,
  onOpenChange,
  branch,
  existingHqBranch,
  onSuccess,
}) => {
  const { check, canAny } = usePermissions();
  const profileOptionsAccess = {
    ...(branch?.id || canAny(['attendance.read', 'attendance.manage'])
      ? allowed
      : denied('Choose a work-week profile after creating the branch.')),
    mutation: false,
  };
  const isEditing = Boolean(branch?.id);

  // Form State
  const [name, setName] = useState('');
  const [code, setCode] = useState('');
  const [isHq, setIsHq] = useState(false);
  const [timezone, setTimezone] = useState('UTC');
  const [currency, setCurrency] = useState<SeyalDomainEnumsCurrencyCode>('USD');
  const [employeeCodePattern, setEmployeeCodePattern] = useState('{BRANCH_CODE}-{YYYY}-{SEQ:4}');
  const [workWeekProfileId, setWorkWeekProfileId] = useState<string | null>(null);

  // UI / Guard States
  const [error, setError] = useState<string | null>(null);
  const [hqConfirmOpen, setHqConfirmOpen] = useState(false);

  // Queries & Mutations
  const createMutation = useSeyalFeaturesCoreHRBranchesCreateBranchEndpoint();
  const updateMutation = useSeyalFeaturesCoreHRBranchesUpdateBranchEndpoint();

  useEffect(() => {
    if (branch) {
      setName(branch.name || '');
      setCode(branch.code || '');
      setIsHq(Boolean(branch.isHq));
      setTimezone(branch.timezone || 'UTC');
      setCurrency(branch.currency || 'USD');
      setEmployeeCodePattern(branch.employeeCodePattern || '{BRANCH_CODE}-{YYYY}-{SEQ:4}');
      setWorkWeekProfileId(branch.workWeekProfileId || null);
    } else {
      setName('');
      setCode('');
      setIsHq(!existingHqBranch);
      setTimezone('America/New_York');
      setCurrency('USD');
      setEmployeeCodePattern('{BRANCH_CODE}-{YYYY}-{SEQ:4}');
      setWorkWeekProfileId(null);
    }
    setError(null);
  }, [branch, existingHqBranch, open]);

  const timezoneOptions: SearchSelectOption[] = useMemo(() => {
    return getAllSupportedTimezones();
  }, []);

  const patternValidation = validateCodePattern(employeeCodePattern);
  const livePreview = evaluateCodePatternPreview(employeeCodePattern, {
    branchCode: code || 'NYC',
    organizationCode: 'CORP',
    sampleSeq: 1,
  });

  const handleAppendToken = (token: string) => {
    setEmployeeCodePattern((prev) => `${prev.trim()}${prev.endsWith('-') ? '' : '-'}${token}`);
  };

  const handleHqCheckboxChange = (checked: boolean) => {
    if (checked && existingHqBranch && existingHqBranch.id !== branch?.id) {
      setHqConfirmOpen(true);
    } else {
      setIsHq(checked);
    }
  };

  const confirmSwitchHq = () => {
    setIsHq(true);
    setHqConfirmOpen(false);
  };

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (
      !check('organization.manage', branch?.id ? { branchId: branch.id } : { global: true }).allowed
    )
      return;

    if (!name.trim()) {
      setError('Branch Name is required.');
      return;
    }
    if (!code.trim()) {
      setError('Branch Code is required (e.g. NYC, LON).');
      return;
    }
    if (!patternValidation.valid) {
      setError(patternValidation.error || 'Invalid code pattern.');
      return;
    }

    setError(null);

    try {
      if (isEditing && branch?.id) {
        if (branch.concurrencyToken) {
          setConcurrencyToken(branch.id, branch.concurrencyToken);
        }
        await updateMutation.mutateAsync({
          id: branch.id,
          data: {
            name: name.trim(),
            code: code.trim().toUpperCase(),
            isHq,
            timezone,
            currency,
            employeeCodePattern: employeeCodePattern.trim(),
            workWeekProfileId: workWeekProfileId || null,
          },
        });
      } else {
        await createMutation.mutateAsync({
          data: {
            name: name.trim(),
            code: code.trim().toUpperCase(),
            isHq,
            timezone,
            currency,
            employeeCodePattern: employeeCodePattern.trim(),
            workWeekProfileId: workWeekProfileId || null,
          },
        });
      }

      onSuccess();
      onOpenChange(false);
    } catch (err: unknown) {
      if (getErrorStatus(err) === 412) {
        setError('Conflict: Branch was modified by another administrator. Please refresh.');
      } else {
        setError(getErrorMessage(err, 'Failed to save branch profile.'));
      }
    }
  };

  const isSaving = createMutation.isPending || updateMutation.isPending;

  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty:
      name !== (branch?.name || '') ||
      code !== (branch?.code || '') ||
      isHq !== (branch ? Boolean(branch.isHq) : !existingHqBranch) ||
      timezone !== (branch ? branch.timezone || 'UTC' : 'America/New_York') ||
      currency !== (branch?.currency || 'USD') ||
      employeeCodePattern !== (branch?.employeeCodePattern || '{BRANCH_CODE}-{YYYY}-{SEQ:4}') ||
      workWeekProfileId !== (branch?.workWeekProfileId || null),
    disabled: isSaving,
    onClose: () => onOpenChange(false),
    active: open,
  });
  return (
    <>
      <Dialog open={open} onOpenChange={handleOpenChange}>
        <DialogContent layout="three-column">
          <DialogHeader
            icon={<Building2 />}
            className="shrink-0 border-b border-border bg-card p-6 pr-14"
          >
            <DialogTitle>{isEditing ? 'Edit Branch Location' : 'Create New Branch'}</DialogTitle>
          </DialogHeader>

          <DialogBody className="p-0">
            <form onSubmit={handleSubmit} className="space-y-5 p-6">
              {error && (
                <Alert variant="destructive">
                  <AlertTriangle className="size-4" />
                  <AlertDescription>{error}</AlertDescription>
                </Alert>
              )}
              <fieldset disabled={isSaving} className="space-y-5">
                {/* Basic Info */}
                <DialogGrid columns={3} className="gap-3">
                  <div className="dialog-span-two space-y-1.5">
                    <Label htmlFor="branch-name" className="text-xs font-semibold">
                      Branch Name *
                    </Label>
                    <Input
                      id="branch-name"
                      placeholder="e.g. New York Headquarters"
                      value={name}
                      onChange={(e) => setName(e.target.value)}
                      required
                      className="h-9 text-xs"
                    />
                  </div>

                  <div className="space-y-1.5">
                    <Label htmlFor="branch-code" className="text-xs font-semibold">
                      Branch Code *
                    </Label>
                    <Input
                      id="branch-code"
                      placeholder="e.g. NYC"
                      value={code}
                      onChange={(e) => setCode(e.target.value.toUpperCase())}
                      required
                      maxLength={10}
                      className="h-9 font-mono text-xs uppercase"
                    />
                  </div>
                </DialogGrid>

                {/* HQ Checkbox */}
                <div className="flex items-start gap-3 rounded-xl border border-border bg-muted/30 p-3.5">
                  <Checkbox
                    id="is-hq-check"
                    checked={isHq}
                    onCheckedChange={(c) => handleHqCheckboxChange(Boolean(c))}
                    className="mt-0.5 cursor-pointer"
                  />
                  <div className="space-y-0.5">
                    <Label
                      htmlFor="is-hq-check"
                      className="flex cursor-pointer items-center gap-1.5 text-xs font-bold text-foreground"
                    >
                      <span>Organization Headquarters (HQ)</span>
                      {isHq && (
                        <Badge variant="default" className="px-1.5 py-0 text-[10px]">
                          Primary
                        </Badge>
                      )}
                    </Label>
                    <p className="text-[11px] leading-relaxed text-muted-foreground">
                      Designate as the primary corporate headquarters office.
                    </p>
                  </div>
                </div>

                {/* Timezone & Currency */}
                <DialogGrid columns={2} className="gap-3.5">
                  <div className="space-y-1.5">
                    <Label
                      htmlFor="branch-tz"
                      className="flex items-center gap-1.5 text-xs font-semibold"
                    >
                      <Globe className="h-3.5 w-3.5 text-primary" />
                      <span>Operational Timezone</span>
                    </Label>
                    <SearchSelect
                      options={timezoneOptions}
                      value={timezone}
                      onValueChange={(val) => val && setTimezone(val)}
                      placeholder="Search timezone..."
                      className="w-full text-xs"
                    />
                    <p className="font-mono text-[10px] text-muted-foreground">
                      {getTimezoneDisplay(timezone)}
                    </p>
                  </div>

                  <div className="space-y-1.5">
                    <Label
                      htmlFor="branch-currency"
                      className="flex items-center gap-1.5 text-xs font-semibold"
                    >
                      <Coins className="h-3.5 w-3.5 text-primary" />
                      <span>Primary Currency</span>
                    </Label>
                    <SearchSelect
                      id="branch-currency"
                      options={currencyCodeOptions}
                      value={currency}
                      onValueChange={(value) =>
                        value && setCurrency(value as SeyalDomainEnumsCurrencyCode)
                      }
                      placeholder="Select currency"
                      searchPlaceholder="Search currencies..."
                      className="h-9 w-full text-xs"
                      clearable={false}
                    />
                  </div>
                </DialogGrid>

                {/* Work Week Profile */}
                <div className="space-y-1.5">
                  <Label
                    htmlFor="branch-ww"
                    className="flex items-center gap-1.5 text-xs font-semibold"
                  >
                    <Calendar className="h-3.5 w-3.5 text-primary" />
                    <span>Work Week Profile</span>
                  </Label>
                  <AccessAction access={profileOptionsAccess}>
                    <SearchSelect
                      id="branch-ww"
                      value={workWeekProfileId}
                      onValueChange={setWorkWeekProfileId}
                      disabled={!branch?.id && !canAny(['attendance.read', 'attendance.manage'])}
                      loadOptions={
                        branch?.id
                          ? (query, signal) =>
                              loadOnboardingReferenceOptions(
                                'workWeekProfiles',
                                { branchId: branch.id! },
                                query,
                                signal,
                              )
                          : loadWorkWeekProfileOptions
                      }
                      initialOption={
                        branch?.workWeekProfileId
                          ? {
                              value: branch.workWeekProfileId,
                              label: branch.workWeekProfileName || 'Selected work week profile',
                            }
                          : null
                      }
                      placeholder="None (Use Organization Default)"
                      defaultOption={{ value: null, label: 'None (Use Organization Default)' }}
                      searchPlaceholder="Search work week profiles..."
                      emptyText="No custom work week profiles created."
                      icon={Calendar}
                      className="w-full text-xs"
                    />
                  </AccessAction>
                  <p className="text-[10px] text-muted-foreground">
                    Sets default working days and shift roster schedule for employees in this
                    branch.
                  </p>
                </div>

                {/* Employee Code Pattern Engine */}
                <div className="space-y-3 rounded-xl border border-border bg-card p-4 shadow-xs">
                  <div className="flex items-center gap-2 text-foreground">
                    <Code2 className="h-4 w-4 text-primary" />
                    <span className="font-serif text-xs font-bold">Employee ID Pattern</span>
                  </div>

                  <div className="space-y-1.5">
                    <Label htmlFor="branch-pattern" className="text-xs font-semibold">
                      Pattern Formula *
                    </Label>
                    <Input
                      id="branch-pattern"
                      value={employeeCodePattern}
                      onChange={(e) => setEmployeeCodePattern(e.target.value)}
                      placeholder="{BRANCH_CODE}-{YYYY}-{SEQ:4}"
                      className="h-9 font-mono text-xs"
                    />
                  </div>

                  {/* Clickable Variable Pills */}
                  <div className="space-y-1">
                    <span className="text-[10px] font-medium tracking-wider text-muted-foreground uppercase">
                      Click to Insert Token:
                    </span>
                    <div className="flex flex-wrap gap-1.5">
                      {COMMON_PATTERN_TOKENS.map((t) => (
                        <button
                          key={t.token}
                          type="button"
                          onClick={() => handleAppendToken(t.token)}
                          className="cursor-pointer rounded border border-primary/20 bg-primary/10 px-2 py-0.5 font-mono text-[11px] text-primary transition-colors hover:bg-primary/20"
                          title={t.description}
                        >
                          + {t.token}
                        </button>
                      ))}
                    </div>
                  </div>

                  {/* Live Preview Box */}
                  <div className="flex items-center justify-between rounded-lg border border-border bg-muted/40 p-3">
                    <div>
                      <p className="text-[10px] font-bold tracking-wider text-muted-foreground uppercase">
                        Live Preview
                      </p>
                      <p className="mt-0.5 font-mono text-sm font-bold text-foreground">
                        {livePreview || '(Enter pattern)'}
                      </p>
                    </div>
                    {patternValidation.valid ? (
                      <Badge
                        variant="outline"
                        className="border-success/30 bg-success-soft text-[10px] font-bold text-success"
                      >
                        Valid Pattern
                      </Badge>
                    ) : (
                      <Badge variant="destructive" className="text-[10px] font-bold">
                        Missing {`{SEQ}`}
                      </Badge>
                    )}
                  </div>

                  {!patternValidation.valid && (
                    <p className="text-[11px] font-medium text-destructive">
                      {patternValidation.error}
                    </p>
                  )}
                </div>
              </fieldset>
            </form>
          </DialogBody>

          <DialogFooter className="m-0 shrink-0 flex-row items-center justify-between rounded-none border-t border-border bg-card p-4 sm:justify-between">
            <Button
              type="button"
              variant="outline"
              size="sm"
              onClick={requestClose}
              className="cursor-pointer text-xs"
            >
              Cancel
            </Button>
            <PermissionButton
              permission="organization.manage"
              target={branch?.id ? { branchId: branch.id } : { global: true }}
              type="submit"
              size="sm"
              disabled={isSaving || !patternValidation.valid}
              onClick={handleSubmit}
              className="cursor-pointer gap-1.5 text-xs font-semibold shadow-xs"
            >
              {isSaving ? (
                <>
                  <Loader2 className="h-3.5 w-3.5 animate-spin" />
                  <span>Saving...</span>
                </>
              ) : (
                <>
                  <Save className="h-3.5 w-3.5" />
                  <span>{isEditing ? 'Save Changes' : 'Create Branch'}</span>
                </>
              )}
            </PermissionButton>
          </DialogFooter>
          {discardDialog}
        </DialogContent>
      </Dialog>

      {/* HQ Switch Confirmation Dialog */}
      <ConfirmDialog
        open={hqConfirmOpen}
        onOpenChange={setHqConfirmOpen}
        title="Confirm Headquarters Switch"
        description={
          <>
            Switching HQ from{' '}
            <strong className="text-foreground">'{existingHqBranch?.name || 'Current HQ'}'</strong>{' '}
            to <strong className="text-foreground">'{name || 'New Branch'}'</strong> will update
            organization-wide attendance and timezone defaults. Do you want to proceed?
          </>
        }
        variant="default"
        confirmLabel="Switch Headquarters"
        onConfirm={confirmSwitchHq}
      />
    </>
  );
};
