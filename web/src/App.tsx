import { useCallback, useEffect, useState, type FormEvent } from "react";
import { oidcConfigured } from "./auth/oidc";
import { useAuth } from "./auth/AuthProvider";
import { protectedRequest, publicRequest, parseJsonResponse, ApiRequestError } from "./api/client";
import { createAppError, unexpectedError, type AppError } from "./errors/appError";
import { DiagnosticNotice } from "./errors/DiagnosticNotice";
import { renderCatalogUi } from "./genui/catalogResults";

type ApiHealth = { status: string };
type AgentResponse = {
  message: string;
  modelProvider: string;
  createdAt: string;
  conversationId?: string;
  modelVersion?: string;
  promptVersion?: string;
  promptTokens?: number;
  completionTokens?: number;
  latencyMs?: number;
};
type ToolEvent = { toolId: string; outcome: string; createdAt: string };
type Conversation = { id: string; createdAt: string; updatedAt: string; messages: { role: string; content: string; createdAt: string }[]; toolExecutions?: ToolEvent[] };
type RegisteredTool = { name: string; description: string; inputSchema: unknown; requiredPermission: string; sideEffect: string; timeoutMilliseconds: number; maxInputBytes: number; maxOutputBytes: number; execution: string };
type Approval = { approvalId: string; toolId: string; status: string; expiresAt: string; requesterLabel?: string };
type Page = "workspace" | "tools" | "approvals" | "history" | "console";
export default function App() {
  const auth = useAuth();
  const [health, setHealth] = useState<"checking" | "online" | "offline">("checking");
  const [message, setMessage] = useState("Hello from the local shell");
  const [result, setResult] = useState<string | null>(null);
  const [lastReceipt, setLastReceipt] = useState<AgentResponse | null>(null);
  const [catalogResult, setCatalogResult] = useState<unknown>(null);
  const [approvalId, setApprovalId] = useState(() => window.sessionStorage.getItem("agent-platform.pending-approval") ?? "");
  const [conversations, setConversations] = useState<Conversation[]>([]);
  const [requestError, setRequestError] = useState<AppError | null>(null);
  const [healthError, setHealthError] = useState<AppError | null>(null);
  const [accessStatus, setAccessStatus] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [page, setPage] = useState<Page>("workspace");
  const [isAdmin, setIsAdmin] = useState(false);
  const [adminChecked, setAdminChecked] = useState(false);
  const [tools, setTools] = useState<RegisteredTool[]>([]);
  const [toolQuery, setToolQuery] = useState("platform");
  const [conversationId, setConversationId] = useState<string | null>(null);
  const [approvals, setApprovals] = useState<Approval[]>([]);
  const [approvalStatus, setApprovalStatus] = useState<Approval | null>(null);
  const [approvalInput, setApprovalInput] = useState(() => window.sessionStorage.getItem("agent-platform.pending-approval") ?? "");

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
  useEffect(() => {
    if (!auth.user || auth.loading) {
      setIsAdmin(false);
      setAdminChecked(false);
      if (!auth.user && !auth.loading) {
        setApprovalStatus(null);
      }
      return;
    }
    let active = true;
    void protectedRequest("/api/admin", auth).then(() => { if (active) { setIsAdmin(true); setAdminChecked(true); } }).catch((error: unknown) => {
      if (!active) return;
      setIsAdmin(error instanceof ApiRequestError && error.appError.status === 403 ? false : false);
      setAdminChecked(true);
      if (!(error instanceof ApiRequestError) || error.appError.status !== 403) showFailure(error, "admin-capability");
    });
    return () => { active = false; };
  }, [auth.user, auth.loading]);
  const ensureConversation = async () => {
    if (conversationId) return conversationId;
    const response = await protectedRequest("/api/conversations", auth, { method: "POST", body: {} });
    const conversation = await parseJsonResponse<Conversation>(response, "conversation-create", "/api/conversations");
    setConversationId(conversation.id);
    setConversations((current) => [conversation, ...current]);
    return conversation.id;
  };
  const loadTools = async () => {
    const response = await protectedRequest("/api/mcp", auth, { method: "POST", body: { jsonrpc: "2.0", id: crypto.randomUUID(), method: "tools/list", params: {} } });
    const body = await parseJsonResponse<{ result: { tools: RegisteredTool[] } }>(response, "tools-list", "/api/mcp");
    setTools(body.result.tools);
  };
  const openPage = async (nextPage: Page) => {
    setPage(nextPage); setRequestError(null);
    if (nextPage === "tools" && tools.length === 0) {
      try { await loadTools(); } catch (error) { showFailure(error, "tools-list"); }
    }
    if (nextPage === "approvals" && isAdmin) await loadApprovals();
    if (nextPage === "history") await loadConversations();
  };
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
      const response = await protectedRequest("/api/agent/responses", auth, { method: "POST", body: { message, conversationId } });
      const body = await parseJsonResponse<AgentResponse>(response, "agent-response", "/api/agent/responses");
      setResult(body.message);
      setLastReceipt(body);
      if (body.conversationId) { setConversationId(body.conversationId); await loadConversations(); }
    } catch (error) { showFailure(error, "agent-response"); }
    finally { setBusy(false); }
  }
  const searchCatalog = async () => {
    setRequestError(null); setCatalogResult(null); setBusy(true);
    try {
      if (!toolQuery.trim() || toolQuery.length > 80) throw new Error("Search terms must be between 1 and 80 characters.");
      const id = await ensureConversation();
      const response = await protectedRequest("/api/tools/invoke", auth, { method: "POST", body: { toolId: "catalog.search", arguments: { query: toolQuery.trim() }, conversationId: id } });
      const body = await parseJsonResponse<{ result: unknown }>(response, "catalog-search", "/api/tools/invoke");
      setCatalogResult(body.result);
      await loadConversations();
    } catch (error) { showFailure(error, "catalog-search"); }
    finally { setBusy(false); }
  };
  const requestCatalogApproval = async () => {
    setRequestError(null); setBusy(true);
    try {
      const id = await ensureConversation();
      const response = await protectedRequest("/api/mcp/approvals", auth, { method: "POST", body: { toolId: "catalog.search", arguments: { query: toolQuery.trim() }, conversationId: id } });
      const body = await parseJsonResponse<{ approvalId: string }>(response, "mcp-approval-request", "/api/mcp/approvals");
      setApprovalId(body.approvalId);
      setApprovalInput(body.approvalId); window.sessionStorage.setItem("agent-platform.pending-approval", body.approvalId);
      await refreshApproval(body.approvalId);
    } catch (error) { showFailure(error, "mcp-approval-request"); }
    finally { setBusy(false); }
  };
  const approveCatalogRequest = async (targetId = approvalId) => {
    setRequestError(null); setBusy(true);
    try {
      const response = await protectedRequest(`/api/mcp/approvals/${encodeURIComponent(targetId)}/approve`, auth, { method: "POST" });
      if (!response.ok) await parseJsonResponse<unknown>(response, "mcp-approval", "/api/mcp/approvals");
      setAccessStatus("MCP request approved for one use (10 minutes)");
      await loadApprovals();
    } catch (error) { showFailure(error, "mcp-approval"); }
    finally { setBusy(false); }
  };
  const executeApprovedCatalogRequest = async () => {
    setRequestError(null); setBusy(true);
    try {
      const response = await protectedRequest("/api/mcp", auth, { method: "POST", body: { jsonrpc: "2.0", id: crypto.randomUUID(), method: "tools/call", params: { approvalId } } });
      const body = await parseJsonResponse<{ result: { content: { text: string }[] } }>(response, "mcp-call", "/api/mcp");
      setCatalogResult(JSON.parse(body.result.content[0].text) as unknown);
      setApprovalId("");
      setApprovalInput(""); window.sessionStorage.removeItem("agent-platform.pending-approval");
      await refreshApproval(approvalInput); await loadConversations();
    } catch (error) { showFailure(error, "mcp-call"); }
    finally { setBusy(false); }
  };
  const loadConversations = async () => {
    setRequestError(null); setBusy(true);
    try {
      const response = await protectedRequest("/api/conversations", auth);
      const items = await parseJsonResponse<Conversation[]>(response, "conversation-history", "/api/conversations");
      setConversations(items);
    } catch (error) { showFailure(error, "conversation-history"); }
    finally { setBusy(false); }
  };
  const loadApprovals = async () => {
    if (!isAdmin) return;
    setRequestError(null);
    try {
      const response = await protectedRequest("/api/mcp/approvals", auth);
      setApprovals(await parseJsonResponse<Approval[]>(response, "approval-queue", "/api/mcp/approvals"));
    } catch (error) { showFailure(error, "approval-queue"); }
  };
  const refreshApproval = async (id: string) => {
    if (!id) return;
    try {
      const response = await protectedRequest(`/api/mcp/approvals/${encodeURIComponent(id)}`, auth);
      setApprovalStatus(await parseJsonResponse<Approval>(response, "approval-status", `/api/mcp/approvals/${id}`));
    } catch (error) { showFailure(error, "approval-status"); }
  };
  const selectConversation = async (id: string) => {
    setRequestError(null); setBusy(true);
    try {
      const response = await protectedRequest(`/api/conversations/${encodeURIComponent(id)}`, auth);
      const conversation = await parseJsonResponse<Conversation>(response, "conversation-open", `/api/conversations/${id}`);
      setConversationId(conversation.id); setConversations(current => [conversation, ...current.filter(item => item.id !== id)]); setPage("workspace");
    } catch (error) { showFailure(error, "conversation-open"); }
    finally { setBusy(false); }
  };
  if (auth.loading) return <main className="page"><section className="card"><p>Restoring local sign-in…</p></section></main>;
  if (window.location.pathname === "/auth/callback") return <main className="page"><section className="card"><p>Completing sign-in…</p></section></main>;
  const statusText = { checking: "Checking API", online: "API connected", offline: "API unavailable" }[health];
  if (auth.user) {
    const displayName = String(auth.user.profile.preferred_username ?? auth.user.profile.name ?? "Signed-in user");
    const currentConversation = conversations.find(item => item.id === conversationId);
    const nav: { id: Page; label: string }[] = [
      { id: "workspace", label: "Workspace" }, { id: "tools", label: "Tools" }, { id: "approvals", label: "Approvals" }, { id: "history", label: "History" },
      ...(isAdmin ? [{ id: "console" as const, label: "Admin console" }] : [])
    ];
    return <div className="app-shell">
      <aside className="sidebar">
        <a className="brand" href="#workspace" onClick={event => { event.preventDefault(); void openPage("workspace"); }}><span className="brand-mark">AP</span><span>Agent Platform<small>CORE WORKSPACE</small></span></a>
        <nav aria-label="Main navigation">{nav.map(item => <button key={item.id} className={`nav-item ${page === item.id ? "is-active" : ""}`} aria-current={page === item.id ? "page" : undefined} onClick={() => void openPage(item.id)}>{item.label}{item.id === "approvals" && isAdmin && approvals.length > 0 && <span className="nav-count">{approvals.length}</span>}</button>)}</nav>
        <div className="sidebar-foot"><span className={`health-dot health-dot--${health}`} />{statusText}<small>Local demo · synthetic content</small></div>
      </aside>
      <div className="main-column">
        <header className="topbar"><div><span className="eyebrow">{page === "workspace" ? "AGENT EXPERIENCE" : page.toUpperCase()}</span><h1>{page === "workspace" ? "Agent workspace" : page === "console" ? "Developer and admin console" : page[0].toUpperCase() + page.slice(1)}</h1></div><div className="user-menu"><span className="avatar">{displayName.slice(0, 1).toUpperCase()}</span><span><strong>{displayName}</strong><small>{isAdmin ? "Administrator" : adminChecked ? "Workspace user" : "Checking permissions"}</small></span><button className="quiet-button" onClick={() => void auth.logout()}>Sign out</button></div></header>
        <div className="runtime-strip"><span className={`health-dot health-dot--${health}`} />{statusText}<span className="runtime-divider" />{isAdmin ? "Admin capability verified by API" : "Server-side authorization active"}<button className="text-button" onClick={() => void checkHealth()}>Refresh health</button></div>
        <main className="content" id="main-content">
          {requestError && <DiagnosticNotice error={requestError} onRetry={requestError.retryable ? () => void retryAccess() : undefined} onSignIn={() => void auth.login()} onDismiss={() => setRequestError(null)} />}
          {auth.error && <DiagnosticNotice error={auth.error} onSignIn={() => void auth.login()} onDismiss={auth.dismissError} />}
          {healthError && <DiagnosticNotice error={healthError} onRetry={() => void checkHealth()} onDismiss={() => setHealthError(null)} />}
          {page === "workspace" && (() => {
            const pct = 25 + (result ? 25 : 0) + (catalogResult !== null ? 25 : 0) + (approvalInput ? 25 : 0);
            return <>
              <section className="ux-progress" aria-label="Workspace readiness">
                <div className="ux-progress__top"><strong>Session Readiness</strong><span>{pct}% complete</span></div>
                <div className="ux-progress__track"><div className="ux-progress__fill" style={{ width: `${pct}%` }} /></div>
                <div className="ux-milestones">
                  <span className="ux-milestone is-done">✓ OIDC Verified</span>
                  <span className={`ux-milestone ${result ? "is-done" : ""}`}>{result ? "✓" : "○"} Grounded Response</span>
                  <span className={`ux-milestone ${catalogResult !== null ? "is-done" : ""}`}>{catalogResult !== null ? "✓" : "○"} Catalog Tool</span>
                  <span className={`ux-milestone ${approvalInput ? "is-done" : ""}`}>{approvalInput ? "✓" : "○"} Approval Requested</span>
                </div>
              </section>
              <div className="workspace-grid">
            <section className="panel conversation-panel"><div className="panel-heading"><div><span className="eyebrow">SYNTHETIC DEMONSTRATION</span><h2>Conversation</h2></div><button className="secondary-button" disabled={busy} onClick={() => { setConversationId(null); setCatalogResult(null); setResult(null); setAccessStatus(null); }}>New conversation</button></div>
              <div className="conversation-stream" aria-live="polite">{currentConversation?.messages?.length ? currentConversation.messages.map((item, index) => <article key={`${item.createdAt}-${index}`} className={`message message--${item.role}`}><span>{item.role === "assistant" ? "Mock agent" : "You"}</span><p>{item.content}</p></article>) : <div className="empty-state"><div className="empty-icon">✦</div><h3>Start a grounded conversation</h3><p>Responses use the local mock model. Catalog search runs through the registered read-only API tool.</p><div className="ux-chips"><button type="button" className="ux-chip" onClick={() => setMessage("Summarize the tenant isolation and Answer Receipt guarantees.")}>Summarize guardrails</button><button type="button" className="ux-chip" onClick={() => setMessage("How does two-person MCP approval prevent unauthorized execution?")}>Explain MCP approval</button></div></div>}
                {result && <div className="notice notice--success" role="status">{result}<small>{lastReceipt ? `${lastReceipt.modelProvider} (${lastReceipt.modelVersion ?? lastReceipt.modelProvider}) · prompt ${lastReceipt.promptVersion ?? "v1"} · ${lastReceipt.promptTokens ?? 0}/${lastReceipt.completionTokens ?? 0} tokens · ${lastReceipt.latencyMs ?? 0} ms` : "Local provider · synthetic content"}</small></div>}{catalogResult !== null && <div className="catalog-panel">{renderCatalogUi(catalogResult)}</div>}</div>
              <form className="composer" onSubmit={event => void sendMessage(event)}><label htmlFor="message">Message the mock agent</label><textarea id="message" value={message} onChange={event => setMessage(event.target.value)} maxLength={4000} required placeholder="Ask a question about the demo platform..." aria-invalid={requestError?.fieldErrors?.message ? "true" : undefined} />{requestError?.fieldErrors?.message?.map(issue => <span className="error" key={issue}>{issue}</span>)}<div className="composer-footer"><span>Local mock response · maximum 4,000 characters</span><button className="primary-button" type="submit" disabled={busy}>{busy ? "Working..." : "Send message"}</button></div></form>
            </section>
            <aside className="workspace-side"><section className="panel"><span className="eyebrow">CAPABILITY</span><h2>Catalog search</h2><p>Search the synthetic catalog through the protected <code>catalog.search</code> tool.</p><label htmlFor="catalog-query">Search term</label><input id="catalog-query" value={toolQuery} onChange={event => setToolQuery(event.target.value)} maxLength={80} /><button className="primary-button full-button" disabled={busy || !toolQuery.trim()} onClick={() => void searchCatalog()}>Run read-only search</button><div className="capability-note">Read-only · permission checked · bounded output</div></section>
              <section className="panel approval-card"><span className="eyebrow">CONTROLLED ACTION</span><h2>Request approval</h2><p>A separate same-tenant administrator must approve this request. It expires after ten minutes and can run once.</p><button className="secondary-button full-button" disabled={busy || !toolQuery.trim()} onClick={() => void requestCatalogApproval()}>Request admin approval</button>{approvalInput && <div className="approval-status"><strong>Approval</strong><code>{approvalInput}</code><span className={`status-badge status-${approvalStatus?.status ?? "pending"}`}>{approvalStatus?.status ?? "pending"}</span><button className="text-button" onClick={() => void refreshApproval(approvalInput)}>Check status</button>{approvalStatus?.status === "approved" && <button className="primary-button full-button" disabled={busy} onClick={() => void executeApprovedCatalogRequest()}>Execute once</button>}</div>}</section>
            </aside>
          </div></>;
          })()}
          {page === "tools" && <section className="panel"><div className="panel-heading"><div><span className="eyebrow">LIVE REGISTRY METADATA</span><h2>Registered tools</h2></div><button className="secondary-button" disabled={busy} onClick={() => void loadTools()}>Refresh registry</button></div><p className="muted">Discovery shows capability metadata only. It does not grant permission or execute tools.</p>{tools.length === 0 ? <p className="empty-inline">No registry metadata loaded yet.</p> : <div className="tool-grid">{tools.map(tool => <article className="tool-card" key={tool.name}><div className="card-title-row"><h3>{tool.name}</h3><span className={`status-badge ${tool.execution === "available" ? "status-approved" : "status-unavailable"}`}>{tool.execution}</span></div><p>{tool.description}</p><dl><div><dt>Permission</dt><dd><code>{tool.requiredPermission}</code></dd></div><div><dt>Side effect</dt><dd>{tool.sideEffect}</dd></div><div><dt>Timeout</dt><dd>{tool.timeoutMilliseconds} ms</dd></div><div><dt>Input/output cap</dt><dd>{tool.maxInputBytes} / {tool.maxOutputBytes} bytes</dd></div></dl><details><summary>Input schema</summary><pre>{JSON.stringify(tool.inputSchema, null, 2)}</pre></details></article>)}</div>}</section>}
          {page === "approvals" && <section className="panel"><div className="panel-heading"><div><span className="eyebrow">SEPARATION OF DUTIES</span><h2>{isAdmin ? "Same-tenant pending requests" : "Your approval request"}</h2></div><button className="secondary-button" onClick={() => isAdmin ? void loadApprovals() : approvalInput ? void refreshApproval(approvalInput) : undefined}>Refresh</button></div>{isAdmin ? approvals.length === 0 ? <div className="empty-state"><h3>No pending approvals</h3><p>Requests appear here when another account in your tenant submits one.</p></div> : <div className="approval-list">{approvals.map(item => <article className="approval-row" key={item.approvalId}><div><strong>{item.toolId}</strong><p>Requested by <code>{item.requesterLabel ?? "another account"}</code></p><small>Expires {new Date(item.expiresAt).toLocaleTimeString()}</small></div><div><code>{item.approvalId}</code><button className="primary-button" disabled={busy} onClick={() => void approveCatalogRequest(item.approvalId)}>Approve as separate administrator</button></div></article>)}</div> : <div className="approval-detail"><label htmlFor="approval-lookup">Approval ID</label><input id="approval-lookup" value={approvalInput} onChange={event => { setApprovalInput(event.target.value); setApprovalId(event.target.value); window.sessionStorage.setItem("agent-platform.pending-approval", event.target.value); }} maxLength={36} /><button className="secondary-button" onClick={() => void refreshApproval(approvalInput)}>Check request</button>{approvalStatus && <p>Request status: <span className={`status-badge status-${approvalStatus.status}`}>{approvalStatus.status}</span>{approvalStatus.status === "approved" && <button className="primary-button" disabled={busy} onClick={() => void executeApprovedCatalogRequest()}>Execute approved call once</button>}</p>}<p className="muted">Only the original requester can check or execute this request. Administrators cannot approve their own requests.</p></div>}</section>}
          {page === "history" && <section className="panel"><div className="panel-heading"><div><span className="eyebrow">PERSISTED LOCAL HISTORY</span><h2>Your conversations</h2></div><button className="secondary-button" disabled={busy} onClick={() => void loadConversations()}>Refresh history</button></div>{conversations.length === 0 ? <div className="empty-state"><h3>No saved conversations</h3><p>Start a conversation or run a catalog search to create one.</p></div> : <div className="history-list">{conversations.map(item => <article className="history-card" key={item.id}><div><h3>{new Date(item.updatedAt).toLocaleString()}</h3><p>{item.messages.length} messages · {item.toolExecutions?.length ?? 0} tool executions</p><p className="history-preview">{item.messages.at(-1)?.content ?? "Conversation created"}</p></div><button className="secondary-button" disabled={busy} onClick={() => void selectConversation(item.id)}>Reopen</button><details><summary>Execution history</summary>{item.toolExecutions?.length ? <ul>{item.toolExecutions.map((entry, index) => <li key={`${entry.createdAt}-${index}`}><code>{entry.toolId}</code> · {entry.outcome} · {new Date(entry.createdAt).toLocaleString()}</li>)}</ul> : <p>No tools recorded for this conversation.</p>}</details></article>)}</div>}</section>}
          {page === "console" && <section className="console-grid"><article className="panel"><span className="eyebrow">RUNTIME</span><h2>Environment health</h2><div className="console-kv"><span>API health</span><strong>{health === "online" ? "Healthy" : health === "checking" ? "Checking" : "Unavailable"}</strong><span>Authentication</span><strong>OIDC session established</strong><span>Authorization</span><strong>{adminChecked && isAdmin ? "agent:admin verified" : "Admin capability denied"}</strong><span>Mode</span><strong>Local demonstration</strong></div><button className="secondary-button" onClick={() => void checkHealth()}>Refresh health</button></article><article className="panel"><span className="eyebrow">SECURITY BOUNDARY</span><h2>Safe diagnostics</h2><p>Tokens and secret configuration are not displayed. API failures include a diagnostic reference.</p><div className="console-kv"><span>API user access</span><button className="text-button" onClick={() => void checkAccess("/api/user", "User endpoint")}>Probe</button><span>Admin access</span><button className="text-button" onClick={() => void checkAccess("/api/admin", "Admin endpoint")}>Probe</button></div>{accessStatus && <p className="notice notice--success" role="status">{accessStatus}</p>}</article><article className="panel console-wide"><span className="eyebrow">REGISTERED CAPABILITIES</span><h2>Tool registry</h2><p>{tools.length} metadata entries loaded. Only registered, permission-checked operations are available.</p><button className="secondary-button" onClick={() => void loadTools()}>Inspect registry</button><ul>{tools.map(tool => <li key={tool.name}><code>{tool.name}</code> — {tool.execution}; requires {tool.requiredPermission}</li>)}</ul></article><article className="panel console-wide"><span className="eyebrow">APPROVAL CONTROL</span><h2>Pending requests</h2><p>Approval is tenant-scoped, requires another administrator, expires after ten minutes, and is single-use.</p><button className="secondary-button" onClick={() => void loadApprovals()}>Load pending approvals</button><span>{approvals.length} pending</span></article></section>}
          {accessStatus && page !== "console" && <p className="notice notice--success" role="status">{accessStatus}</p>}
        </main>
        <footer className="app-footer">Agent Platform Core · local synthetic demo · no production identity provider or deployment configured</footer>
      </div>
    </div>;
  }
  if (!auth.user) return <main className="login-shell"><section className="login-card" aria-labelledby="title">
    <div className="brand-mark">AP</div><div className="eyebrow">AGENT PLATFORM CORE</div><h1 id="title">A secure workspace for agent operations</h1>
    <p className="intro">Sign in to use protected local tools, approval workflows, and your owner-scoped conversation history.</p>
    <ul className="ux-value-list"><li><strong>Tenant-isolated AI:</strong> SQL-level isolation &amp; verifiable Answer Receipts.</li><li><strong>Two-person governance:</strong> Separate-admin approval for sensitive actions.</li><li><strong>Safe GenUI:</strong> Allowlisted structured cards—zero unverified HTML.</li></ul>
    <div className={`health health--${health}`} role="status" aria-live="polite"><span className="health__dot" aria-hidden="true" />{statusText}<button className="link-button" onClick={() => void checkHealth()}>Refresh</button></div>
    {auth.error && <DiagnosticNotice error={auth.error} onSignIn={() => void auth.login()} onDismiss={auth.dismissError} />}
    {healthError && <DiagnosticNotice error={healthError} onRetry={() => void checkHealth()} onDismiss={() => setHealthError(null)} />}
    {requestError && <DiagnosticNotice error={requestError} onRetry={requestError.retryable ? () => void retryAccess() : undefined} onSignIn={() => void auth.login()} onDismiss={() => setRequestError(null)} />}
    {!oidcConfigured ? <p className="error" role="alert">OIDC is not configured. Copy web/.env.example to web/.env.local and restart Vite.</p> : <button className="primary-button" onClick={() => void auth.login()}>Sign in with the identity provider</button>}
    <p className="footnote">Local demonstration · synthetic data · access tokens remain in memory</p>
  </section></main>;  return null;
}
