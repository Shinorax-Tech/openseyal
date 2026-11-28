import { Label } from '@/components/ui/label';
import { Switch } from '@/components/ui/switch';

interface IncludeDeletedToggleProps {
  id: string;
  checked: boolean;
  onCheckedChange: (checked: boolean) => void;
}

export function IncludeDeletedToggle({ id, checked, onCheckedChange }: IncludeDeletedToggleProps) {
  return (
    <div className="flex h-8 items-center gap-2 rounded-lg border border-border bg-card px-2.5">
      <Switch id={id} checked={checked} onCheckedChange={onCheckedChange} className="scale-90" />
      <Label
        htmlFor={id}
        className="cursor-pointer text-xs font-medium whitespace-nowrap text-muted-foreground"
      >
        Show deleted
      </Label>
    </div>
  );
}
