export type TransactionKind = 1 | 2;
export type TransactionStatus = 1 | 2 | 3;
export type View = 'dashboard' | 'transactions' | 'reports' | 'goals' | 'recurring' | 'cards';

export type Dashboard = {
  currencyCode: string;
  from: string;
  to: string;
  confirmedIncome: number;
  confirmedExpense: number;
  confirmedCardExpense: number;
  balance: number;
};

export type Category = {
  id: string;
  name: string;
  type: TransactionKind;
  icon?: string;
  color?: string;
  isArchived: boolean;
};

export type Transaction = {
  id: string;
  categoryId: string;
  amount: number;
  currencyCode: string;
  occurredOn: string;
  description?: string;
  status: TransactionStatus;
  type: TransactionKind;
  paymentMethod?: 1 | 2 | 3 | 4;
  creditCardId?: string;
  installmentCount?: number;
  installmentNumber?: number;
  purchaseId?: string;
};

export type FinancialGoal = {
  id: string;
  name: string;
  targetAmount: number;
  currencyCode: string;
  targetDate: string;
  status: 1 | 2 | 3;
};

export type RecurringTransaction = {
  id: string;
  categoryId: string;
  type: TransactionKind;
  amount: number;
  currencyCode: string;
  frequency: 1 | 2 | 3;
  nextOccurrenceOn: string;
  endsOn?: string;
  description?: string;
  isActive: boolean;
};

export type RecurringOccurrence = {
  recurrenceId: string;
  categoryId: string;
  type: TransactionKind;
  amount: number;
  currencyCode: string;
  occurredOn: string;
  description?: string;
};

export type CreditCard = {
  id: string;
  name: string;
  creditLimit: number;
  usedLimit: number;
  availableLimit: number;
  currencyCode: string;
  closingDay: number;
  dueDay: number;
  color: string;
  isArchived: boolean;
};

export type Invoice = {
  id: string;
  creditCardId: string;
  currencyCode: string;
  billingPeriod: string;
  dueOn: string;
  status: 1 | 2 | 3 | 4;
  totalAmount: number;
};
