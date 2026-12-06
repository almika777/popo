import assert from "node:assert/strict";
import test from "node:test";
import * as selection from "./portfolio-selection.ts";

test("falls back to the first portfolio when the stored selection no longer exists", () => {
  const resolve = (selection as Record<string, unknown>).resolvePortfolioSelection as ((stored: string | null, portfolios: Array<{id: number}>) => number) | undefined;
  assert.equal(typeof resolve, "function");
  assert.equal(resolve!("2", [{ id: 1 }, { id: 2 }]), 2);
  assert.equal(resolve!("99", [{ id: 1 }, { id: 2 }]), 1);
  assert.equal(resolve!(null, [{ id: 1 }, { id: 2 }]), 1);
});

test("ignores a malformed stored portfolio ID", () => {
  const originalWindow = Object.getOwnPropertyDescriptor(globalThis, "window");
  Object.defineProperty(globalThis, "window", {
    configurable: true,
    value: { sessionStorage: { getItem: () => "not-a-portfolio" } }
  });
  try {
    assert.equal(selection.selectedPortfolioId(), "1");
  } finally {
    if (originalWindow) Object.defineProperty(globalThis, "window", originalWindow);
    else Reflect.deleteProperty(globalThis, "window");
  }
});

test("keeps the active portfolio scoped to the current browser tab", () => {
  const originalWindow = Object.getOwnPropertyDescriptor(globalThis, "window");
  Object.defineProperty(globalThis, "window", {
    configurable: true,
    value: { localStorage: { getItem: () => "1" }, sessionStorage: { getItem: () => "2" } }
  });
  try {
    assert.equal(selection.selectedPortfolioId(), "2");
  } finally {
    if (originalWindow) Object.defineProperty(globalThis, "window", originalWindow);
    else Reflect.deleteProperty(globalThis, "window");
  }
});

test("portfolio menu marks the selected portfolio and includes the creation action", () => {
  const buildMenu = (selection as Record<string, unknown>).buildPortfolioMenu as ((portfolios: Array<{ id: number; name: string }>, selected: number) => unknown) | undefined;
  assert.equal(typeof buildMenu, "function");
  assert.deepEqual(buildMenu!([{ id: 1, name: "Основной" }, { id: 2, name: "ИИС-3" }], 2), [
    { key: "portfolio:1", label: "Основной", selected: false },
    { key: "portfolio:2", label: "ИИС-3", selected: true },
    { key: "create", label: "Создать портфель", selected: false }
  ]);
});
