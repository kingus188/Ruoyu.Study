/**
 * Shared URL utilities for portals whose `import.meta.env.BASE_URL` is relative
 * (teacher_portal / assistant_portal use `BASE_URL = './'`).
 *
 * user_portal uses `BASE_URL = '/'` and therefore talks to `/api/...` directly;
 * it does not need these helpers.
 */

/**
 * Prefix a path with the configured Vite base URL, collapsing accidental
 * double slashes (e.g. `./` + `/api/...` -> `./api/...`).
 */
export function apiUrl(path: string): string {
  const base = import.meta.env.BASE_URL
  return `${base}${path}`.replace(/\/\//g, '/')
}

/**
 * Resolve an image URL returned by the backend.
 *
 * - Absolute `/api/...` paths are rebased through `apiUrl` so they work under
 *   relative `BASE_URL` deployments.
 * - Other values (data URLs, absolute external URLs) are returned as-is.
 * - Empty / nullish values return `undefined`.
 */
export function resolveImageUrl(url: string | undefined | null): string | undefined {
  if (!url) return undefined
  if (url.startsWith('/api/')) {
    return apiUrl(url.slice(1))
  }
  return url
}
