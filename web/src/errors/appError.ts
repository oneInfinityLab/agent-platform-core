export type ErrorCategory = "authentication" | "authorization" | "network" | "timeout" | "validation" | "rate-limit" | "server" | "configuration" | "unexpected";
export type AppError = {
  category: ErrorCategory; code: string; title: string; message: string; action: string;
  status?: number; retryable: boolean; reference: string; timestamp: string; operation: string;
  path?: string; correlationId?: string; technical?: string; fieldErrors?: Record<string, string[]>;
};
const safeReference = (value?: string | null) => value && /^AP-[A-F0-9]{8,32}$/i.test(value)
  ? value.toUpperCase() : `AP-${crypto.randomUUID().replaceAll("-", "").slice(0, 16).toUpperCase()}`;
const safeCorrelationId = (value?: string | null) => value && /^AP-[A-F0-9]{8,32}$/i.test(value) ? value.toUpperCase() : undefined;
export function createAppError(input: Omit<AppError, "reference" | "timestamp"> & { reference?: string; timestamp?: string }): AppError {
  return { ...input, correlationId: safeCorrelationId(input.correlationId), reference: safeReference(input.reference), timestamp: input.timestamp ?? new Date().toISOString() };
}
export function fromOidcError(errorCode: string | null | undefined, operation = "sign-in"): AppError {
  const code = errorCode?.toLowerCase() ?? "";
  if (operation === "logout") return createAppError({ category: "authentication", code: "LOGOUT_FAILED", title: "Identity-provider sign-out could not be completed", message: "This app cleared its local session, but the identity provider may still have an active session.", action: "Retry sign-out to end the identity-provider session. If you sign in again first, the provider may reuse its active session.", retryable: false, operation });
  if (code === "session_expired" || code === "login_required" || code === "invalid_grant") return createAppError({ category: "authentication", code: "AUTH_SESSION_EXPIRED", title: "Your session has expired", message: "Sign in again to continue.", action: "Choose Sign in to start a new session.", retryable: false, operation });
  if (["interaction_required", "account_action_required", "consent_required"].includes(code)) return createAppError({ category: "authentication", code: "ACCOUNT_ACTION_REQUIRED", title: "Complete account setup", message: "Your identity provider requires an account setup step before sign-in can finish.", action: "Sign in again and complete the requested identity-provider step.", retryable: false, operation });
  if (["access_denied", "login_required"].includes(code)) return createAppError({ category: "authentication", code: "AUTH_CANCELLED", title: "Sign-in was cancelled", message: "The identity provider did not complete sign-in.", action: "Choose Sign in to start again.", retryable: false, operation });
  if (code === "invalid_scope") return createAppError({ category: "configuration", code: "AUTH_SCOPE_INVALID", title: "Sign-in needs configuration", message: "The identity provider rejected a requested sign-in permission.", action: "Ask the local administrator to review the OIDC client scopes.", retryable: false, operation });
  if (code === "invalid_client" || code.includes("redirect") || code === "discovery_error") return createAppError({ category: "configuration", code: code.includes("redirect") ? "AUTH_CALLBACK_FAILED" : "OIDC_CONFIGURATION_ERROR", title: "Sign-in is unavailable", message: "The local identity provider configuration needs attention.", action: "Check that the local identity provider is healthy and its client and callback configuration are correct.", retryable: false, operation });
  return createAppError({ category: "authentication", code: "AUTH_CALLBACK_FAILED", title: "Sign-in could not be completed", message: "The identity provider response could not be validated.", action: "Start sign-in again. If it continues, share the diagnostic reference with the development team.", retryable: false, operation, technical: "OIDC callback or PKCE validation failed." });
}
export function unexpectedError(error: unknown, operation: string): AppError {
  return createAppError({ category: "unexpected", code: "UNEXPECTED_ERROR", title: "The operation could not be completed", message: "An unexpected application error occurred.", action: "Retry if the operation is safe, or share the diagnostic reference with the development team.", retryable: false, operation, technical: error instanceof Error ? error.name : "Unknown exception" });
}
