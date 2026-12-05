// @vitest-environment jsdom
import { afterEach, describe, expect, it, vi } from "vitest";
import { renderToStaticMarkup } from "react-dom/server";
import App from "./App";

const authState = vi.hoisted(() => ({
  value: {
    user: { profile: { preferred_username: "local-user" } },
    loading: false,
    error: null,
    login: vi.fn(),
    logout: vi.fn(),
    getAccessToken: vi.fn(async () => "synthetic-test-token"),
    clearSession: vi.fn(),
    dismissError: vi.fn()
  }
}));

vi.mock("./auth/AuthProvider", () => ({ useAuth: () => authState.value }));
vi.mock("./api/client", () => ({
  ApiRequestError: class ApiRequestError extends Error { appError: unknown; constructor() { super(); this.appError = {}; } },
  protectedRequest: vi.fn(async () => new Response("{}", { status: 200 })),
  publicRequest: vi.fn(async () => ({ response: new Response(JSON.stringify({ status: "ok" }), { status: 200 }), requestId: "AP-1234567890ABCDEF" })),
  parseJsonResponse: async (response: Response) => response.json()
}));

afterEach(() => { vi.clearAllMocks(); });

function mountMarkup() {
  const host = document.createElement("div");
  host.innerHTML = renderToStaticMarkup(<App />);
  return host;
}

describe("hybrid workspace shell", () => {
  it("lands authenticated users in the workspace and labels its mock agent and synthetic catalog", () => {
    const host = mountMarkup();

    expect(host.querySelector('nav[aria-label="Main navigation"]')).not.toBeNull();
    expect(host.querySelector("h1")?.textContent).toBe("Agent workspace");
    expect(host.textContent).toContain("local-user");
    expect(host.textContent).toContain("Responses use the local mock model");
    expect(Array.from(host.querySelectorAll("button")).some(button => button.textContent === "Run read-only search")).toBe(true);
    expect(Array.from(host.querySelectorAll("button")).some(button => button.textContent === "Approve as separate administrator")).toBe(false);
  });

  it("does not expose the developer console before the API verifies admin capability", () => {
    const host = mountMarkup();
    expect(Array.from(host.querySelectorAll("button")).some(button => button.textContent === "Admin console")).toBe(false);
    expect(Array.from(host.querySelectorAll("button")).some(button => button.textContent === "Approvals")).toBe(true);
  });
});
