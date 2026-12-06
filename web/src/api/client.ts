import { createAppError, type AppError } from "../errors/appError";

export type AuthSession = {
  getAccessToken: () => Promise<string | null>;
  clearSession: () => Promise<void>;
};

export class ApiRequestError extends Error {
  constructor(readonly appError: AppError) {
    super(appError.message);
    this.name = "ApiRequestError";
  }
}

type ApiOptions = { method?: "GET" | "POST"; body?: unknown; timeoutMs?: number };

const STATUS_ERROR_CODES: Record<number, string> = {
  400: "VALIDATION_FAILED",
  401: "AUTHENTICATION_REQUIRED",
  403: "ACCESS_DENIED",
  404: "NOT_FOUND",
  408: "API_TIMEOUT",
  409: "REQUEST_CONFLICT",
  422: "VALIDATION_FAILED",
  429: "RATE_LIMITED",
  500: "UNEXPECTED_ERROR",
  502: "API_UNAVAILABLE",
  503: "API_UNAVAILABLE",
  504: "API_TIMEOUT"
};

const AUTH_FAILURE_COPY: Record<string, readonly [string, string, string]> = {
  TOKEN_EXPIRED: [
    "Your session has expired",
    "The API reports that the access token has expired.",
    "Sign in again to continue."
  ],
  TOKEN_INVALID: [
    "The API rejected this access token",
    "The API could not validate the token. Your in-memory sign-in has been cleared.",
    "Sign in again. If it continues, share the diagnostic reference with the development team."
  ],
  TOKEN_ISSUER_INVALID: [
    "The API rejected the token issuer",
    "The access token issuer does not match the API configuration.",
    "Check that the API is running with the expected OIDC issuer settings."
  ],
  TOKEN_AUDIENCE_INVALID: [
    "The API rejected the token audience",
    "The access token was not issued for this API audience.",
    "Check the identity provider audience mapping and API audience configuration."
  ],
  TOKEN_SIGNATURE_INVALID: [
    "The API could not verify the token signature",
    "The API could not verify the access token with the configured signing keys.",
    "Check identity provider availability and the API's configured issuer/JWKS connection."
  ],
  TOKEN_SIGNING_KEY_UNAVAILABLE: [
    "The API could not verify the token signature",
    "The API could not verify the access token with the configured signing keys.",
    "Check identity provider availability and the API's configured issuer/JWKS connection."
  ],
  OIDC_METADATA_UNAVAILABLE: [
    "The API cannot reach the identity provider",
    "The API could not retrieve OIDC discovery metadata or signing keys.",
    "Check identity provider health and HTTPS certificate trust in the API process."
  ],
  OIDC_CONFIGURATION_ERROR: [
    "The API identity configuration needs attention",
    "The API could not use the configured OIDC discovery metadata.",
    "Check that the API OIDC profile, issuer, and JWKS settings match the identity provider."
  ],
  OIDC_METADATA_INVALID: [
    "The API identity configuration needs attention",
    "The API could not use the configured OIDC discovery metadata.",
    "Check that the API OIDC profile, issuer, and JWKS settings match the identity provider."
  ],
  TOKEN_CLAIM_INTEGRITY_FAILED: [
    "The API rejected the identity claims",
    "The identity provider did not supply a consistent subject, tenant, or permission claim set.",
    "Check the user's profile and explicit application permission mapping. Do not rely on implicit role expansion."
  ],
  TOKEN_IDENTITY_CLAIMS_INVALID: [
    "The API rejected the identity claims",
    "The identity provider did not supply a consistent subject, tenant, or permission claim set.",
    "Check the user's profile and explicit application permission mapping. Do not rely on implicit role expansion."
  ],
  API_AUTHENTICATION_FAILED: [
    "The API could not authenticate this request",
    "The API may not be using the expected OIDC authentication profile.",
    "Check the API startup environment and OIDC configuration. Your sign-in remains active."
  ]
};

const DEFAULT_AUTH_FAILURE: readonly [string, string, string] = [
  "Sign-in is required",
  "The API did not receive a valid authenticated identity.",
  "Sign in to continue."
];

const requestReference = (operation: string) =>
  createAppError({ category: "unexpected", code: "REQUEST", title: "", message: "", action: "", retryable: false, operation }).reference;

const operationFromPath = (path: string) =>
  path.split("?")[0].replace(/^\/+/, "").replaceAll("/", ".") || "api.request";

const responseRequestIds = new WeakMap<Response, string>();

export async function publicRequest(path: string, signal?: AbortSignal): Promise<{ response: Response; requestId: string }> {
  const requestId = requestReference("health");
  try {
    const response = await fetch(path, { signal, headers: { "X-Correlation-ID": requestId } });
    responseRequestIds.set(response, requestId);
    return { response, requestId };
  } catch (error) {
    if (signal?.aborted) throw error;
    throw new ApiRequestError(
      createAppError({
        category: "network",
        code: "API_UNAVAILABLE",
        title: "Agent Platform API could not be reached",
        message: "The local API is not responding. Your sign-in session is unchanged.",
        action: "Check that the local API is running, then retry.",
        retryable: true,
        operation: "health",
        path: path.split("?")[0],
        reference: requestId,
        correlationId: requestId,
        technical: "Network request failed."
      })
    );
  }
}

export async function parseJsonResponse<T>(response: Response, operation: string, path: string, retryable = false): Promise<T> {
  try {
    return (await response.json()) as T;
  } catch {
    const reference = response.headers.get("X-Correlation-ID") ?? responseRequestIds.get(response);
    throw new ApiRequestError(
      createAppError({
        category: "unexpected",
        code: "UNEXPECTED_ERROR",
        title: "Agent Platform returned an unreadable response",
        message: "The operation could not be confirmed because the API response was not valid JSON.",
        action: "Retry only if the operation is safe. Share the diagnostic reference if this continues.",
        status: response.status,
        retryable,
        operation,
        path: path.split("?")[0],
        correlationId: reference,
        reference,
        technical: "Malformed JSON response."
      })
    );
  }
}

export async function protectedRequest(path: string, auth: AuthSession, options: ApiOptions = {}): Promise<Response> {
  const method = options.method ?? "GET";
  const cleanPath = path.split("?")[0];
  const operation = operationFromPath(cleanPath);
  const requestId = requestReference(operation);

  let token: string | null;
  try {
    token = await auth.getAccessToken();
  } catch {
    await auth.clearSession();
    throw new ApiRequestError(
      createAppError({
        category: "authentication",
        code: "TOKEN_ACQUISITION_FAILED",
        title: "Your sign-in session could not be restored",
        message: "The current sign-in could not provide a valid access token.",
        action: "Start sign-in again. If the identity provider is unavailable, check that it is healthy.",
        retryable: false,
        operation,
        path: cleanPath,
        reference: requestId,
        correlationId: requestId,
        technical: "In-memory access token lookup failed."
      })
    );
  }

  if (!token) {
    await auth.clearSession();
    throw new ApiRequestError(
      createAppError({
        category: "authentication",
        code: "AUTH_SESSION_EXPIRED",
        title: "Your session has expired",
        message: "Sign in again to continue.",
        action: "Sign in again to continue.",
        retryable: false,
        operation,
        path: cleanPath,
        reference: requestId,
        correlationId: requestId
      })
    );
  }

  const controller = new AbortController();
  const timeout = setTimeout(() => controller.abort(), options.timeoutMs ?? 15000);
  const headers = new Headers({ Authorization: `Bearer ${token}`, "X-Correlation-ID": requestId });
  if (options.body !== undefined) headers.set("Content-Type", "application/json");

  try {
    const response = await fetch(path, {
      method,
      headers,
      body: options.body === undefined ? undefined : JSON.stringify(options.body),
      signal: controller.signal
    });
    responseRequestIds.set(response, requestId);
    if (response.ok) return response;

    let problem: Record<string, unknown> = {};
    try {
      problem = (await response.clone().json()) as Record<string, unknown>;
    } catch {
      /* status mapping remains safe */
    }

    const status = response.status;
    const correlationId = response.headers.get("X-Correlation-ID") ?? requestId;
    const category =
      status === 401
        ? "authentication"
        : status === 403
          ? "authorization"
          : status === 408 || status === 504
            ? "timeout"
            : status === 400 || status === 409 || status === 422
              ? "validation"
              : status === 429
                ? "rate-limit"
                : status >= 500
                  ? "server"
                  : "unexpected";
    const code =
      typeof problem.code === "string" && /^[A-Z][A-Z0-9_]{0,63}$/.test(problem.code)
        ? problem.code
        : STATUS_ERROR_CODES[status] ?? "UNEXPECTED_ERROR";
    const common = {
      category: category as AppError["category"],
      code,
      status,
      retryable: (status === 408 || status === 429 || status === 502 || status === 503 || status === 504) && method === "GET",
      operation,
      path: cleanPath,
      correlationId,
      reference: correlationId
    };

    if (status === 401) {
      if (["TOKEN_EXPIRED", "TOKEN_INVALID", "AUTHENTICATION_REQUIRED"].includes(code)) {
        await auth.clearSession();
      }
      const [title, message, action] = AUTH_FAILURE_COPY[code] ?? DEFAULT_AUTH_FAILURE;
      const isConfigurationFailure =
        code.includes("ISSUER") ||
        code.includes("AUDIENCE") ||
        code.includes("SIGNATURE") ||
        code.includes("SIGNING") ||
        code.startsWith("OIDC_") ||
        code.includes("CLAIM") ||
        code === "API_AUTHENTICATION_FAILED";

      throw new ApiRequestError(
        createAppError({
          ...common,
          category: isConfigurationFailure ? "configuration" : "authentication",
          title,
          message,
          action,
          retryable: false
        })
      );
    }

    if (status === 403) {
      throw new ApiRequestError(
        createAppError({
          ...common,
          title: "Access denied",
          message: "You don't have permission to perform this operation.",
          action: "Contact your administrator if you need access.",
          retryable: false
        })
      );
    }

    const copy =
      status === 400 || status === 409 || status === 422
        ? (["validation", "Some information needs attention.", "Review the highlighted fields."] as const)
        : status === 429
          ? (["rate-limit", "Too many requests", "Wait briefly before trying again."] as const)
          : status === 408 || status === 504
            ? (["timeout", "The request took too long", "Check API availability, then retry if safe."] as const)
            : status === 502 || status === 503
              ? (["network", "Agent Platform is temporarily unavailable", "Check that the local API is running, then retry."] as const)
              : (["server", "The operation could not be completed", "Share the diagnostic reference with the development team."] as const);

    throw new ApiRequestError(
      createAppError({
        ...common,
        category: copy[0] as AppError["category"],
        title: copy[1],
        message: copy[2],
        action: copy[2],
        technical: `HTTP ${status}`,
        fieldErrors:
          typeof problem.errors === "object" && problem.errors !== null
            ? (problem.errors as Record<string, string[]>)
            : undefined
      })
    );
  } catch (error) {
    if (error instanceof ApiRequestError) throw error;
    const timedOut = error instanceof DOMException && error.name === "AbortError";
    throw new ApiRequestError(
      createAppError({
        category: timedOut ? "timeout" : "network",
        code: timedOut ? "API_TIMEOUT" : "API_UNAVAILABLE",
        title: timedOut ? "The request took too long" : "Agent Platform could not be reached",
        message: timedOut
          ? "Check API availability and retry if the operation is safe."
          : "Check that the local API is running and your connection is available.",
        action: timedOut ? "Retry if the operation is safe." : "Check the local API, then retry.",
        retryable: method === "GET",
        operation,
        path: cleanPath,
        reference: requestId,
        correlationId: requestId,
        technical: timedOut ? "Request timeout." : "Network request failed."
      })
    );
  } finally {
    clearTimeout(timeout);
  }
}
