import { useMutation, useQueryClient } from '@tanstack/react-query';
import { isAxiosError } from 'axios';
import { toast } from '@/components/ui/toast';
import { getErrorMessage } from '@/lib/errorUtils';
import type { SeyalFeaturesCoreHRPreOnboardingLetterPreviewResponse } from '@/api/models';
export const match = (token?: string) => ({ headers: { 'If-Match': token ?? '' } });
export function useAction() {
  const client = useQueryClient();
  return useMutation({
    mutationFn: (fn: () => Promise<unknown>) => fn(),
    onSuccess: async () => {
      await client.invalidateQueries({ queryKey: ['pre-onboarding'] });
      toast.add({ title: 'Saved', type: 'success' });
    },
    onError: async (error) => {
      if (isAxiosError(error) && error.response?.status === 412)
        await client.invalidateQueries({ queryKey: ['pre-onboarding'] });
      toast.add({
        title:
          isAxiosError(error) && error.response?.status === 412
            ? 'Another action updated this record. The latest information has been loaded.'
            : getErrorMessage(error, 'Could not complete this action.'),
        type: 'error',
      });
    },
  });
}
export function LetterPreview({
  value,
}: {
  value: SeyalFeaturesCoreHRPreOnboardingLetterPreviewResponse | null;
}) {
  return (
    value && (
      <section className="space-y-2">
        <h3>{value.subject}</h3>
        <iframe
          title="Letter preview"
          sandbox=""
          referrerPolicy="no-referrer"
          className="h-96 w-full rounded-lg border bg-white"
          srcDoc={value.body}
        />
      </section>
    )
  );
}
