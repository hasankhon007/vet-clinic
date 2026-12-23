// Fakes the network. The application's own client, components and hooks stay real.
import { vi } from 'vitest'

export interface FakeRequest {
  method: string
  path: string
  authorization: string | null
  body: unknown
}

type Handler = (request: FakeRequest) => Response

/** Answers requests by "METHOD /path" and records them. An unexpected request gets a 404. */
export function fakeApi(routes: Record<string, Handler>) {
  const requests: FakeRequest[] = []
  const allRoutes: Record<string, Handler> = {
    'GET /api/health': () => new Response('Healthy'),
    ...routes,
  }

  vi.stubGlobal('fetch', (path: string, init: RequestInit = {}) => {
    const request: FakeRequest = {
      method: init.method ?? 'GET',
      path,
      authorization: new Headers(init.headers).get('Authorization'),
      body: typeof init.body === 'string' ? JSON.parse(init.body) : undefined,
    }
    requests.push(request)
    const handler = allRoutes[`${request.method} ${path}`]
    return Promise.resolve(handler ? handler(request) : problem(404))
  })

  return { requests }
}

export function json(body: unknown): Response {
  return Response.json(body)
}

export function problem(status: number, extra: { detail?: string; errors?: Record<string, string[]> } = {}): Response {
  return new Response(JSON.stringify({ status, ...extra }), {
    status,
    headers: { 'Content-Type': 'application/problem+json' },
  })
}
