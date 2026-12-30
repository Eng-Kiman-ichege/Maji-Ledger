/**
 * Maji Ledger API client — centralised base configuration.
 * Automatically attaches JWT Bearer token from localStorage.
 */
function getApiBaseUrl(): string {
  // In the browser, use same-origin relative URLs (/api/*) which Next.js rewrites
  // proxy to the backend on port 5266. This avoids CORS errors when sharing via
  // VS Code Dev Tunnels (*.devtunnels.ms) or accessing over LAN/ngrok.
  if (typeof window !== "undefined") {
    return "";
  }
  return process.env.NEXT_PUBLIC_API_BASE_URL ?? "http://localhost:5266";
}

export class ApiError extends Error {
  constructor(
    public readonly status: number,
    message: string
  ) {
    super(message);
    this.name = "ApiError";
  }
}

function getAuthHeaders(): Record<string, string> {
  if (typeof window === "undefined") return {};
  const headers: Record<string, string> = {};
  const token = localStorage.getItem("maji_token");
  if (token) headers.Authorization = `Bearer ${token}`;
  const stepUp = sessionStorage.getItem("maji_stepup_token");
  if (stepUp) headers["X-StepUp-Token"] = stepUp;
  return headers;
}

async function request<T>(
  path: string,
  init?: RequestInit
): Promise<T> {
  const controller = new AbortController();
  const timer = setTimeout(() => controller.abort(), 30000);
  let res: Response;
  try {
    res = await fetch(`${getApiBaseUrl()}${path}`, {
      headers: {
        "Content-Type": "application/json",
        ...getAuthHeaders(),
        ...init?.headers,
      },
      signal: init?.signal ?? controller.signal,
      ...init,
    });
  } catch (err: unknown) {
    if (err instanceof DOMException && err.name === "AbortError") {
      throw new ApiError(408, "Request timed out. Please check that the backend server is running.");
    }
    throw new ApiError(0, "Unable to reach the backend server. Please verify it is running on port 5266.");
  } finally {
    clearTimeout(timer);
  }

  if (res.status === 401) {
    // Token expired or invalid → force logout
    if (typeof window !== "undefined") {
      localStorage.removeItem("maji_token");
      localStorage.removeItem("maji_user");
      window.location.href = "/login";
    }
    throw new ApiError(401, "Session expired. Please log in again.");
  }

  if (!res.ok) {
    const body = await res.text().catch(() => "");
    let friendlyMessage = body || res.statusText;
    if (body) {
      try {
        const parsed = JSON.parse(body) as {
          detail?: string;
          message?: string;
          title?: string;
          errors?: Record<string, string[] | string>;
        };
        if (parsed.detail) {
          friendlyMessage = parsed.detail;
        } else if (parsed.message) {
          friendlyMessage = parsed.message;
        } else if (parsed.errors && typeof parsed.errors === "object") {
          const firstKey = Object.keys(parsed.errors)[0];
          const firstVal = firstKey ? parsed.errors[firstKey] : undefined;
          const msg = Array.isArray(firstVal) ? firstVal[0] : firstVal;
          friendlyMessage = msg || parsed.title || body;
        } else if (parsed.title) {
          friendlyMessage = parsed.title;
        }
      } catch {
        // Non-JSON response body; keep raw text
      }
    }
    throw new ApiError(res.status, friendlyMessage);
  }

  // 204 No Content
  if (res.status === 204) return undefined as unknown as T;

  return res.json() as Promise<T>;
}

export const api = {
  get: <T>(path: string) => request<T>(path),
  post: <T>(path: string, body: unknown) =>
    request<T>(path, { method: "POST", body: JSON.stringify(body) }),
  put: <T>(path: string, body: unknown) =>
    request<T>(path, { method: "PUT", body: JSON.stringify(body) }),
  patch: <T>(path: string, body?: unknown) =>
    request<T>(path, { method: "PATCH", body: body ? JSON.stringify(body) : undefined }),
  delete: <T>(path: string) => request<T>(path, { method: "DELETE" }),
};
