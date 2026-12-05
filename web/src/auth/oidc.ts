import { UserManager, WebStorageStateStore } from "oidc-client-ts";

const authority = import.meta.env.VITE_OIDC_AUTHORITY;
const clientId = import.meta.env.VITE_OIDC_CLIENT_ID;

class MemoryStorage implements Storage {
  private readonly values = new Map<string, string>();
  get length(): number { return this.values.size; }
  clear(): void { this.values.clear(); }
  getItem(key: string): string | null { return this.values.get(key) ?? null; }
  key(index: number): string | null { return [...this.values.keys()][index] ?? null; }
  removeItem(key: string): void { this.values.delete(key); }
  setItem(key: string, value: string): void { this.values.set(key, value); }
}

let manager: UserManager | null = null;
if (authority && clientId) {
  const origin = window.location.origin;
  manager = new UserManager({
    authority,
    client_id: clientId,
    response_type: "code",
    scope: "openid profile email",
    redirect_uri: `${origin}/auth/callback`,
    post_logout_redirect_uri: origin,
    automaticSilentRenew: false,
    loadUserInfo: false,
    userStore: new WebStorageStateStore({ store: new MemoryStorage() }),
    // OIDC state survives the redirect in session storage; access and ID tokens stay in memory.
    stateStore: new WebStorageStateStore({ store: window.sessionStorage })
  });
}

export const oidcManager = manager;
export const oidcConfigured = Boolean(manager);
