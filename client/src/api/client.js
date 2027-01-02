const TOKEN_KEY = 'taskmanager.token'

export const getToken = () => sessionStorage.getItem(TOKEN_KEY)
export const setToken = (token) =>
  token ? sessionStorage.setItem(TOKEN_KEY, token) : sessionStorage.removeItem(TOKEN_KEY)

let onSessionExpired = () => {}
export const setSessionExpiredHandler = (handler) => {
  onSessionExpired = handler
}

export class ApiError extends Error {
  constructor(message, status) {
    super(message)
    this.status = status
  }
}

async function toError(response) {
  let message = `Request failed (${response.status}).`
  if (response.status === 429) message = 'Too many attempts. Wait a minute and try again.'
  try {
    const problem = await response.json()
    const fieldErrors = Object.values(problem.errors ?? {}).flat()
    message = fieldErrors.length ? fieldErrors.join(' ') : problem.title || message
  } catch {
    // Not a JSON body: keep the generic message.
  }
  return new ApiError(message, response.status)
}

async function send(path, { method = 'GET', body } = {}) {
  const token = getToken()
  const headers = {}
  if (token) headers.Authorization = `Bearer ${token}`
  if (body !== undefined) headers['Content-Type'] = 'application/json'

  let response
  try {
    response = await fetch(`/api${path}`, {
      method,
      headers,
      body: body === undefined ? undefined : JSON.stringify(body),
    })
  } catch {
    throw new ApiError('Cannot reach the server. Check that the API is running.', 0)
  }

  if (!response.ok) {
    // A late 401 from an earlier session must not sign out the current one.
    if (response.status === 401 && token && token === getToken()) onSessionExpired()
    throw await toError(response)
  }
  return response
}

async function json(path, options) {
  const response = await send(path, options)
  return response.status === 204 ? null : response.json()
}

export const api = {
  get: (path) => json(path),
  post: (path, body) => json(path, { method: 'POST', body }),
  put: (path, body) => json(path, { method: 'PUT', body }),
  delete: (path) => json(path, { method: 'DELETE' }),
  download: async (path) => (await send(path)).blob(),
}
