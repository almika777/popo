import assert from "node:assert/strict";
import test from "node:test";
import { portfolioReturnApi } from "./portfolio-return-api.ts";
import { portfolioCurrencyAnalyticsApi } from "./portfolio-currency-analytics-api.ts";
import { closedPositionSessionsApi } from "./closed-position-sessions-api.ts";

test("portfolio analytics and closed sessions use the selected portfolio", async () => {
  const originalFetch = globalThis.fetch;
  const originalWindow = Object.getOwnPropertyDescriptor(globalThis, "window");
  const headers: Array<string | null> = [];
  Object.defineProperty(globalThis, "window", {
    configurable: true,
    value: { sessionStorage: { getItem: () => "4" } }
  });
  globalThis.fetch = async (_input, init) => {
    headers.push(new Headers(init?.headers).get("X-Portfolio-Id"));
    return new Response("{}", { status: 200 });
  };
  try {
    await portfolioReturnApi.getPage("2026-01-01");
    await portfolioCurrencyAnalyticsApi.calculate({ cashBalances: [], manualPrices: [], manualRates: [] });
    await closedPositionSessionsApi.getAll(new AbortController().signal);
    assert.deepEqual(headers, ["4", "4", "4"]);
  } finally {
    globalThis.fetch = originalFetch;
    if (originalWindow) Object.defineProperty(globalThis, "window", originalWindow);
    else Reflect.deleteProperty(globalThis, "window");
  }
});
