import type { CreditRating } from "./cash-investment-recommendations-api";
import type {
  RecommendationMonitor,
  RecommendationMonitorRequest,
  RecommendationMonitorRun
} from "./recommendation-monitors-api";

export type RecommendationMonitorFormValues = {
  name: string;
  minimumRating: CreditRating;
  maximumRating: CreditRating | null;
  minimumMaturityDays: number | null;
  maximumMaturityDays: number | null;
  minimumMedianDailyVolume: number;
  offerWindowDays: number;
  minimumYtm: number;
  maximumYtm: number;
  instrumentType: "Any" | "Floating" | "Fixed";
  faceUnit: string | null;
  currencyId: string | null;
};

export function toMonitorFormValues(monitor: RecommendationMonitor): RecommendationMonitorFormValues {
  return { name: monitor.name, ...monitor.settings };
}

export function toMonitorRequest(values: RecommendationMonitorFormValues): RecommendationMonitorRequest {
  const { name, ...settings } = values;
  return { name: name.trim(), settings: { ...settings, maximumRating: settings.maximumRating ?? null, faceUnit: settings.faceUnit ?? null, currencyId: settings.currencyId ?? null } };
}

export function normalizeExcludedSecurityIds(values: readonly string[]): string[] {
  return [...new Set(values
    .flatMap(value => value.split(/[\s,;]+/))
    .map(value => value.trim().toUpperCase())
    .filter(Boolean))];
}

export function getLatestMonitorRun(runs: readonly RecommendationMonitorRun[]): RecommendationMonitorRun | undefined {
  return runs.reduce<RecommendationMonitorRun | undefined>(
    (latest, run) => !latest || Date.parse(run.scheduledSlot) > Date.parse(latest.scheduledSlot) ? run : latest,
    undefined
  );
}

export function formatMonitorRunStatus(status: RecommendationMonitorRun["status"]): string {
  switch (status) {
    case "Completed": return "Готово";
    case "Failed": return "Ошибка";
    case "Running": return "Выполняется";
  }
}
