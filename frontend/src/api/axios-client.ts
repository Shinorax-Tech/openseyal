import axios, { AxiosError, AxiosRequestConfig } from 'axios';
import { v7 as uuidv7 } from 'uuid';

export const API_BASE_URL = import.meta.env.VITE_API_URL || window.location.origin;

export const AXIOS_INSTANCE = axios.create({
  baseURL: `${API_BASE_URL}/api/v1`,
  headers: {
    'Content-Type': 'application/json',
  },
});

type SeyalRequestConfig = AxiosRequestConfig & {
  skipClerkAuth?: boolean;
  sessionEpoch?: number;
  _retry?: boolean;
  skipCachedConcurrency?: boolean;
};
type ClerkTokenGetter = (options?: { skipCache?: boolean }) => Promise<string | null>;

// Clerk Token Holder
let clerkTokenGetter: ClerkTokenGetter | null = null;
export const setClerkTokenGetter = (fn: ClerkTokenGetter | null) => {
  clerkTokenGetter = fn;
};

// Concurrency Token Cache (resourceId/URL -> concurrencyToken)
const concurrencyTokens = new Map<string, string>();
let sessionEpoch = 0;

export const clearConcurrencyTokens = () => {
  sessionEpoch++;
  concurrencyTokens.clear();
};

export const setConcurrencyToken = (resourceIdOrUrl: string, token?: string | null) => {
  if (token && typeof token === 'string' && token.trim()) {
    const clean = token.trim().replace(/^"|"$/g, '');
    concurrencyTokens.set(resourceIdOrUrl, clean);
  }
};

export const getConcurrencyToken = (resourceIdOrUrl: string): string | undefined => {
  return concurrencyTokens.get(resourceIdOrUrl);
};

// 1. Request Interceptor: Auth, Idempotency, and If-Match
AXIOS_INSTANCE.interceptors.request.use(async (config) => {
  const epoch = sessionEpoch;
  (config as SeyalRequestConfig).sessionEpoch = epoch;
  // Strip duplicate /api/v1 if present in URL since baseURL already ends with /api/v1
  if (config.url?.startsWith('/api/v1/')) {
    config.url = config.url.replace('/api/v1', '');
  } else if (config.url === '/api/v1') {
    config.url = '';
  }

  // Handle FormData Content-Type removal so browser sets boundary
  if (typeof FormData !== 'undefined' && config.data instanceof FormData && config.headers) {
    delete config.headers['Content-Type'];
  }

  // A. Inject Clerk JWT
  if (clerkTokenGetter && !(config as SeyalRequestConfig).skipClerkAuth) {
    const forceRefresh = (config as SeyalRequestConfig)._retry === true;
    const token = await clerkTokenGetter(forceRefresh ? { skipCache: true } : undefined);
    if (epoch !== sessionEpoch) throw new axios.CanceledError('Session changed');
    if (token) {
      config.headers = config.headers || {};
      config.headers.Authorization = `Bearer ${token}`;
    }
  }

  const method = config.method?.toLowerCase() || '';
  const isMutation = ['post', 'put', 'patch', 'delete'].includes(method);

  // B. Auto-Inject Idempotency-Key on all mutations
  if (isMutation) {
    config.headers = config.headers || {};
    const existing = Object.keys(config.headers).find((k) => k.toLowerCase() === 'idempotency-key');
    if (!existing || !config.headers[existing]) {
      config.headers['Idempotency-Key'] = uuidv7();
    }
  }

  // C. Concurrency Control: If-Match Injection & Formatting
  config.headers = config.headers || {};
  let ifMatch = config.headers['If-Match'] || config.headers['if-match'];

  // Check if token was provided inside data payload without modifying config.data
  if (
    !ifMatch &&
    config.data &&
    typeof config.data === 'object' &&
    !(config.data instanceof FormData)
  ) {
    if (config.data.concurrencyToken) {
      ifMatch = config.data.concurrencyToken;
    } else if (config.data.ifMatch) {
      ifMatch = config.data.ifMatch;
    }
  }

  // Check if token is cached for URL or for any UUID present in the URL
  if (
    !ifMatch &&
    config.url &&
    !(config as SeyalRequestConfig).skipCachedConcurrency &&
    !/^\/announcements(?:\/|$)/.test(config.url)
  ) {
    if (concurrencyTokens.has(config.url)) {
      ifMatch = concurrencyTokens.get(config.url);
    } else {
      const uuidMatch = config.url.match(
        /[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}/,
      );
      if (uuidMatch && concurrencyTokens.has(uuidMatch[0])) {
        ifMatch = concurrencyTokens.get(uuidMatch[0]);
      }
    }
  }

  // Auto-format If-Match header with quotes
  if (ifMatch && typeof ifMatch === 'string' && ifMatch.trim()) {
    const raw = ifMatch.trim().replace(/^"|"$/g, '');
    config.headers['If-Match'] = `"${raw}"`;
    if ('if-match' in config.headers) {
      delete config.headers['if-match'];
    }
  }

  return config;
});

// 2. Response Interceptor: 207 Multi-Status, Concurrency Caching, 403 Token Retry
AXIOS_INSTANCE.interceptors.response.use(
  (response) => {
    if ((response.config as SeyalRequestConfig).sessionEpoch !== sessionEpoch)
      throw new axios.CanceledError('Session changed');
    if (typeof window !== 'undefined' && response.config.method?.toLowerCase() === 'get') {
      window.dispatchEvent(
        new CustomEvent('seyal:access-confirmed', { detail: { url: response.config.url } }),
      );
    }

    // 207 Multi-Status handling for batch endpoints
    if (response.status === 207 && response.data) {
      const { successful = [], failed = [] } = response.data;
      if (failed.length > 0) {
        console.warn(
          `Batch partially completed: ${successful.length} succeeded, ${failed.length} failed.`,
          failed,
        );
      }
    }

    if (
      typeof window !== 'undefined' &&
      ['post', 'put', 'patch', 'delete'].includes(response.config.method?.toLowerCase() || '') &&
      /^\/(?:roles(?:\/|$)|employees\/(?:[^/]+\/(?:roles|supervisors|transfers|initial-assignment)(?:\/|$)|roles\/batch|batch\/supervisors))/.test(
        response.config.url || '',
      )
    ) {
      window.dispatchEvent(new Event('seyal:access-refresh'));
    }

    // Announcements keep management and receipt tokens in separate scoped query caches.
    if (/^\/announcements(?:\/|$)/.test(response.config.url || '')) return response;

    const etag = response.headers.etag;
    if (typeof etag === 'string' && response.config.url) {
      setConcurrencyToken(response.config.url, etag);
    }

    // Cache concurrency tokens from resources, paginated lists, and batch successes.
    const responseData: unknown = response.data;
    if (responseData && typeof responseData === 'object') {
      const data = responseData as Record<string, unknown>;
      const resources: unknown[] = Array.isArray(data.data)
        ? data.data
        : Array.isArray(data.successful)
          ? data.successful
          : [data];

      for (const resource of resources) {
        if (!resource || typeof resource !== 'object') continue;
        const item = resource as Record<string, unknown>;
        const token = item.concurrencyToken;
        if (!token || typeof token !== 'string') continue;

        const clean = token.trim().replace(/^"|"$/g, '');
        const id = item.id ?? (response.config.url === '/me' ? item.employeeId : undefined);
        if (typeof id === 'string' && id) {
          concurrencyTokens.set(id, clean);
        }

        if (resource === data && response.config?.url) {
          concurrencyTokens.set(response.config.url, clean);
        }
      }
    }

    return response;
  },
  async (error: AxiosError) => {
    const originalRequest = error.config as SeyalRequestConfig | undefined;
    if (originalRequest && originalRequest.sessionEpoch !== sessionEpoch)
      return Promise.reject(new axios.CanceledError('Session changed'));

    // Retry GET once on 403 if token refresh resolves permission/claims sync
    if (
      error.response?.status === 403 &&
      originalRequest &&
      !originalRequest._retry &&
      originalRequest.method?.toLowerCase() === 'get'
    ) {
      originalRequest._retry = true;
      if (clerkTokenGetter && !originalRequest.skipClerkAuth) {
        const epoch = sessionEpoch;
        const freshToken = await clerkTokenGetter({ skipCache: true });
        if (epoch !== sessionEpoch)
          return Promise.reject(new axios.CanceledError('Session changed'));
        if (freshToken) {
          originalRequest.headers = originalRequest.headers || {};
          originalRequest.headers.Authorization = `Bearer ${freshToken}`;
          return AXIOS_INSTANCE(originalRequest);
        }
      }
    }

    if (
      error.response?.status === 403 &&
      originalRequest?.url !== '/me' &&
      typeof window !== 'undefined'
    ) {
      window.dispatchEvent(
        new CustomEvent('seyal:access-denied', { detail: { url: originalRequest?.url } }),
      );
    }

    // Let 412 Precondition Failed reject cleanly so caller can surface conflict and refresh
    return Promise.reject(error);
  },
);

// Custom Mutator Function signature required by Orval
export const customInstance = <T>(
  config: AxiosRequestConfig,
  options?: SeyalRequestConfig,
): Promise<T> => {
  const source = axios.CancelToken.source();
  const promise = AXIOS_INSTANCE({
    ...config,
    ...options,
    headers: {
      ...config.headers,
      ...options?.headers,
    },
    cancelToken: source.token,
  }).then(({ data }) => data);

  // @ts-expect-error Orval cancelable promise
  promise.cancel = () => {
    source.cancel('Query was cancelled');
  };

  return promise;
};

export default customInstance;
