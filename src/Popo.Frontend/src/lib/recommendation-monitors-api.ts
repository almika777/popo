import type { BondInstrumentType, CashRecommendationBond, CreditRating } from "./cash-investment-recommendations-api";

const apiBaseUrl = process.env.NEXT_PUBLIC_API_URL ?? "http://localhost:5109/api";

export type RecommendationMonitorSettings = {
  minimumRating: CreditRating;
  maximumRating: CreditRating | null;
  minimumMaturityDays: number | null;
  maximumMaturityDays: number | null;
  minimumMedianDailyVolume: number;
  offerWindowDays: number;
  minimumYtm: number;
  maximumYtm: number;
  instrumentType: BondInstrumentType;
  faceUnit: string | null;
  currencyId: string | null;
};

export type RecommendationMonitorRequest = {
  name: string;
  settings: RecommendationMonitorSettings;
};

export type RecommendationMonitor = RecommendationMonitorRequest & {
  id: number;
  isActive: boolean;
  isDeleted: boolean;
};

export type RecommendationMonitorRunStatus = "Running" | "Completed" | "Failed";

export type RecommendationMonitorRun = {
  id: number;
  monitorId: number;
  scheduledSlot: string;
  startedAt: string;
  completedAt: string | null;
  status: RecommendationMonitorRunStatus;
  error: string | null;
  candidateCount: number;
};

export type RecommendationMonitorRunDetails = {
  run: RecommendationMonitorRun;
  candidates: CashRecommendationBond[];
};

export type RecommendationMonitorExclusions = {
  issuerIds: number[];
  securityIds: string[];
};

export type RecommendationMonitorIssuer = { id: number; name: string };
export type RecommendationMonitorReferenceData = {
  issuers: RecommendationMonitorIssuer[];
  tradingCurrencies: string[];
  faceUnits: string[];
};

async function request<T>(path: string, init?: RequestInit): Promise<T> {
  let response: Response;
  try {
    response = await fetch(`${apiBaseUrl}${path}`, {
      ...init,
      cache: "no-store",
      headers: { "Content-Type": "application/json", ...(init?.headers ?? {}) }
    });
  } catch {
    throw new Error("Не удалось подключиться к серверу.");
  }

  if (!response.ok) {
    const message = await response.text();
    throw new Error(message && !message.trimStart().startsWith("<") ? message : `Ошибка запроса: ${response.status}`);
  }

  if (response.status === 202 || response.status === 204) return undefined as T;
  try {
    return await response.json() as T;
  } catch {
    throw new Error("Сервер вернул некорректный ответ.");
  }
}

export const recommendationMonitorsApi = {
  getMonitors: () => request<RecommendationMonitor[]>("/recommendation-monitors"),
  createMonitor: (body: RecommendationMonitorRequest) => request<RecommendationMonitor>("/recommendation-monitors", { method: "POST", body: JSON.stringify(body) }),
  updateMonitor: (id: number, body: RecommendationMonitorRequest) => request<RecommendationMonitor>(`/recommendation-monitors/${id}`, { method: "PUT", body: JSON.stringify(body) }),
  deleteMonitor: (id: number) => request<void>(`/recommendation-monitors/${id}`, { method: "DELETE" }),
  setMonitorActive: (id: number, isActive: boolean) => request<void>(`/recommendation-monitors/${id}/active`, { method: "PUT", body: JSON.stringify({ isActive }) }),
  getRuns: (id: number) => request<RecommendationMonitorRun[]>(`/recommendation-monitors/${id}/runs`),
  getRunDetails: (id: number) => request<RecommendationMonitorRunDetails>(`/recommendation-monitors/runs/${id}`),
  getExclusions: () => request<RecommendationMonitorExclusions>("/recommendation-monitors/exclusions"),
  updateExclusions: (body: RecommendationMonitorExclusions) => request<void>("/recommendation-monitors/exclusions", { method: "PUT", body: JSON.stringify(body) }),
  getReferenceData: async (): Promise<RecommendationMonitorReferenceData> => {
    const data = await request<Partial<RecommendationMonitorReferenceData>>("/recommendations/cash/page");
    return { issuers: data.issuers ?? [], tradingCurrencies: data.tradingCurrencies ?? [], faceUnits: data.faceUnits ?? [] };
  }
};

