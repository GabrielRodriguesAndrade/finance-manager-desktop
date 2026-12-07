export const localIsoDate = (date = new Date()) => {
  const year = date.getFullYear();
  const month = String(date.getMonth() + 1).padStart(2, '0');
  const day = String(date.getDate()).padStart(2, '0');
  return `${year}-${month}-${day}`;
};

export const currentMonth = () => {
  const now = new Date();
  return monthRange(now.getFullYear(), now.getMonth());
};

export const monthRange = (year: number, monthIndex: number) => ({
  from: localIsoDate(new Date(year, monthIndex, 1)),
  to: localIsoDate(new Date(year, monthIndex + 1, 0)),
});

export const shiftMonth = (from: string, amount: number) => {
  const [year, month] = from.split('-').map(Number);
  const date = new Date(year, month - 1 + amount, 1);
  return monthRange(date.getFullYear(), date.getMonth());
};

export const formatMoney = (value: number, currency = 'BRL') =>
  new Intl.NumberFormat('pt-BR', { style: 'currency', currency }).format(value);

export const formatDate = (value: string) => {
  const [year, month, day] = value.split('-').map(Number);
  return new Intl.DateTimeFormat('pt-BR').format(new Date(year, month - 1, day));
};

export const formatMonth = (value: string) => {
  const [year, month] = value.split('-').map(Number);
  const formatted = new Intl.DateTimeFormat('pt-BR', { month: 'long', year: 'numeric' }).format(new Date(year, month - 1, 1));
  return formatted.charAt(0).toUpperCase() + formatted.slice(1);
};

export const parseMoney = (value: string) => {
  const input = value.trim();
  const plain = /^\d+(?:[.,]\d{1,2})?$/.test(input);
  const grouped = /^\d{1,3}(?:\.\d{3})+(?:,\d{1,2})?$/.test(input);
  if (!plain && !grouped) return Number.NaN;

  const normalized = (grouped ? input.replaceAll('.', '') : input).replace(',', '.');
  const parsed = Number(normalized);
  if (!Number.isSafeInteger(Math.round(parsed * 100))) return Number.NaN;
  const [integer, fraction = ''] = normalized.split('.');
  const expected = `${integer.replace(/^0+(?=\d)/, '')}.${fraction.padEnd(2, '0')}`;
  return parsed.toFixed(2) === expected ? parsed : Number.NaN;
};
