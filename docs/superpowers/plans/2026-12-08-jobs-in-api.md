# Фоновые задачи в API Implementation Plan

> **For agentic workers:** Выполнить текущим агентом в checkout; пользователь явно поручил перенос.

**Goal:** Удалить самостоятельный `Popo.Jobs` host и выполнять все фоновые задачи в `Popo.Api`.

**Architecture:** Перенести job/bootstrap source в API assembly, переименовать namespaces и подключить существующие Hangfire storage, очереди и Dashboard к API host. Удалить отдельный проект, Docker Compose service и ссылки на прежнее размещение.

**Tech Stack:** .NET 10, ASP.NET Core, Hangfire.PostgreSql, NUnit, Docker Compose.

**Spec:** `docs/superpowers/specs/2026-12-08-jobs-in-api-design.md`

## Ограничения

- Сохранить очереди `fast/default`, `long`, `monitor` и все расписания.
- Сохранить тот же PostgreSQL connection string и запуск миграций до bootstrap.
- Не менять бизнес-логику фоновых задач.

## Задачи

### 1. Перенос кода Jobs

- [x] Обновить ссылку и namespace `RecommendationMonitorJobsTests` на API assembly; убедиться, что тест падает до переноса.
- [x] Переместить `src/Popo.Jobs/Jobs`, `Initialization`, scheduler и authorization filter в `src/Popo.Api/Jobs`; переименовать пространства имён.
- [x] Перенести регистрации job implementations и bootstrap без повторной регистрации Storage/HTTP/Core.
- [x] Повторно выполнить затронутые тесты.

### 2. Запуск Hangfire в API

- [x] Настроить Hangfire PostgreSQL storage и серверы трёх очередей в API host.
- [x] Подключить bootstrap и локально ограниченный Dashboard `/hangfire`.
- [x] Удалить повторную конфигурацию Hangfire из `ClosedPositionSessionsRegistration`.

### 3. Удаление старого host

- [x] Удалить `Popo.Jobs` из `Popo.sln` и ссылку на него из test project; удалить исходный project directory.
- [x] Удалить Docker Compose service `jobs`; Dashboard доступен через backend/API на `5109/hangfire`.
- [x] Перевести конфигурационный fallback, документацию и текущие ссылки с `Popo.Jobs` на `Popo.Api`.
- [x] Сохранить обработку уже поставленных в очередь задач с сериализованными типами `Popo.Jobs`.

### 4. Проверка

- [x] Собрать solution и прогнать затронутые backend tests.
- [x] Проверить `git diff-files --check` и поиск оставшихся runtime-ссылок на `Popo.Jobs`.
- [x] Убедиться, что frontend и migration tooling по-прежнему используют API health-check и настройки.
