// @vitest-environment jsdom
import { afterEach, describe, expect, it, vi } from "vitest";
import React, { act } from "react";
import { createRoot } from "react-dom/client";
import { protectedRequest, publicRequest, parseJsonResponse, type AuthSession } from "./client";
import { fromOidcError, unexpectedError } from "../errors/appError";
import { DiagnosticNotice } from "../errors/DiagnosticNotice";
import { AppErrorBoundary } from "../errors/AppErrorBoundary";

const token = "eyJhbGciOiJSUzI1NiJ9.sensitive-access-token.signature";
const auth = (value: string | null = token): AuthSession => ({ getAccessToken: vi.fn().mockResolvedValue(value), clearSession: vi.fn().mockResolvedValue(undefined) });
afterEach(() => { vi.restoreAllMocks(); vi.unstubAllGlobals(); });

describe("authenticated API client", () => {
  it("attaches the in-memory bearer token and request correlation reference", async () => {
    const fetchMock = vi.fn().mockResolvedValue(new Response(JSON.stringify({ ok: true }), { status: 200 })); vi.stubGlobal("fetch", fetchMock);
    localStorage.clear(); sessionStorage.clear();
    await protectedRequest("/api/user", auth());
    const headers = fetchMock.mock.calls[0][1].headers as Headers;
    expect(headers.get("Authorization")).toBe(`Bearer ${token}`);
    expect(headers.get("X-Correlation-ID")).toMatch(/^AP-[A-F0-9]{16}$/);
    expect(localStorage.length).toBe(0); expect(sessionStorage.length).toBe(0);
  });
  it("does not send a request or invent credentials when authentication is missing/expired", async () => {
    const fetchMock = vi.fn(); vi.stubGlobal("fetch", fetchMock); const session = auth(null);
    await expect(protectedRequest("/api/user", session)).rejects.toMatchObject({ appError: { code: "AUTH_SESSION_EXPIRED" } });
    expect(session.clearSession).toHaveBeenCalledOnce(); expect(fetchMock).not.toHaveBeenCalled();
  });
  it("clears the invalid session after an authenticated renewal/token lookup failure", async () => {
    const fetchMock = vi.fn(); vi.stubGlobal("fetch", fetchMock);
    const session = { getAccessToken: vi.fn().mockRejectedValue(new Error(`sensitive ${token}`)), clearSession: vi.fn().mockResolvedValue(undefined) };
    await expect(protectedRequest("/api/user", session)).rejects.toMatchObject({ appError: { code: "TOKEN_ACQUISITION_FAILED" } });
    expect(session.clearSession).toHaveBeenCalledOnce(); expect(fetchMock).not.toHaveBeenCalled();
  });
  it("keeps public health calls token-free", async () => {
    const fetchMock = vi.fn().mockResolvedValue(new Response('{"status":"ok"}', { status: 200 })); vi.stubGlobal("fetch", fetchMock);
    await publicRequest("/api/health");
    const headers = fetchMock.mock.calls[0][1].headers as Record<string, string>;
    expect(headers.Authorization).toBeUndefined(); expect(headers["X-Correlation-ID"]).toMatch(/^AP-[A-F0-9]{16}$/);
  });
  it("distinguishes 401 from 403 and never clears an authenticated user's session on 403", async () => {
    const session = auth();
    vi.stubGlobal("fetch", vi.fn().mockResolvedValue(new Response('{"code":"ACCESS_DENIED"}', { status: 403, headers: { "X-Correlation-ID": "AP-1234ABCD" } })));
    await expect(protectedRequest("/api/admin", session)).rejects.toMatchObject({ appError: { code: "ACCESS_DENIED", status: 403, category: "authorization", reference: "AP-1234ABCD", retryable: false } });
    expect(session.clearSession).not.toHaveBeenCalled();
    vi.stubGlobal("fetch", vi.fn().mockResolvedValue(new Response(null, { status: 401 })));
    await expect(protectedRequest("/api/user", session)).rejects.toMatchObject({ appError: { code: "AUTHENTICATION_REQUIRED", status: 401, category: "authentication" } });
    expect(session.clearSession).toHaveBeenCalledOnce();
  });
  it("keeps sign-in active for API issuer/audience/signature configuration failures", async () => {
    const session = auth();
    for (const code of ["API_AUTHENTICATION_FAILED", "TOKEN_ISSUER_INVALID", "TOKEN_AUDIENCE_INVALID", "TOKEN_SIGNATURE_INVALID", "OIDC_METADATA_UNAVAILABLE", "OIDC_METADATA_INVALID", "TOKEN_CLAIM_INTEGRITY_FAILED"]) {
      vi.stubGlobal("fetch", vi.fn().mockResolvedValue(new Response(JSON.stringify({ code, correlationId: "AP-1234ABCD" }), { status: 401, headers: { "X-Correlation-ID": "AP-1234ABCD" } })));
      await expect(protectedRequest("/api/user", session)).rejects.toMatchObject({ appError: { code, category: "configuration", reference: "AP-1234ABCD" } });
    }
    expect(session.clearSession).not.toHaveBeenCalled();
  });
  it("maps validation and server/unavailable errors without trusting raw response text", async () => {
    const session = auth();
    vi.stubGlobal("fetch", vi.fn().mockResolvedValue(new Response('{"errors":{"message":["Required"]},"detail":"sensitive response body"}', { status: 422 })));
    await expect(protectedRequest("/api/agent/responses", session, { method: "POST", body: { message: "" } })).rejects.toMatchObject({ appError: { code: "VALIDATION_FAILED", fieldErrors: { message: ["Required"] }, retryable: false } });
    vi.stubGlobal("fetch", vi.fn().mockResolvedValue(new Response("not json", { status: 503 })));
    await expect(protectedRequest("/api/user", session)).rejects.toMatchObject({ appError: { code: "API_UNAVAILABLE", retryable: true } });
    vi.stubGlobal("fetch", vi.fn().mockResolvedValue(new Response("private server response", { status: 500 })));
    await expect(protectedRequest("/api/user", session)).rejects.toMatchObject({ appError: { code: "UNEXPECTED_ERROR", retryable: false } });
  });
  it("turns a malformed successful response into a safe diagnostic", async () => {
    const response = new Response("private malformed body", { status: 200, headers: { "X-Correlation-ID": "AP-BAD!VALUE" } });
    await expect(parseJsonResponse(response, "agent-response", "/api/agent/responses?secret=query")).rejects.toMatchObject({ appError: { code: "UNEXPECTED_ERROR", path: "/api/agent/responses", correlationId: undefined } });
  });
  it("reuses the outgoing request reference if the API response omits its correlation header", async () => {
    const fetchMock = vi.fn().mockResolvedValue(new Response("malformed response", { status: 200 })); vi.stubGlobal("fetch", fetchMock);
    const response = await protectedRequest("/api/user", auth());
    const sentId = (fetchMock.mock.calls[0][1].headers as Headers).get("X-Correlation-ID");
    await expect(parseJsonResponse(response, "api.user", "/api/user")).rejects.toMatchObject({ appError: { reference: sentId, correlationId: sentId } });
  });
  it("does not retry non-idempotent requests and reports timeouts safely", async () => {
    const fetchMock = vi.fn().mockRejectedValue(new DOMException("aborted", "AbortError")); vi.stubGlobal("fetch", fetchMock);
    await expect(protectedRequest("/api/agent/responses", auth(), { method: "POST", body: { message: "hello" }, timeoutMs: 1 })).rejects.toMatchObject({ appError: { code: "API_TIMEOUT", retryable: false } });
    expect(fetchMock).toHaveBeenCalledOnce();
  });
  it("maps network failure to an actionable diagnostic without retrying a POST", async () => {
    const fetchMock = vi.fn().mockRejectedValue(new TypeError(`network failure ${token}`)); vi.stubGlobal("fetch", fetchMock);
    await expect(protectedRequest("/api/agent/responses", auth(), { method: "POST", body: { message: "hello" } })).rejects.toMatchObject({ appError: { code: "API_UNAVAILABLE", category: "network", retryable: false } });
    expect(fetchMock).toHaveBeenCalledOnce();
  });
  it("normalizes invalid_scope and callback failures without exposing protocol secrets", () => {
    expect(fromOidcError("invalid_scope").code).toBe("AUTH_SCOPE_INVALID");
    const failure = fromOidcError(null); expect(failure.code).toBe("AUTH_CALLBACK_FAILED");
    expect(JSON.stringify(failure)).not.toContain("token");
  });
  it("keeps tokens and exception text out of safe diagnostics", async () => {
    const failure = unexpectedError(new Error(`Bearer ${token}; authorization code secret-code`), "test-operation");
    const host = document.createElement("div"); document.body.append(host); const root = createRoot(host);
    await act(async () => { root.render(React.createElement(DiagnosticNotice, { error: failure })); });
    await act(async () => { (host.querySelector("button[aria-expanded]") as HTMLButtonElement).click(); });
    expect(host.textContent).toContain(failure.reference);
    expect(host.textContent).not.toContain(token); expect(host.textContent).not.toContain("secret-code"); expect(host.textContent).not.toContain("Bearer");
    await act(async () => root.unmount()); host.remove();
  });
  it("renders a safe diagnostic instead of leaving a blank screen after a React render error", async () => {
    const host = document.createElement("div"); document.body.append(host); const root = createRoot(host);
    const log = vi.spyOn(console, "error").mockImplementation(() => undefined);
    function BrokenScreen(): never { throw new Error(`private render detail ${token}`); }
    await act(async () => { root.render(React.createElement(AppErrorBoundary, null, React.createElement(BrokenScreen))); });
    expect(host.textContent).toContain("The application could not display this screen");
    expect(host.textContent).not.toContain(token); expect(host.textContent).not.toContain("private render detail");
    await act(async () => root.unmount()); host.remove(); log.mockRestore();
  });
  it("derives operation names from the request path for POST endpoints and keeps auth copy provider-neutral", async () => {
    const session = auth();
    vi.stubGlobal("fetch", vi.fn().mockResolvedValue(new Response(JSON.stringify({ code: "TOKEN_ISSUER_INVALID" }), { status: 401 })));
    try {
      await protectedRequest("/api/tools/invoke", session, { method: "POST", body: { toolId: "catalog.search" } });
      expect.unreachable("Expected protectedRequest to reject");
    } catch (error) {
      const appError = (error as { appError: { operation: string; message: string; action: string } }).appError;
      expect(appError.operation).toBe("api.tools.invoke");
      expect(appError.message).not.toContain("Keycloak");
      expect(appError.action).not.toContain("Keycloak");
    }
  });
});
