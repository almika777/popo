export type CreditRating =
  | "D" | "C" | "CC" | "CCC" | "B_minus" | "B" | "B_plus"
  | "BB_minus" | "BB" | "BB_plus" | "BBB_minus" | "BBB" | "BBB_plus"
  | "A_minus" | "A" | "A_plus" | "AA_minus" | "AA" | "AA_plus"
  | "AAA_minus" | "AAA";

export type BondCouponType = "Fixed" | "Floating";
export type BondInstrumentType = "Any" | "Floating" | "Fixed";
export type BondYieldDateType = "Maturity" | "Offer";
export type BondYieldCashFlowType = "Coupon" | "Amortization" | "Redemption";

export type BondYieldCashFlow = {
  date: string;
  amount: number;
  type: BondYieldCashFlowType;
  isProjected: boolean;
};

export type BondYieldCalculation = {
  settlementDate: string;
  marketPricePercent: number;
  cleanPrice: number;
  accruedInterest: number;
  dirtyPrice: number;
  faceValue: number;
  cashFlows: BondYieldCashFlow[];
};

export type BondCandidate = {
  secId: string;
  boardId: string;
  shortName: string | null;
  issuerId: number;
  issuerName: string;
  currencyId: string;
  ytm: number;
  buyPrice: number;
  rating: CreditRating;
  maturityDate: string;
  offerDate: string | null;
  couponType: BondCouponType;
  medianDailyVolume: number;
  yieldDate: string;
  yieldDateType: BondYieldDateType;
  calculation: BondYieldCalculation;
};

