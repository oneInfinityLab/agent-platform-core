import { useEffect, useState } from "react";

type ApiHealth = {
  status: string;
};

export default function App() {
  const [health, setHealth] = useState<"checking" | "online" | "offline">("checking");

  useEffect(() => {
    const controller = new AbortController();

    fetch("/api/health", { signal: controller.signal })
      .then((response) => {
        if (!response.ok) {
          throw new Error("Health request failed");
        }
        return response.json() as Promise<ApiHealth>;
      })
      .then((result) => setHealth(result.status === "ok" ? "online" : "offline"))
      .catch((error: unknown) => {
        if (error instanceof DOMException && error.name === "AbortError") {
          return;
        }
        setHealth("offline");
      });

    return () => controller.abort();
  }, []);

  const statusText = {
    checking: "Checking API",
    online: "API connected",
    offline: "API unavailable"
  }[health];

  return (
    <main className="page">
      <section className="card" aria-labelledby="title">
        <div className="eyebrow">AGENT PLATFORM CORE</div>
        <h1 id="title">Development shell</h1>
        <p className="intro">
          The frontend and API foundations are connected. Agent workflows,
          provider adapters, and schema-driven GenUI will be added in focused
          increments.
        </p>
        <div className={`health health--${health}`} role="status" aria-live="polite">
          <span className="health__dot" aria-hidden="true" />
          {statusText}
        </div>
        <p className="footnote">Local development · No external provider required</p>
      </section>
    </main>
  );
}
