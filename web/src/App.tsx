import { useCallback, useEffect, useState, type FormEvent } from "react";
import { oidcConfigured } from "./auth/oidc";
import { useAuth } from "./auth/AuthProvider";
import { protectedRequest, publicRequest, parseJsonResponse, ApiRequestError } from "./api/client";
import { createAppError, unexpectedError, type AppError } from "./errors/appError";
import { DiagnosticNotice } from "./errors/DiagnosticNotice";

type ApiHealth = { status: string };
type AgentResponse = { message: string; modelProvider: string; createdAt: string };
export default function App() {
  const auth = useAuth();
  const [health, setHealth] = useState<"checking" | "online" | "offline">("checking");
  const [message, setMessage] = useState("Hello from the local shell");
  const [result, setResult] = useState<string | null>(null);
  const [requestError, setRequestError] = useState<AppError | null>(null);
  const [healthError, setHealthError] = useState<AppError | null>(null);
  const [accessStatus, setAccessStatus] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  const checkHealth = useCallback(async (signal?: AbortSignal) => {
    setHealth("checking"); setHealthError(null);
    try {
      const { response, requestId } = await publicRequest("/api/health", signal);
      if (!response.ok) {
        setHealth("offline");
        const correlationId = response.headers.get("X-Correlation-ID") ?? requestId;
        setHealthError(createAppError({ category: response.status >= 500 ? "network" : "unexpected", code: response.status === 503 ? "API_UNAVAILABLE" : "UNEXPECTED_ERROR", title: "Agent Platform API is unavailable", message: "The local API did not return a healthy response.", action: "Check that the local API is running, then retry.", status: response.status, retryable: true, operation: "health", path: "/api/health", correlationId, reference: correlationId }));
        return;
      }
      const body = await parseJsonResponse<ApiHealth>(response, "health", "/api/health", true);
      setHealth(body.status === "ok" ? "online" : "offline");
    } catch (error) {
      if (error instanceof DOMException && error.name === "AbortError") return;
      setHealth("offline");
      if (error instanceof ApiRequestError) { setHealthError(error.appError); return; }
      setHealthError(createAppError({ category: "network", code: "API_UNAVAILABLE", title: "Agent Platform API could not be reached", message: "The local API is not responding. Your sign-in session is unchanged.", action: "Check that the local API is running, then retry.", retryable: true, operation: "health", path: "/api/health", technical: "Network request failed." }));
    }
  }, []);
  useEffect(() => { const controller = new AbortController(); void checkHealth(controller.signal); return () => controller.abort(); }, [checkHealth]);

  const showFailure = (error: unknown, operation: string) => setRequestError(error instanceof ApiRequestError ? error.appError : unexpectedError(error, operation));
  const checkAccess = async (path: string, label: string) => {
    setRequestError(null); setAccessStatus(null); setBusy(true);
    try { await protectedRequest(path, auth); setAccessStatus(`${label}: allowed`); }
    catch (error) { showFailure(error, `check-${label.toLowerCase().replaceAll(" ", "-")}`); }
    finally { setBusy(false); }
  };
  const retryAccess = async () => {
    if (requestError?.operation === "api.user") await checkAccess("/api/user", "User endpoint");
    else if (requestError?.operation === "api.admin") await checkAccess("/api/admin", "Admin endpoint");
    else if (healthError) await checkHealth();
  };
  async function sendMessage(event: FormEvent<HTMLFormElement>) {
    event.preventDefault(); setRequestError(null); setResult(null);
    if (!message.trim() || message.length > 4000) {
      setRequestError(createAppError({ category: "validation", code: "VALIDATION_FAILED", title: "Review the message", message: !message.trim() ? "Enter a message before sending." : "The message must be 4,000 characters or fewer.", action: "Correct the highlighted field and try again.", retryable: false, operation: "agent-response", fieldErrors: { message: [!message.trim() ? "A message is required." : "Maximum length is 4,000 characters."] } }));
      return;
    }
    setBusy(true);
    try {
      const response = await protectedRequest("/api/agent/responses", auth, { method: "POST", body: { message } });
      const body = await parseJsonResponse<AgentResponse>(response, "agent-response", "/api/agent/responses");
      setResult(body.message);
    } catch (error) { showFailure(error, "agent-response"); }
    finally { setBusy(false); }
  }
  if (auth.loading) return <main className="page"><section className="card"><p>Restoring local sign-in…</p></section></main>;
  if (window.location.pathname === "/auth/callback") return <main className="page"><section className="card"><p>Completing sign-in…</p></section></main>;
  const statusText = { checking: "Checking API", online: "API connected", offline: "API unavailable" }[health];
  if (!auth.user) return <main className="page"><section className="card" aria-labelledby="title">
    <div className="eyebrow">AGENT PLATFORM CORE</div><h1 id="title">Local sign-in</h1>
    <p className="intro">Sign in through the local identity provider to access protected API operations.</p>
    <div className={`health health--${health}`} role="status" aria-live="polite"><span className="health__dot" aria-hidden="true" />{statusText}<button className="link-button" onClick={() => void checkHealth()}>Refresh</button></div>
    {auth.error && <DiagnosticNotice error={auth.error} onSignIn={() => void auth.login()} onDismiss={auth.dismissError} />}
    {healthError && <DiagnosticNotice error={healthError} onRetry={() => void checkHealth()} onDismiss={() => setHealthError(null)} />}
    {requestError && <DiagnosticNotice error={requestError} onRetry={requestError.retryable ? () => void retryAccess() : undefined} onSignIn={() => void auth.login()} onDismiss={() => setRequestError(null)} />}
    {healthError && <DiagnosticNotice error={healthError} onRetry={() => void checkHealth()} onDismiss={() => setHealthError(null)} />}
    {!oidcConfigured ? <p className="error" role="alert">OIDC is not configured. Copy web/.env.example to web/.env.local and restart Vite.</p> : <button onClick={() => void auth.login()}>Sign in</button>}
    <p className="footnote">Local development only · access tokens remain in memory</p>
  </section></main>;
  const displayName = String(auth.user.profile.preferred_username ?? auth.user.profile.name ?? "Signed-in user");
  return <main className="page"><section className="card" aria-labelledby="title">
    <div className="eyebrow">AGENT PLATFORM CORE · LOCAL AUTHENTICATION</div><h1 id="title">Welcome, {displayName}</h1>
    <p className="intro">The API validates the access token and applies explicit application permissions before protected operations.</p>
    <div className={`health health--${health}`} role="status" aria-live="polite"><span className="health__dot" aria-hidden="true" />{statusText}<button className="link-button" onClick={() => void checkHealth()}>Refresh</button></div>
    <div className="actions"><button disabled={busy} onClick={() => void checkAccess("/api/user", "User endpoint")}>Check user access</button><button className="secondary" disabled={busy} onClick={() => void checkAccess("/api/admin", "Admin endpoint")}>Check admin access</button></div>
    <form onSubmit={(event) => void sendMessage(event)}><label htmlFor="message">Message the mock agent</label><textarea id="message" value={message} onChange={(event) => setMessage(event.target.value)} maxLength={4000} required aria-invalid={requestError?.fieldErrors?.message ? "true" : undefined} />{requestError?.fieldErrors?.message?.map((issue) => <span className="error" key={issue}>{issue}</span>)}<button type="submit" disabled={busy}>{busy ? "Working…" : "Send authenticated request"}</button></form>
    {accessStatus && <p role="status">{accessStatus}</p>}{result && <p className="result" role="status">{result}</p>}
    {requestError && <DiagnosticNotice error={requestError} onRetry={requestError.retryable ? () => void retryAccess() : undefined} onSignIn={() => void auth.login()} onDismiss={() => setRequestError(null)} />}
    {auth.error && <DiagnosticNotice error={auth.error} onSignIn={() => void auth.login()} onDismiss={auth.dismissError} />}
    <button className="link-button" onClick={() => void auth.logout()}>Sign out</button><p className="footnote">Local development · no tool or MCP execution</p>
  </section></main>;
}
