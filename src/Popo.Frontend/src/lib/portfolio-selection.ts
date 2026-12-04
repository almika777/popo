export const portfolioSelectionKey = "popo.selectedPortfolioId";

export function selectedPortfolioId(): string {
  const stored = typeof window === "undefined" ? null : window.sessionStorage.getItem(portfolioSelectionKey);
  const value = Number(stored);
  return stored !== null && /^[1-9]\d*$/.test(stored) && Number.isSafeInteger(value) && value <= 2147483647 ? stored : "1";
}

export function resolvePortfolioSelection(stored: string | null, portfolios: Array<{ id: number }>): number {
  return portfolios.find(portfolio => String(portfolio.id) === stored)?.id ?? portfolios[0]?.id ?? 1;
}

export function buildPortfolioMenu(portfolios: Array<{ id: number; name: string }>, selected?: number) {
  return [
    ...portfolios.map(portfolio => ({ key: `portfolio:${portfolio.id}`, label: portfolio.name, selected: portfolio.id === selected })),
    { key: "create", label: "Создать портфель", selected: false }
  ];
}
