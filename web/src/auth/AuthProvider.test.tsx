// @vitest-environment jsdom
import { afterEach, describe, expect, it, vi } from "vitest";
import { act } from "react";
import { createRoot, type Root } from "react-dom/client";
import { AuthProvider, useAuth } from "./AuthProvider";
import { protectedRequest } from "../api/client";

const fixture = vi.hoisted(() => {
  let storedUser: { profile: { preferred_username: string }; access_token: string; expired: boolean } | null = null;
  const unloaded = new Set<() => void>();
  const loaded = new Set<(user: NonNullable<typeof storedUser>) => void>();
  const manager = {
    events: {
      addUserLoaded: vi.fn((handler: (user: NonNullable<typeof storedUser>) => void) => loaded.add(handler)),
      removeUserLoaded: vi.fn((handler: (user: NonNullable<typeof storedUser>) => void) => loaded.delete(handler)),
      addUserUnloaded: vi.fn((handler: () => void) => unloaded.add(handler)),
      removeUserUnloaded: vi.fn((handler: () => void) => unloaded.delete(handler)),
      addAccessTokenExpired: vi.fn(),
      removeAccessTokenExpired: vi.fn()
    },
    getUser: vi.fn(async () => storedUser),
    removeUser: vi.fn(async () => { storedUser = null; for (const handler of unloaded) handler(); }),
    signinRedirect: vi.fn(async () => undefined),
    signoutRedirect: vi.fn(async () => { await manager.removeUser(); })
  };
  return {
    manager,
    setUser: (user: typeof storedUser) => { storedUser = user; },
    reset: () => { storedUser = null; loaded.clear(); unloaded.clear(); vi.clearAllMocks(); }
  };
});

vi.mock("./oidc", () => ({ oidcManager: fixture.manager }));

let currentAuth: ReturnType<typeof useAuth>;
function AuthProbe() {
  currentAuth = useAuth();
  return <output data-testid="auth-state">{currentAuth.user?.profile.preferred_username ?? "signed-out"}</output>;
}

describe("AuthProvider logout", () => {
  let host: HTMLDivElement;
  let root: Root;
  afterEach(async () => {
    if (root) await act(async () => root.unmount());
    host?.remove();
    fixture.reset();
    vi.unstubAllGlobals();
  });

  it.each(["local-user", "local-admin"])("clears %s, rejects follow-up protected calls, and permits a new sign-in", async (username) => {
    fixture.setUser({ profile: { preferred_username: username }, access_token: "synthetic-token", expired: false });
    host = document.createElement("div"); document.body.append(host); root = createRoot(host);
    await act(async () => root.render(<AuthProvider><AuthProbe /></AuthProvider>));
    expect(host.querySelector("output")?.textContent).toBe(username);

    await act(async () => { await currentAuth.logout(); });
    expect(fixture.manager.signoutRedirect).toHaveBeenCalledOnce();
    expect(host.querySelector("output")?.textContent).toBe("signed-out");

    const fetchMock = vi.fn(); vi.stubGlobal("fetch", fetchMock);
    await expect(protectedRequest("/api/user", currentAuth)).rejects.toMatchObject({ appError: { code: "AUTH_SESSION_EXPIRED" } });
    expect(fetchMock).not.toHaveBeenCalled();

    await act(async () => root.unmount());
    root = createRoot(host);
    await act(async () => root.render(<AuthProvider><AuthProbe /></AuthProvider>));
    expect(host.querySelector("output")?.textContent).toBe("signed-out");

    await act(async () => { await currentAuth.login(); });
    expect(fixture.manager.signinRedirect).toHaveBeenCalledOnce();
  });

  it("clears the local session if sign-out redirect setup fails before oidc-client-ts removes the user", async () => {
    fixture.setUser({ profile: { preferred_username: "local-user" }, access_token: "synthetic-token", expired: false });
    vi.mocked(fixture.manager.signoutRedirect).mockRejectedValueOnce(new Error("synthetic redirect failure"));
    host = document.createElement("div"); document.body.append(host); root = createRoot(host);
    await act(async () => root.render(<AuthProvider><AuthProbe /></AuthProvider>));
    expect(host.querySelector("output")?.textContent).toBe("local-user");

    await act(async () => { await currentAuth.logout(); });
    expect(fixture.manager.removeUser).toHaveBeenCalledOnce();
    expect(host.querySelector("output")?.textContent).toBe("signed-out");
    expect(currentAuth.error?.code).toBe("LOGOUT_FAILED");
  });
});
