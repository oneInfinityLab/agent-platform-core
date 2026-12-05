import { useState } from "react";
import type { AppError } from "./appError";

export function DiagnosticNotice({ error, onRetry, onDismiss, onSignIn }: { error: AppError; onRetry?: () => void; onDismiss?: () => void; onSignIn?: () => void }) {
  const [detailsOpen, setDetailsOpen] = useState(false);
  const [copyStatus, setCopyStatus] = useState("");
  const canRetry = error.retryable && onRetry;
  const diagnostic = [
    `Reference: ${error.reference}`, `Timestamp: ${error.timestamp}`, `Code: ${error.code}`,
    `Operation: ${error.operation}`, `HTTP status: ${error.status ?? "not available"}`,
    `Path: ${error.path ?? "not available"}`, `Correlation ID: ${error.correlationId ?? "not available"}`,
    `Retryable: ${error.retryable}`, `Technical: ${error.technical ?? "not available"}`
  ].join("\n");
  const copyDiagnostics = async () => {
    try { await navigator.clipboard.writeText(diagnostic); setCopyStatus("Diagnostics copied."); }
    catch { setCopyStatus("Clipboard access is unavailable. Select and copy the diagnostic reference above."); }
  };
  return <section className="diagnostic" role="alert" aria-live="assertive">
    <h2>{error.title}</h2><p>{error.message}</p><p>{error.action}</p>
    {error.fieldErrors && <ul className="field-errors">{Object.entries(error.fieldErrors).flatMap(([field, messages]) => messages.map((message) => <li key={`${field}-${message}`}><strong>{field}:</strong> {message}</li>))}</ul>}
    <p>Diagnostic reference: <code>{error.reference}</code></p>
    <div className="diagnostic__actions">
      {canRetry && <button onClick={onRetry}>Retry</button>}
      {onSignIn && error.category === "authentication" && <button onClick={onSignIn}>Sign in</button>}
      <button className="secondary" onClick={() => void copyDiagnostics()}>Copy diagnostics</button>
      <button className="link-button" onClick={() => setDetailsOpen((open) => !open)} aria-expanded={detailsOpen}> {detailsOpen ? "Hide" : "Show"} details</button>
      {onDismiss && <button className="link-button" onClick={onDismiss}>Dismiss</button>}
    </div>
    {detailsOpen && <pre className="diagnostic__details">{diagnostic}</pre>}
    {copyStatus && <p role="status">{copyStatus}</p>}
  </section>;
}
