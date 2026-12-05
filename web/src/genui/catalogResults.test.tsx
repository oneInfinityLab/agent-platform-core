import { describe, expect, it } from "vitest";
import { readCatalogUi, renderCatalogUi } from "./catalogResults";
import { renderToStaticMarkup } from "react-dom/server";

describe("catalog GenUI contract", () => {
  it("renders untrusted strings as text and never as HTML", () => {
    const markup = renderToStaticMarkup(renderCatalogUi({ ui: { schemaVersion: "1.0", component: "catalog-results", props: { items: [{ id: "x", name: "<script>alert(1)</script>", description: "<img src=x onerror=alert(1)>" }] } } }));
    expect(markup).not.toContain("<script>");
    expect(markup).not.toContain("<img");
    expect(markup).toContain("&lt;script&gt;");
  });
  it("accepts only the versioned allowlisted catalog component", () => {
    expect(readCatalogUi({ ui: { schemaVersion: "1.0", component: "catalog-results", props: { items: [{ id: "a", name: "A", description: "safe text" }] } } })).not.toBeNull();
    expect(readCatalogUi({ ui: { schemaVersion: "1.0", component: "arbitrary-html", props: {} } })).toBeNull();
    expect(readCatalogUi({ ui: { schemaVersion: "2.0", component: "catalog-results", props: { items: [] } } })).toBeNull();
    expect(readCatalogUi({ ui: { schemaVersion: "1.0", component: "catalog-results", props: { items: [{ id: "a", name: 42, description: "bad" }] } } })).toBeNull();
  });
});
