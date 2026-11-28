import { useQuery } from '@tanstack/react-query';
import { useDebounce } from '@/hooks/useDebounce';
import { previewAudience, type AudienceOptions, type AudiencePreviewInput } from './api';
import { audienceValid, draftInput, type AudienceDraft } from './audienceModel';
import { requestHeaders, useAnnouncementContext } from './shared';

export function useAudiencePreview(
  draft: AudienceDraft,
  options: AudienceOptions,
  announcementId?: string,
  active = true,
) {
  const { scope, enabled } = useAnnouncementContext();
  const valid = audienceValid(draft, options.maxTargetsPerDimension, options.maxAudienceGroups);
  const signature = JSON.stringify({ ...draftInput(draft), announcementId });
  const settled = useDebounce(signature, 400);
  const current = settled === signature;
  const query = useQuery({
    queryKey: [...scope, 'audience', 'preview', settled],
    queryFn: ({ signal }) =>
      previewAudience(JSON.parse(settled) as AudiencePreviewInput, { ...requestHeaders(), signal }),
    enabled: enabled && active && valid && current,
    retry: false,
  });
  return {
    query,
    valid,
    current,
    signature,
    data: active && current && valid && !query.isError ? query.data : undefined,
    busy: active && valid && (!current || query.isFetching),
  };
}
