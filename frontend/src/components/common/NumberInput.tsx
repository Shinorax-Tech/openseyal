import { useState, type ComponentProps } from 'react';
import { Input } from '@/components/ui/input';

type NumberInputProps = Omit<ComponentProps<typeof Input>, 'type' | 'value' | 'defaultValue'> & {
  value: string | number | null | undefined;
};

/** Keeps the editing text even when a caller converts an empty string to zero. */
export function NumberInput({ value, onChange, ...props }: NumberInputProps) {
  const [draft, setDraft] = useState({ value, text: String(value ?? '') });

  if (!Object.is(value, draft.value)) {
    // Preserve incomplete edits and decimal formatting when the numeric value agrees.
    const matches =
      typeof value === 'number' ? Number(draft.text) === value : draft.text === String(value ?? '');
    setDraft({ value, text: matches ? draft.text : String(value ?? '') });
  }

  return (
    <Input
      {...props}
      type="number"
      value={draft.text}
      onChange={(event) => {
        setDraft({ value, text: event.target.value });
        onChange?.(event);
      }}
    />
  );
}
