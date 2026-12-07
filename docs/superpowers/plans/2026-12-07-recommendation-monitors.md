# Мониторы рекомендаций Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add independently configurable recurring bond-recommendation monitors with full, permanent run history, global issuer/security exclusions, and a standalone frontend page.

**Architecture:** Core owns monitor criteria, selection, and contracts; Storage persists monitor definitions, global exclusions, run records, and full result items. A Hangfire recurring dispatcher enqueues finite per-monitor jobs on the shared schedule so monitors run independently and concurrently.

**Tech Stack:** .NET 10, EF Core/Npgsql, Hangfire.PostgreSql, NUnit, Next.js 16, TypeScript, Node test runner.

**Spec:** `docs/superpowers/specs/2026-12-07-recommendation-monitors-design.md`

## Global Constraints

- Schedule scans every five minutes from 09:00 through 21:55 Moscow time; do not enqueue from 22:00 onward.
- Persist every complete result snapshot indefinitely, including empty results and failed-run status.
- Issuer and security exclusions are global and applied to every monitor; issuer exclusions stay shared with manual recommendations.
- Do not add email, Telegram, web push, authentication, or portfolio-scoped monitor settings.
- Use EF Core-generated migrations only; do not hand-edit migration or model snapshot files.
- Tests must use unique data, scoped assertions, deterministic cleanup, and must not delete another test's data.

## Review Focus

- Rating and YTM range endpoints are inclusive; invalid minimum/maximum combinations are rejected.
- Global issuer/security exclusions apply across monitors and manual recommendation calculation.
- Empty results and failed runs still produce visible history rows; old snapshots remain available.
- Duplicate dispatch for the same monitor/time slot does not create duplicate history snapshots.
- A monitor scan error does not prevent other monitors from being enqueued or completed.
- Schedule uses Moscow timezone and does not enqueue at/after the 22:00 boundary.

---

### Task 1: Core monitor contracts and filtering

**Files:**
- Create: `src/Popo.Core/Recommendations/Monitoring/RecommendationMonitorContracts.cs`
- Create: `src/Popo.Core/Recommendations/Monitoring/RecommendationMonitorCalculationService.cs`
- Modify: `src/Popo.Core/Recommendations/CashRecommendationService.cs`
- Create: `src/Popo.Core/Recommendations/RecommendationMonitorFilter.cs`
- Test: `tests/Popo.Tests/RecommendationMonitorFilterTests.cs`
- Test: `tests/Popo.Tests/CashRecommendationServiceTests.cs`

**Interfaces:**
- Monitor settings contain the existing `InvestmentStrategySettings` fields plus nullable maximum rating.
- The calculation entry point accepts a monitor settings value and cancellation token, returns a complete filtered candidate list, and applies both global exclusion sets.
- Manual recommendation calculation uses the same global security exclusions.

- [x] Write literal tests for inclusive rating/YTM bounds, min/max rating, global issuer exclusion, global security exclusion, and unchanged monitor independence.
- [x] Run only the affected NUnit tests and confirm they fail because the monitor contracts/behavior are absent.
- [x] Implement the minimal contracts and shared filtering behavior.
- [x] Run affected tests and confirm they pass.

### Task 2: Persistent monitors, exclusions, and full run snapshots

**Files:**
- Create: monitor, monitor-run, and excluded-security entities/providers under `src/Popo.Storage/`
- Modify: `src/Popo.Storage/PopoDbContext.cs`, `src/Popo.Storage/ServiceCollectionExtensions.cs`
- Create: generated EF Core migration under `src/Popo.Storage/Migrations/`
- Test: `tests/Popo.Storage.Tests/RecommendationMonitorStoreTests.cs`

**Interfaces:**
- Store CRUD supports monitor list/get/save/delete/active state, active monitor IDs, global security exclusions, run start/complete/fail, and run-history/list-detail reads.
- Run identity includes `MonitorId` and scheduled slot; result items preserve all visible historical recommendation values.

- [x] Write integration tests for independent monitor settings, shared exclusions, complete snapshots, failed runs, archive retention, and duplicate slot idempotency.
- [x] Run the new storage tests and confirm they fail before implementation.
- [x] Implement EF entities/configuration/provider and generate migration with `dotnet ef migrations add`.
- [x] Run the storage tests and confirm they pass against PostgreSQL.

### Task 3: Hangfire dispatcher and independent scan jobs

**Files:**
- Create: `src/Popo.Jobs/Jobs/RecommendationMonitorDispatcherJob.cs`
- Create: `src/Popo.Jobs/Jobs/RecommendationMonitorSchedule.cs`
- Modify: `src/Popo.Jobs/RecurringJobsScheduler.cs`, `src/Popo.Jobs/Program.cs`, `src/Popo.Jobs/Jobs/ServiceCollectionExtensions.cs`
- Test: `tests/Popo.Tests/RecommendationMonitorJobsTests.cs`

- [x] Test that one dispatch enqueues one finite run per active monitor, with a shared scheduled slot, and that failures are isolated.
- [x] Test schedule boundary/next-run behavior in Moscow time and unique run-slot handling.
- [x] Run the new job tests and confirm they fail before implementation.
- [x] Register the five-minute dispatcher and a multi-worker monitor queue; each run writes a complete snapshot or failure record.
- [x] Run the job tests and confirm they pass.

### Task 4: Monitor and exclusion API

**Files:**
- Create: monitor API request/response models, validator, application-service, and `RecommendationMonitorsController` under `src/Popo.Api/`
- Modify: `src/Popo.Api/ApiServiceCollectionExtensions.cs`
- Test: `tests/Popo.Tests/RecommendationMonitorRequestValidatorTests.cs`
- Test: `tests/Popo.Tests/RecommendationMonitorsServiceTests.cs`

- [x] Test request validation, monitor creation, missing/archived monitor errors, shared exclusions, run history, and snapshot persistence.
- [x] Run affected API tests and confirm they fail before implementation.
- [x] Implement API contracts, service layer, and register dependencies.
- [x] Run affected API tests and confirm they pass.

### Task 5: Standalone monitor page

**Files:**
- Create: `src/Popo.Frontend/src/lib/recommendation-monitors-api.ts`
- Create: `src/Popo.Frontend/src/lib/recommendation-monitors-page-model.ts`
- Create: `src/Popo.Frontend/src/lib/recommendation-monitors-page-model.test.mts`
- Create: `src/Popo.Frontend/src/app/recommendation-monitors/page.tsx`
- Modify: `src/Popo.Frontend/src/app/app-navigation.tsx`
- Modify: frontend API/page tests only as required.

- [x] Write tests for monitor/run response formatting and global exclusion selection before implementation.
- [x] Run the new Node tests and confirm they fail because the monitor page model is absent.
- [x] Implement API client, model helpers, and a separate page for monitor CRUD, shared exclusions, latest snapshot, and full run history.
- [x] Add desktop and mobile navigation and verify selected-route behavior.
- [x] Run frontend tests and `npm run build -- --webpack`.

### Task 6: End-to-end verification and report

**Files:**
- Modify: `README.md`, `docs/project.md`, `docs/modules/jobs.md`, `docs/modules/api.md`, `docs/modules/core.md`, `docs/modules/storage.md`
- Create: `docs/reports/2026-12-07-recommendation-monitors-implementation.md`

- [x] Run all backend and frontend tests and build commands.
- [x] Verify schedule registration, migration, API and frontend routes against the spec checklist.
- [x] Write the final report with the actual flow, assumptions, files, tests, build results, and remaining limitations.
