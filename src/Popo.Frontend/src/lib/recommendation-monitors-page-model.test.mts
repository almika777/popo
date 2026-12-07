import assert from "node:assert/strict";
import test from "node:test";

import {
  getLatestMonitorRun,
  normalizeExcludedSecurityIds,
  toMonitorRequest,
  toMonitorFormValues
} from "./recommendation-monitors-page-model.ts";
import type { RecommendationMonitor, RecommendationMonitorRun } from "./recommendation-monitors-api.ts";

const monitor: RecommendationMonitor = {
  id: 7,
  name: "BB–AA, 22–25%",
  isActive: true,
  isDeleted: false,
  settings: {
    minimumRating: "BBB",
    maximumRating: "AA",
    minimumMaturityDays: 30,
    maximumMaturityDays: 730,
    minimumMedianDailyVolume: 1_000,
    offerWindowDays: 90,
    minimumYtm: 22,
    maximumYtm: 25,
    instrumentType: "Any",
    faceUnit: null,
    currencyId: null
  }
};

test("monitor form conversion preserves independent rating and YTM ranges", () => {
  const values = toMonitorFormValues(monitor);

  assert.equal(values.name, monitor.name);
  assert.equal(values.minimumRating, "BBB");
  assert.equal(values.maximumRating, "AA");
  assert.equal(values.minimumYtm, 22);
  assert.equal(values.maximumYtm, 25);
  assert.deepEqual(toMonitorRequest(values), {
    name: monitor.name,
    settings: monitor.settings
  });
});

test("global security exclusions are trimmed, uppercased, and deduplicated", () => {
  assert.deepEqual(
    normalizeExcludedSecurityIds([" ru000a10f504 ", "RU000A10F504", "", "sec-1"]),
    ["RU000A10F504", "SEC-1"]
  );
});

test("the newest monitor run remains selectable for its complete snapshot", () => {
  const older: RecommendationMonitorRun = {
    id: 1,
    monitorId: 7,
    scheduledSlot: "2026-12-07T06:00:00Z",
    startedAt: "2026-12-07T06:00:01Z",
    completedAt: "2026-12-07T06:00:12Z",
    status: "Completed",
    error: null,
    candidateCount: 1
  };
  const latest = { ...older, id: 2, candidateCount: 3 };

  assert.equal(getLatestMonitorRun([latest, older])?.id, latest.id);
  assert.equal(getLatestMonitorRun([]), undefined);
});
