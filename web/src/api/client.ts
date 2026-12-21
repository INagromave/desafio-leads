/** RFC 9457 problem details, as returned by the API on every failure. */
interface ProblemDetails {
  status?: number
  title?: string
  detail?: string
  /** Stable error code added by the API (e.g. "Lead.NotPending"). */
  code?: string
}

export class ApiError extends Error {
  readonly status: number
  readonly code: string | undefined

  constructor(status: number, message: string, code?: string) {
    super(message)
    this.name = 'ApiError'
    this.status = status
    this.code = code
  }
}

export async function request<T>(path: string, init: RequestInit = {}): Promise<T> {
  const response = await fetch(path, {
    ...init,
    headers: { Accept: 'application/json', ...init.headers },
  })

  if (!response.ok) {
    throw await toApiError(response)
  }

  return (response.status === 204 ? undefined : await response.json()) as T
}

async function toApiError(response: Response): Promise<ApiError> {
  const isJson = response.headers.get('content-type')?.includes('json') ?? false
  const problem: ProblemDetails = isJson ? await response.json().catch(() => ({})) : {}
  const message = problem.detail ?? problem.title ?? `Request failed with status ${response.status}.`
  return new ApiError(response.status, message, problem.code)
}
