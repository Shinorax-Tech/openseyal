import { useState } from 'react';
import { Textarea } from '@/components/ui/textarea';
import { Toggle } from '@/components/ui/toggle';
import { Label } from '@/components/ui/label';
export function LiquidEditor({
  value,
  onChange,
}: {
  value: string;
  onChange: (value: string) => void;
}) {
  const [highlight, setHighlight] = useState(false);
  return (
    <div className="space-y-2">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <Label htmlFor="letter-body" className="text-xs">
          Letter body
        </Label>
        <Toggle type="button" size="sm" pressed={highlight} onPressedChange={setHighlight}>
          Highlight syntax
        </Toggle>
      </div>
      <Textarea
        id="letter-body"
        aria-label="Letter body"
        required
        maxLength={100000}
        className="field-sizing-fixed min-h-72 resize-y bg-background p-4 font-mono text-sm leading-relaxed"
        placeholder="Write your letter here…"
        value={value}
        onChange={(e) => onChange(e.target.value)}
      />
      {highlight && (
        <pre
          aria-label="Highlighted letter source"
          className="max-h-64 overflow-auto rounded-lg bg-muted p-3 text-xs whitespace-pre-wrap"
        >
          {value.split(/({{[\s\S]*?}}|{%[\s\S]*?%})/g).map((part, i) => (
            <span
              key={i}
              className={
                part.startsWith('{{')
                  ? 'text-primary'
                  : part.startsWith('{%')
                    ? 'text-info'
                    : undefined
              }
            >
              {part}
            </span>
          ))}
        </pre>
      )}
    </div>
  );
}
