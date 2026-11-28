import { DialogGrid } from '@/components/ui/dialog';
import { usePermissions } from '@/hooks/usePermissions';
import { createLookupLoaders, LookupContext } from '@/api/contextLookups';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select';
import { SearchSelect } from '@/components/common/SearchSelect';

import { getSchema } from '@/schema';
import type { AttendanceDraft } from './attendanceBatch';

export function AttendanceBatchFields({
  row,
  onChange,
}: {
  row: AttendanceDraft;
  onChange: (patch: Partial<AttendanceDraft>) => void;
}) {
  const { check } = usePermissions();
  return (
    <DialogGrid columns={2} className="gap-4">
      <div className="space-y-2">
        <Label>Branch</Label>
        <SearchSelect
          value={row.branchId ?? null}
          initialOption={
            row.branchId
              ? { value: row.branchId, label: row.branchName || 'Selected branch' }
              : null
          }
          onValueChange={(branchId) => onChange({ branchId, branchName: null })}
          loadOptions={createLookupLoaders(LookupContext.PublicHolidayTarget).loadBranchOptions}
          defaultOption={{
            value: null,
            label: 'Organization-wide',
            disabled: !check('public_holidays.manage', { global: true }).allowed,
          }}
          placeholder="Organization-wide"
          searchPlaceholder="Search branches..."
        />
      </div>
      {(['name', 'date', 'type'] as const).map((field) => {
        const metadata = getSchema('PublicHolidays')?.fields[field];
        const label = metadata?.label ?? field;
        const value = row[field];
        const id = `${row.key}-${field}`;
        if (metadata?.type === 'enum') {
          const options = metadata?.options ?? [];
          return (
            <div key={field} className="space-y-2">
              <Label htmlFor={id}>{label}</Label>
              <Select
                value={typeof value === 'string' ? value : ''}
                onValueChange={(next) => onChange({ [field]: next || null })}
              >
                <SelectTrigger id={id} className="w-full">
                  <SelectValue placeholder={`Select ${label.toLowerCase()}`}>
                    {options.find((option) => option.value === value)?.label}
                  </SelectValue>
                </SelectTrigger>
                <SelectContent>
                  {options.map((option) => (
                    <SelectItem key={option.value} value={option.value}>
                      {option.label}
                    </SelectItem>
                  ))}
                </SelectContent>
              </Select>
            </div>
          );
        }
        return (
          <div key={field} className="space-y-2">
            <Label htmlFor={id}>{label}</Label>
            <Input
              id={id}
              type={metadata?.type === 'date' ? 'date' : 'text'}
              required
              value={typeof value === 'number' || typeof value === 'string' ? value : ''}
              onChange={(event) =>
                onChange({
                  [field]: event.target.value,
                })
              }
            />
          </div>
        );
      })}
    </DialogGrid>
  );
}
