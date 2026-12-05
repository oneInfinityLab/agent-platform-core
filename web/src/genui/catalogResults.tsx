import type { ReactNode } from "react";

type CatalogItem = { id: string; name: string; description: string };
type CatalogUi = { schemaVersion: "1.0"; component: "catalog-results"; props: { items: CatalogItem[] } };

export function readCatalogUi(value: unknown): CatalogUi | null {
  if (!value || typeof value !== "object") return null;
  const ui = (value as { ui?: unknown }).ui;
  if (!ui || typeof ui !== "object") return null;
  const candidate = ui as Partial<CatalogUi>;
  if (candidate.schemaVersion !== "1.0" || candidate.component !== "catalog-results" || !Array.isArray(candidate.props?.items)) return null;
  if (!candidate.props.items.every((item) => item && typeof item.id === "string" && typeof item.name === "string" && typeof item.description === "string")) return null;
  return candidate as CatalogUi;
}

export function renderCatalogUi(value: unknown): ReactNode {
  const ui = readCatalogUi(value);
  if (!ui) return <p role="status">The response did not contain a supported UI schema.</p>;
  return <section aria-label="Catalog results"><h2>Catalog results</h2>{ui.props.items.length === 0 ? <p>No matching entries.</p> : <ul>{ui.props.items.map((item) => <li key={item.id}><strong>{item.name}</strong><p>{item.description}</p></li>)}</ul>}</section>;
}
