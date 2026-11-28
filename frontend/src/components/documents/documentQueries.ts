import { useQuery, type QueryClient } from '@tanstack/react-query';
import {
  getSeyalFeaturesFilesAttachmentsGetEmployeeDocumentChecklistEndpointQueryKey as employeeKey,
  getSeyalFeaturesFilesAttachmentsGetMyDocumentChecklistEndpointQueryKey as selfKey,
  seyalFeaturesFilesAttachmentsGetEmployeeDocumentChecklistEndpoint as getEmployeeChecklist,
  seyalFeaturesFilesAttachmentsGetMyDocumentChecklistEndpoint as getMyChecklist,
} from '@/api/endpoints/core-hr/core-hr';

export function useDocumentChecklist(employeeId?: string, selfService = false, enabled = true) {
  return useQuery({
    queryKey: selfService ? selfKey() : employeeKey(employeeId ?? ''),
    queryFn: ({ signal }) =>
      selfService
        ? getMyChecklist(undefined, signal)
        : getEmployeeChecklist(employeeId!, undefined, signal),
    enabled: enabled && (selfService || Boolean(employeeId)),
  });
}

export function invalidateDocuments(client: QueryClient) {
  return client.invalidateQueries({
    predicate: ({ queryKey }) =>
      queryKey.some(
        (key) =>
          typeof key === 'string' &&
          (key.includes('/document-checklist') || key.startsWith('/api/v1/files/attachments')),
      ),
  });
}
