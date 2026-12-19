import { FormEvent, ReactNode, useEffect, useMemo, useRef, useState } from 'react';
import { ApiError, authRequest, logoutSession, refreshSession, request, requestPasswordReset, resetPassword, setAccessToken } from './api';
import type { Category, CreditCard, Dashboard, FinancialGoal, Invoice, RecurringOccurrence, RecurringTransaction, Transaction, TransactionKind, View } from './types';
import { currentMonth, formatDate, formatMoney, formatMonth, localIsoDate, parseMoney, shiftMonth } from './utils';
import { downloadWorkbook } from './reportExport';

const chartColors = ['#356f66', '#e14b5a', '#0d9488', '#7c3aed', '#d97706', '#475467'];
const categoryLabel = (category: Category) => category.icon ? `${category.icon} ${category.name}` : category.name;
const pastelCategoryColors = [
  { label: 'Rosa', value: '#f9c6d0' },
  { label: 'Pêssego', value: '#f9cfac' },
  { label: 'Amarelo', value: '#f7e4a4' },
  { label: 'Verde', value: '#c2e7b6' },
  { label: 'Menta', value: '#ace0d0' },
  { label: 'Azul', value: '#b7dcf2' },
  { label: 'Lavanda', value: '#d4c4ef' },
  { label: 'Cinza', value: '#d8dce6' },
];
const categoryIcons = ['🏷️', '🍔', '🏠', '🚗', '🛍️', '🎓', '💊', '💼', '📈', '🎉'];
const frequencyName: Record<number, string> = { 1: 'Semanal', 2: 'Mensal', 3: 'Anual' };
const invoiceStatus: Record<number, string> = { 1: 'Aberta', 2: 'Fechada', 3: 'Paga', 4: 'Cancelada' };
const paymentMethodName: Record<number, string> = { 1: 'Pix', 2: 'Dinheiro', 3: 'Cartão à vista', 4: 'Cartão de crédito' };
type DashboardPalette = { balance: string; income: string; expense: string; card: string; other: string };
const defaultDashboardPalette: DashboardPalette = { balance: '#356f66', income: '#0d9488', expense: '#c93445', card: '#7c3aed', other: '#d74756' };
const dashboardPaletteStorageKey = 'finance-manager-dashboard-palette-v1';
const categoryPaletteStorageKey = 'finance-manager-category-palette-v1';
type Notice = { kind: 'error' | 'success'; text: string } | null;
type IconName = 'overview' | 'transactions' | 'reports' | 'goals' | 'recurring' | 'cards' | 'logout' | 'more' | 'plus' | 'palette' | 'empty';

function Icon({ name, size = 20 }: { name: IconName; size?: number }) {
  const paths: Record<IconName, ReactNode> = {
    overview: <><path d="M3 3v7h7V3H3Z" /><path d="M14 3v4h7V3h-7Z" /><path d="M14 11v10h7V11h-7Z" /><path d="M3 14v7h7v-7H3Z" /></>,
    transactions: <><path d="M7 3v18" /><path d="m3 7 4-4 4 4" /><path d="M17 21V3" /><path d="m13 17 4 4 4-4" /></>,
    reports: <><path d="M4 19V9" /><path d="M10 19V5" /><path d="M16 19v-7" /><path d="M22 19H2" /></>,
    goals: <><circle cx="12" cy="12" r="9" /><circle cx="12" cy="12" r="5" /><circle cx="12" cy="12" r="1" /></>,
    recurring: <><path d="M20 7h-5V2" /><path d="M20 7a8 8 0 1 0 1 7" /></>,
    cards: <><rect x="2.5" y="5" width="19" height="14" rx="2" /><path d="M2.5 10h19" /><path d="M6 15h3" /></>,
    logout: <><path d="M10 17l5-5-5-5" /><path d="M15 12H3" /><path d="M14 4h5a2 2 0 0 1 2 2v12a2 2 0 0 1-2 2h-5" /></>,
    more: <><circle cx="5" cy="12" r="1" /><circle cx="12" cy="12" r="1" /><circle cx="19" cy="12" r="1" /></>,
    plus: <><path d="M12 5v14" /><path d="M5 12h14" /></>,
    palette: <><path d="M12 22a10 10 0 1 0 0-20c-1.1 0-2 .9-2 2v1.2c0 1.1-.9 2-2 2H6.8a2 2 0 0 0-2 2c0 7.1 5.1 12.8 7.2 12.8Z" /><circle cx="16" cy="8" r="1" /><circle cx="12" cy="6" r="1" /><circle cx="17" cy="13" r="1" /></>,
    empty: <path d="m12 3 9 9-9 9-9-9 9-9Z" />
  };
  return <svg className="icon" width={size} height={size} viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">{paths[name]}</svg>;
}

function NoticeView({ notice }: { notice: Notice }) {
  return notice ? <p className={`notice ${notice.kind}`} role={notice.kind === 'error' ? 'alert' : 'status'}>{notice.text}</p> : null;
}

function SectionHeader({ title, description, action }: { title: string; description?: string; action?: ReactNode }) {
  return <div className="section-heading"><div><h2>{title}</h2>{description && <p className="muted">{description}</p>}</div>{action}</div>;
}

function AuthScreen({ onAuthenticated }: { onAuthenticated: () => Promise<void> }) {
  const isDesktop = import.meta.env.MODE === 'desktop';
  const resetTokenFromUrl = isDesktop ? '' : new URLSearchParams(window.location.hash.slice(1)).get('token') ?? '';
  const [mode, setMode] = useState<'login' | 'register' | 'forgot' | 'reset'>(() => resetTokenFromUrl ? 'reset' : 'login');
  const [busy, setBusy] = useState(false);
  const [notice, setNotice] = useState<Notice>(null);
  const [developmentToken, setDevelopmentToken] = useState(resetTokenFromUrl);
  useEffect(() => {
    if (!resetTokenFromUrl) return;
    window.history.replaceState({}, document.title, window.location.pathname);
  }, [resetTokenFromUrl]);
  const submit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault(); const form = event.currentTarget; const data = new FormData(form);
    setBusy(true); setNotice(null);
    let accountCreated = false;
    try {
      if (mode === 'forgot') {
        const result = await requestPasswordReset(String(data.get('email')));
        setDevelopmentToken(result.developmentResetToken ?? '');
        setMode('reset');
        setNotice({ kind: 'success', text: result.developmentResetToken ? 'Token local gerado. Defina sua nova senha.' : 'Se a conta existir, as instruções de recuperação serão enviadas.' });
        return;
      }
      if (mode === 'reset') {
        const password = String(data.get('password'));
        if (password !== String(data.get('confirmPassword'))) throw new Error('password-mismatch');
        await resetPassword(String(data.get('token')), password);
        form.reset(); setDevelopmentToken(''); setMode('login');
        setNotice({ kind: 'success', text: 'Senha redefinida. Entre com a nova senha.' });
        return;
      }
      const email = String(data.get('email'));
      const password = String(data.get('password'));
      if (mode === 'register') {
        await authRequest('register', email, password);
        accountCreated = true;
      }

      const session = await authRequest('login', email, password);
      if (!session?.accessToken) throw new Error('missing-access-token');
      setAccessToken(session.accessToken);
      await onAuthenticated();
    } catch (error) {
      if (accountCreated) {
        setAccessToken(null);
        setMode('login');
        setNotice({ kind: 'error', text: 'Conta criada. Não foi possível entrar automaticamente. Tente entrar com a senha que você acabou de criar.' });
        return;
      }

      const status = error instanceof ApiError ? error.status : 0;
      const connectionFailed = error instanceof TypeError || status >= 500;
      setNotice({ kind: 'error', text: connectionFailed ? 'Não foi possível conectar ao servidor. Verifique se a API está em execução e tente novamente.' : status === 409 ? 'Este e-mail já está cadastrado.' : status === 429 ? 'Muitas tentativas. Aguarde um minuto.' : mode === 'login' ? 'E-mail ou senha inválidos.' : mode === 'reset' ? 'Token inválido, expirado ou senhas diferentes.' : mode === 'forgot' ? 'Não foi possível solicitar a recuperação.' : 'Use um e-mail válido e uma senha com pelo menos 12 caracteres, uma letra maiúscula e um número.' });
    } finally { setBusy(false); }
  };
  const title = mode === 'login' ? 'Bem-vindo de volta' : mode === 'register' ? 'Crie sua conta' : mode === 'forgot' ? 'Recuperar senha' : 'Definir nova senha';
  const passwordPattern = '(?=.*[A-Z])(?=.*[0-9]).{12,128}';
  return <main className="auth-layout"><section className="brand" aria-labelledby="brand-title"><span className="eyebrow">FINANCE MANAGER</span><h1 id="brand-title">Seu dinheiro,<br />com clareza.</h1><p>Organize receitas, despesas, cartões, recorrências e metas em um só lugar.</p></section><section className="auth-card" aria-labelledby="auth-title"><div className="segmented" role="tablist" aria-label="Acesso"><button type="button" role="tab" aria-selected={mode === 'login'} className={mode === 'login' ? 'active' : ''} onClick={() => { setMode('login'); setNotice(null); }}>Entrar</button><button type="button" role="tab" aria-selected={mode === 'register'} className={mode === 'register' ? 'active' : ''} onClick={() => { setMode('register'); setNotice(null); }}>Criar conta</button></div><h2 id="auth-title">{title}</h2><p className="muted">{mode === 'login' ? 'Acesse sua visão financeira.' : mode === 'register' ? 'Comece a organizar suas finanças hoje.' : mode === 'forgot' ? 'Informe o e-mail cadastrado.' : 'Use o token recebido e escolha uma nova senha.'}</p><form onSubmit={submit}>{mode !== 'reset' && <label>E-mail<input name="email" type="email" autoComplete="email" required /></label>}{mode === 'reset' && <label>Token de recuperação<input name="token" defaultValue={developmentToken} autoComplete="one-time-code" required /></label>}{mode !== 'forgot' && <label>{mode === 'reset' ? 'Nova senha' : 'Senha'}<input name="password" type="password" minLength={mode === 'login' ? undefined : 12} maxLength={128} pattern={mode === 'login' ? undefined : passwordPattern} title={mode === 'login' ? undefined : 'Use pelo menos 12 caracteres, uma letra maiúscula e um número.'} autoComplete={mode === 'login' ? 'current-password' : 'new-password'} aria-describedby={mode !== 'login' ? 'password-help' : undefined} required /></label>}{mode === 'reset' && <label>Confirmar nova senha<input name="confirmPassword" type="password" minLength={12} maxLength={128} pattern={passwordPattern} title="Use pelo menos 12 caracteres, uma letra maiúscula e um número." autoComplete="new-password" required /></label>}{(mode === 'register' || mode === 'reset') && <div id="password-help" className="password-requirements"><strong>Sua senha deve ter:</strong><ul><li>Pelo menos 12 caracteres</li><li>Uma letra maiúscula</li><li>Um número</li></ul></div>}<NoticeView notice={notice} /><button className="primary" disabled={busy}>{busy ? 'Aguarde…' : mode === 'login' ? 'Entrar' : mode === 'register' ? 'Criar conta' : mode === 'forgot' ? 'Gerar recuperação' : 'Redefinir senha'}</button>{!isDesktop && mode === 'login' && <button type="button" className="card-link" onClick={() => { setMode('forgot'); setNotice(null); }}>Esqueci minha senha</button>}{(mode === 'forgot' || mode === 'reset') && <button type="button" className="card-link" onClick={() => { setMode('login'); setNotice(null); }}>Voltar para o login</button>}</form></section></main>;
}

type DeleteConfirmation = { title: string; description: string; remove: () => void };

function ConfirmDeletion({ confirmation, onClose }: { confirmation: DeleteConfirmation; onClose: () => void }) {
  const dialog = useRef<HTMLDialogElement>(null);
  useEffect(() => {
    if (dialog.current && !dialog.current.open) dialog.current.showModal();
  }, []);

  return <dialog ref={dialog} className="category-dialog" aria-labelledby="delete-title" aria-describedby="delete-description" onClose={onClose}>
    <header className="category-dialog-header"><h2 id="delete-title">{confirmation.title}</h2></header>
    <p id="delete-description" className="muted">{confirmation.description}</p>
    <form method="dialog" className="confirmation-actions">
      <button className="secondary" autoFocus>Voltar</button>
      <button type="button" className="secondary danger-action" onClick={() => {
        dialog.current?.close();
        confirmation.remove();
      }}>Excluir</button>
    </form>
  </dialog>;
}

function RecurrenceForecast({ occurrences, categories, balance, period }: {
  occurrences: RecurringOccurrence[];
  categories: Category[];
  balance: number;
  period: { from: string; to: string };
}) {
  if (occurrences.length === 0) return null;
  const expectedBalance = occurrences.reduce((total, item) => total + (item.type === 1 ? item.amount : -item.amount), balance);
  return <section className="panel transactions">
    <SectionHeader title={`Recorrências previstas · ${formatMonth(period.from)}`}
      action={<strong>Saldo previsto {formatMoney(expectedBalance)}</strong>} />
    <ul className="forecast-list">
      {occurrences.map(item => <li key={`${item.recurrenceId}-${item.occurredOn}`}>
        <span>{item.description || categories.find(category => category.id === item.categoryId)?.name || 'Recorrência'}</span>
        <time dateTime={item.occurredOn}>{formatDate(item.occurredOn)}</time>
        <strong className={item.type === 1 ? 'income' : 'expense'}>
          {item.type === 1 ? '+' : '-'} {formatMoney(item.amount, item.currencyCode)}
        </strong>
      </li>)}
    </ul>
  </section>;
}

export default function App() {
  const [authenticated, setAuthenticated] = useState(false), [restoring, setRestoring] = useState(true);
  const [view, setView] = useState<View>('dashboard'), [period, setPeriod] = useState(currentMonth);
  const [dashboard, setDashboard] = useState<Dashboard | null>(null), [categories, setCategories] = useState<Category[]>([]), [allItems, setAllItems] = useState<Transaction[]>([]);
  const [forecast, setForecast] = useState<RecurringOccurrence[]>([]);
  const [deletion, setDeletion] = useState<DeleteConfirmation | null>(null);
  const items = allItems.filter(item => item.currencyCode === 'BRL' && item.occurredOn >= period.from && item.occurredOn <= period.to);
  const [goals, setGoals] = useState<FinancialGoal[]>([]), [recurring, setRecurring] = useState<RecurringTransaction[]>([]), [cards, setCards] = useState<CreditCard[]>([]), [invoices, setInvoices] = useState<Invoice[]>([]), [invoice, setInvoice] = useState<Invoice | null>(null);
  const [notice, setNotice] = useState<Notice>(null), [busy, setBusy] = useState<string | null>(null);
  const [moreOpen, setMoreOpen] = useState(false);
  const [keepTransactionDraft, setKeepTransactionDraft] = useState(false);
  const restored = useRef(false);

  const loadFinancial = async (range = period) => {
    const query = `currency=BRL&from=${range.from}&to=${range.to}`;
    const [summary, incomes, expenses, projected] = await Promise.all([
      request<Dashboard>(`/api/reports/cash-flow?${query}`),
      request<Omit<Transaction, 'type'>[]>('/api/incomes'),
      request<Omit<Transaction, 'type'>[]>('/api/expenses'),
      request<RecurringOccurrence[]>(`/api/recurring-transactions/forecast?from=${range.from}&to=${range.to}`),
    ]);
    setDashboard(summary);
    setAllItems([...incomes.map(item => ({ ...item, type: 1 as const })), ...expenses.map(item => ({ ...item, type: 2 as const }))]
      .sort((a, b) => b.occurredOn.localeCompare(a.occurredOn)));
    setForecast(projected.filter(item => item.currencyCode === 'BRL'));
  };
  const loadReferenceData = async () => {
    const [categoryData, goalData, recurringData, cardData, invoiceData] = await Promise.all([request<Category[]>('/api/categories'), request<FinancialGoal[]>('/api/financial-goals'), request<RecurringTransaction[]>('/api/recurring-transactions'), request<CreditCard[]>('/api/credit-cards?includeArchived=false'), request<Invoice[]>('/api/invoices')]);
    setCategories(categoryData); setGoals(goalData); setRecurring(recurringData); setCards(cardData); setInvoices(invoiceData); setInvoice(current => current ? invoiceData.find(entry => entry.id === current.id) ?? null : null);
  };
  const loadEverything = async (range = period) => {
    await request('/api/recurring-transactions/sync', { method: 'POST' });
    await Promise.all([loadFinancial(range), loadReferenceData()]);
  };
  useEffect(() => { if (restored.current) return; restored.current = true; void (async () => { const token = await refreshSession(); if (token) { try { await loadEverything(); setAuthenticated(true); } catch { setAccessToken(null); } } setRestoring(false); })(); }, []);
  const changePeriod = async (direction: number) => { const next = shiftMonth(period.from, direction); setBusy('period'); setNotice(null); try { await loadEverything(next); setPeriod(next); } catch { setNotice({ kind: 'error', text: 'Não foi possível carregar o período selecionado.' }); } finally { setBusy(null); } };
  const action = async (key: string, operation: () => Promise<void>, success: string) => { setBusy(key); setNotice(null); try { await operation(); setNotice({ kind: 'success', text: success }); } catch (error) { setNotice({ kind: 'error', text: error instanceof ApiError && error.message.includes('available credit') ? 'A compra ultrapassa o limite disponível deste cartão.' : error instanceof ApiError && error.status === 409 && (error.message.startsWith('Não foi possível alterar o lançamento.') || error.message === 'Já existe uma fatura para este cartão e mês.') ? error.message : error instanceof ApiError && error.status === 409 ? 'Já existe um registro com estes dados.' : error instanceof ApiError && error.status === 404 ? 'O registro não foi encontrado.' : 'Não foi possível concluir a operação. Revise os dados e tente novamente.' }); } finally { setBusy(null); } };
  const logout = async () => { setBusy('logout'); await logoutSession(); setAuthenticated(false); setDashboard(null); setAllItems([]); setForecast([]); setDeletion(null); setKeepTransactionDraft(false); setCategories([]); setGoals([]); setRecurring([]); setCards([]); setInvoices([]); setInvoice(null); setBusy(null); };
  if (restoring) return <main className="centered"><div className="spinner" /><p>Carregando seu espaço financeiro…</p></main>;
  if (!authenticated) return <AuthScreen onAuthenticated={async () => { await loadEverything(); setAuthenticated(true); }} />;

  const nav: { id: View; label: string; shortLabel: string; icon: IconName }[] = [{ id: 'dashboard', label: 'Visão geral', shortLabel: 'Início', icon: 'overview' }, { id: 'transactions', label: 'Lançamentos', shortLabel: 'Lançar', icon: 'transactions' }, { id: 'reports', label: 'Relatórios', shortLabel: 'Relatórios', icon: 'reports' }, { id: 'goals', label: 'Metas', shortLabel: 'Metas', icon: 'goals' }, { id: 'recurring', label: 'Recorrências', shortLabel: 'Recorrências', icon: 'recurring' }, { id: 'cards', label: 'Cartões e faturas', shortLabel: 'Cartões', icon: 'cards' }];
  const selectView = (next: View) => { setView(next); setKeepTransactionDraft(false); setNotice(null); setMoreOpen(false); window.scrollTo({ top: 0, behavior: window.matchMedia('(prefers-reduced-motion: reduce)').matches ? 'auto' : 'smooth' }); };
  const mobilePrimary = nav.filter(item => ['dashboard', 'transactions', 'goals', 'cards'].includes(item.id));
  const mobileSecondary = nav.filter(item => ['reports', 'recurring'].includes(item.id));
  const periodForecast = <RecurrenceForecast occurrences={forecast} categories={categories} balance={dashboard?.balance ?? 0} period={period} />;
  return <div className="app-shell">
    <aside className="sidebar">
      <div className="logo"><span>FM</span><div><strong>Finance Manager</strong><small>Controle financeiro</small></div></div>
      <nav aria-label="Navegação principal">{nav.map(item => <button type="button" key={item.id} aria-current={view === item.id ? 'page' : undefined} className={view === item.id ? 'active' : ''} onClick={() => selectView(item.id)}><Icon name={item.icon} />{item.label}</button>)}</nav>
      <div className="sidebar-footer"><span className="security-status"><i />Dados protegidos</span><button type="button" className="logout-button" disabled={busy === 'logout'} onClick={() => void logout()}><Icon name="logout" />{busy === 'logout' ? 'Saindo…' : 'Sair'}</button></div>
    </aside>
    <main className="content" aria-busy={Boolean(busy)}>
      <header className="mobile-header"><div className="logo"><span>FM</span><strong>Finance Manager</strong></div><button className="icon-button" aria-label="Sair da conta" onClick={() => void logout()}><Icon name="logout" /></button></header>
      <NoticeView notice={notice} />
      {view === 'dashboard' && <DashboardView dashboard={dashboard} categories={categories} cards={cards} items={items} forecast={periodForecast} period={period} busy={busy} onChangePeriod={changePeriod} onNewTransaction={() => selectView('transactions')} />}
      {(view === 'transactions' || keepTransactionDraft) && <div hidden={view !== 'transactions'}>
        <TransactionsView categories={categories} cards={cards} items={allItems} forecast={periodForecast} period={period}
          onChangePeriod={changePeriod} onNewRecurrence={() => selectView('recurring')}
          onNewCard={() => { selectView('cards'); setKeepTransactionDraft(true); }}
          confirmDeletion={setDeletion} busy={busy} notice={notice} action={action}
          reloadFinancial={loadFinancial} reloadCategories={loadReferenceData} />
      </div>}
      {view === 'reports' && <ReportsView dashboard={dashboard} categories={categories} cards={cards} invoices={invoices} goals={goals} recurring={recurring} items={items} forecast={periodForecast} period={period} busy={busy} onChangePeriod={changePeriod} />}
      {view === 'goals' && <GoalsView goals={goals} busy={busy} action={action} reload={loadReferenceData} />}
      {view === 'recurring' && <RecurringView recurring={recurring} categories={categories} confirmDeletion={setDeletion} busy={busy} action={action} reload={loadEverything} />}
      {view === 'cards' && <CardsView cards={cards} invoices={invoices} invoice={invoice} setInvoice={setInvoice} busy={busy} action={action} reload={loadEverything} />}
      {deletion && <ConfirmDeletion confirmation={deletion} onClose={() => setDeletion(null)} />}
    </main>
    {moreOpen && <><button type="button" className="mobile-menu-backdrop" aria-label="Fechar menu" onClick={() => setMoreOpen(false)} /><div id="mobile-more-menu" className="mobile-more-menu open"><strong>Mais recursos</strong>{mobileSecondary.map(item => <button type="button" key={item.id} onClick={() => selectView(item.id)}><Icon name={item.icon} /><span>{item.label}</span><b aria-hidden="true">›</b></button>)}</div></>}
    <nav className="mobile-nav" aria-label="Navegação principal móvel">{mobilePrimary.map(item => <button type="button" key={item.id} aria-current={view === item.id ? 'page' : undefined} className={view === item.id ? 'active' : ''} onClick={() => selectView(item.id)}><Icon name={item.icon} /><span>{item.shortLabel}</span></button>)}<button type="button" aria-expanded={moreOpen} aria-controls="mobile-more-menu" className={moreOpen || mobileSecondary.some(item => item.id === view) ? 'active' : ''} onClick={() => setMoreOpen(current => !current)}><Icon name="more" /><span>Mais</span></button></nav>
  </div>;
}

function DashboardView({ dashboard, categories, cards, items, forecast, period, busy, onChangePeriod, onNewTransaction }: { dashboard: Dashboard | null; categories: Category[]; cards: CreditCard[]; items: Transaction[]; forecast: ReactNode; period: { from: string; to: string }; busy: string | null; onChangePeriod: (direction: number) => Promise<void>; onNewTransaction: () => void }) {
  const [openPalette, setOpenPalette] = useState<'cashflow' | 'category' | 'payment' | null>(null);
  const [palette, setPalette] = useState<DashboardPalette>(() => {
    try {
      const saved = JSON.parse(localStorage.getItem(dashboardPaletteStorageKey) ?? 'null') as DashboardPalette | null;
      const keys: (keyof DashboardPalette)[] = ['balance', 'income', 'expense', 'card', 'other'];
      if (saved && keys.every(key => /^#[0-9a-f]{6}$/i.test(saved[key]))) {
        return saved.balance.toLowerCase() === '#1d4ed8' ? { ...saved, balance: defaultDashboardPalette.balance } : saved;
      }
    } catch { /* Usa a paleta padrão quando a preferência local está inválida. */ }
    return { ...defaultDashboardPalette };
  });
  const [categoryColors, setCategoryColors] = useState<Record<string, string>>(() => {
    try {
      const saved = JSON.parse(localStorage.getItem(categoryPaletteStorageKey) ?? '{}') as Record<string, string>;
      return Object.fromEntries(Object.entries(saved).filter(([, color]) => /^#[0-9a-f]{6}$/i.test(color)));
    } catch { return {}; }
  });
  useEffect(() => { localStorage.setItem(dashboardPaletteStorageKey, JSON.stringify(palette)); }, [palette]);
  useEffect(() => { localStorage.setItem(categoryPaletteStorageKey, JSON.stringify(categoryColors)); }, [categoryColors]);
  const updatePalette = (key: keyof DashboardPalette, color: string) => setPalette(current => ({ ...current, [key]: color }));
  const distribution = useMemo(() => categories.filter(category => category.type === 2).map((category, index) => ({ id: category.id, label: categoryLabel(category), color: categoryColors[category.id] ?? category.color ?? chartColors[index % chartColors.length], value: items.filter(item => item.type === 2 && item.status === 2 && item.categoryId === category.id).reduce((sum, item) => sum + item.amount, 0) })).filter(entry => entry.value > 0).sort((a, b) => b.value - a.value), [categories, items, categoryColors]);
  const total = distribution.reduce((sum, entry) => sum + entry.value, 0), visible = distribution.length > 5 ? [...distribution.slice(0, 5), { id: '__other__', label: 'Outros', color: categoryColors.__other__ ?? '#94a3b8', value: distribution.slice(5).reduce((sum, entry) => sum + entry.value, 0) }] : distribution;
  let offset = 0;
  const gradient = visible.length ? `conic-gradient(${visible.map(entry => { const start = offset; offset += entry.value / total * 100; return `${entry.color} ${start}% ${offset}%`; }).join(',')})` : '#e7eeee';
  const confirmedExpense = dashboard?.confirmedExpense ?? 0;
  const cardExpense = Math.min(dashboard?.confirmedCardExpense ?? 0, confirmedExpense);
  const otherExpense = Math.max(confirmedExpense - cardExpense, 0);
  const cardShare = confirmedExpense > 0 ? cardExpense / confirmedExpense * 100 : 0;
  const maximum = Math.max(dashboard?.confirmedIncome ?? 0, confirmedExpense, 1);
  const expenseGradient = cardExpense > 0 ? `linear-gradient(to top, ${palette.card} 0% ${cardShare}%, ${palette.other} ${cardShare}% 100%)` : palette.other;
  const usedCardColors = new Set<string>();
  const cardBreakdown = cards.map((card, index) => {
    const registeredColor = card.color?.toLowerCase();
    const fallbackColor = chartColors.find(color => !usedCardColors.has(color.toLowerCase())) ?? chartColors[index % chartColors.length];
    const color = registeredColor && !usedCardColors.has(registeredColor) ? card.color : fallbackColor;
    usedCardColors.add(color.toLowerCase());
    return {
      id: card.id,
      label: card.name,
      color,
      value: items.filter(item => item.type === 2 && item.status === 2 && item.creditCardId === card.id).reduce((sum, item) => sum + item.amount, 0)
    };
  }).filter(entry => entry.value > 0);
  const identifiedCardExpense = cardBreakdown.reduce((sum, entry) => sum + entry.value, 0);
  const unidentifiedCardExpense = Math.max(cardExpense - identifiedCardExpense, 0);
  const paymentSegments = [
    ...cardBreakdown,
    ...(unidentifiedCardExpense > 0 ? [{ id: 'unidentified-card', label: 'Cartão não identificado', color: palette.card, value: unidentifiedCardExpense }] : []),
    ...(otherExpense > 0 ? [{ id: 'other-payments', label: 'Outros pagamentos', color: palette.other, value: otherExpense }] : [])
  ];
  let paymentOffset = 0;
  const paymentGradient = confirmedExpense > 0 ? `conic-gradient(${paymentSegments.map(entry => { const start = paymentOffset; paymentOffset += entry.value / confirmedExpense * 100; return `${entry.color} ${start}% ${paymentOffset}%`; }).join(',')})` : '#e7eeee';
  return <>
    <div className="page-title"><div><span className="eyebrow">PAINEL FINANCEIRO</span><h1>Visão geral</h1><p className="muted">Seu mês financeiro, sem complicação.</p></div><div className="dashboard-title-actions"><div className="period-control"><button aria-label="Mês anterior" disabled={busy === 'period'} onClick={() => void onChangePeriod(-1)}>‹</button><strong>{formatMonth(period.from)}</strong><button aria-label="Próximo mês" disabled={busy === 'period'} onClick={() => void onChangePeriod(1)}>›</button></div><button type="button" className="primary quick-action" onClick={onNewTransaction}><Icon name="plus" />Novo lançamento</button></div></div>
    <section className="summary" aria-label="Resumo do período"><article className="balance" style={{ background: `linear-gradient(135deg, ${palette.balance}, ${palette.balance}cc)` }}><span>Saldo do período</span><strong>{dashboard ? formatMoney(dashboard.balance) : '—'}</strong><small>{formatDate(period.from)} a {formatDate(period.to)}</small></article><article><span>Receitas confirmadas</span><strong style={{ color: palette.income }}>{dashboard ? formatMoney(dashboard.confirmedIncome) : '—'}</strong><small>Entradas realizadas</small></article><article><span>Despesas confirmadas</span><strong style={{ color: palette.expense }}>{dashboard ? formatMoney(confirmedExpense) : '—'}</strong><small>Saídas realizadas</small></article><article className="card-expense-summary" style={{ borderColor: `${palette.card}55`, background: `${palette.card}10` }}><span>Gastos no cartão</span><strong style={{ color: palette.card }}>{dashboard ? formatMoney(cardExpense) : '—'}</strong><small>{confirmedExpense > 0 ? `${Math.round(cardShare)}% das despesas` : 'Cartão à vista, crédito e faturas'}</small></article></section>
    {forecast}
    <section className="dashboard-grid">
      <article className="panel chart-card"><SectionHeader title="Receitas x despesas" description="Compare as entradas e saídas confirmadas." action={<button type="button" className="secondary compact palette-toggle" aria-expanded={openPalette === 'cashflow'} aria-controls="cashflow-palette" onClick={() => setOpenPalette(current => current === 'cashflow' ? null : 'cashflow')}>◉ Cores</button>} />{openPalette === 'cashflow' && <div id="cashflow-palette" className="chart-palette" aria-label="Cores do gráfico Receitas x despesas"><div><strong>Cores de “Receitas x despesas”</strong><small>Altera as barras e a legenda; cartão e outros também são compartilhados com o gráfico de formas de pagamento.</small></div><div className="palette-fields"><label><span>Receitas</span><input aria-label="Cor das receitas" type="color" value={palette.income} onInput={event => updatePalette('income', event.currentTarget.value)} /></label><label><span>No cartão</span><input aria-label="Cor das despesas no cartão" type="color" value={palette.card} onInput={event => updatePalette('card', event.currentTarget.value)} /></label><label><span>Outros</span><input aria-label="Cor das outras despesas" type="color" value={palette.other} onInput={event => updatePalette('other', event.currentTarget.value)} /></label></div></div>}<div className="column-chart" role="img" aria-label={`Receitas ${formatMoney(dashboard?.confirmedIncome ?? 0)}. Despesas ${formatMoney(confirmedExpense)}, sendo ${formatMoney(cardExpense)} no cartão.`}><div><i className="income-column" style={{ height: `${(dashboard?.confirmedIncome ?? 0) / maximum * 100}%`, background: palette.income }} /><strong>{formatMoney(dashboard?.confirmedIncome ?? 0)}</strong><span>Receitas</span></div><div><i className="expense-column" style={{ height: `${confirmedExpense / maximum * 100}%`, background: expenseGradient }} /><strong>{formatMoney(confirmedExpense)}</strong><span>Despesas</span></div></div><div className="chart-legend"><span><i style={{ background: palette.card }} />No cartão: {formatMoney(cardExpense)}</span><span><i style={{ background: palette.other }} />Outros: {formatMoney(otherExpense)}</span></div></article>
      <article className="panel chart-card"><SectionHeader title="Gastos por categoria" description="Distribuição das despesas confirmadas." action={visible.length > 0 ? <button type="button" className="secondary compact palette-toggle" aria-expanded={openPalette === 'category'} aria-controls="category-palette" onClick={() => setOpenPalette(current => current === 'category' ? null : 'category')}>◉ Cores</button> : undefined} />{openPalette === 'category' && visible.length > 0 && <div id="category-palette" className="chart-palette category-palette" aria-label="Cores do gráfico Gastos por categoria"><div><strong>Cores de “Gastos por categoria”</strong><small>Escolha uma cor para cada categoria exibida no gráfico.</small></div><div className="palette-fields">{visible.map(entry => <label key={entry.id}><span>{entry.label}</span><input aria-label={`Cor de ${entry.label}`} type="color" value={entry.color} onInput={event => { const color = event.currentTarget.value; setCategoryColors(current => ({ ...current, [entry.id]: color })); }} /></label>)}</div><button type="button" className="secondary compact" onClick={() => setCategoryColors({})}>Restaurar cores</button></div>}{visible.length === 0 ? <Empty text="Confirme despesas para ver a distribuição." /> : <div className="pie-layout"><div className="pie-chart" style={{ background: gradient }} role="img" aria-label={visible.map(entry => `${entry.label}: ${Math.round(entry.value / total * 100)}%`).join('. ')}><span>{formatMoney(total)}<small>em gastos</small></span></div><div className="pie-legend">{visible.map(entry => <div key={entry.id}><i style={{ background: entry.color }} /><span>{entry.label}</span><strong>{Math.round(entry.value / total * 100)}%</strong></div>)}</div></div>}</article>
      <article className="panel chart-card payment-chart-card"><SectionHeader title="Gastos por forma de pagamento" description="Cada cartão aparece separadamente, com sua própria cor." action={<button type="button" className="secondary compact palette-toggle" aria-expanded={openPalette === 'payment'} aria-controls="payment-palette" onClick={() => setOpenPalette(current => current === 'payment' ? null : 'payment')}>◉ Cores</button>} />{openPalette === 'payment' && <div id="payment-palette" className="chart-palette" aria-label="Cores do gráfico Gastos por forma de pagamento"><div><strong>Cores de “Gastos por forma de pagamento”</strong><small>Cada cartão usa a cor do cadastro; quando há cores repetidas, o gráfico aplica uma cor de contraste. Aqui você altera “Outros pagamentos”.</small></div><div className="palette-fields"><label><span>Outros pagamentos</span><input aria-label="Cor dos outros pagamentos" type="color" value={palette.other} onInput={event => updatePalette('other', event.currentTarget.value)} /></label></div></div>}{confirmedExpense === 0 ? <Empty text="Confirme despesas para ver as formas de pagamento." /> : <div className="pie-layout payment-breakdown"><div className="pie-chart" style={{ background: paymentGradient }} role="img" aria-label={paymentSegments.map(entry => `${entry.label}: ${formatMoney(entry.value)}, ${Math.round(entry.value / confirmedExpense * 100)}%`).join('. ')}><span>{Math.round(cardShare)}%<small>nos cartões</small></span></div><div className="payment-legend">{paymentSegments.map(entry => <div key={entry.id}><i style={{ background: entry.color }} /><span><strong>{entry.label}</strong><small>{entry.id === 'other-payments' ? 'Pix e dinheiro' : `${Math.round(entry.value / confirmedExpense * 100)}% das despesas`}</small></span><strong>{formatMoney(entry.value)}</strong></div>)}</div></div>}</article>
    </section>
    <RecentTransactions items={items.slice(0, 5)} categories={categories} cards={cards} />
  </>;
}

function ReportsView({ dashboard, categories, cards, invoices, goals, recurring, items, forecast, period, busy, onChangePeriod }: { dashboard: Dashboard | null; categories: Category[]; cards: CreditCard[]; invoices: Invoice[]; goals: FinancialGoal[]; recurring: RecurringTransaction[]; items: Transaction[]; forecast: ReactNode; period: { from: string; to: string }; busy: string | null; onChangePeriod: (direction: number) => Promise<void> }) {
  const [exportFileName, setExportFileName] = useState(`relatorio-financeiro-${period.from.slice(0, 7)}`);
  const safeFileName = () => exportFileName.trim().replace(/[<>:"/\\|?*\u0000-\u001f]/g, '-').replace(/[. ]+$/g, '').slice(0, 120) || `relatorio-financeiro-${period.from.slice(0, 7)}`;
  const confirmedExpenses = items.filter(item => item.type === 2 && item.status === 2);
  const pending = items.filter(item => item.status === 1);
  const categoryRows = categories.filter(category => category.type === 2).map(category => ({ id: category.id, label: categoryLabel(category), color: category.color ?? '#64748b', value: confirmedExpenses.filter(item => item.categoryId === category.id).reduce((sum, item) => sum + item.amount, 0) })).filter(row => row.value > 0).sort((a, b) => b.value - a.value);
  const cardRows = cards.map(card => ({ id: card.id, label: card.name, color: card.color ?? '#0f766e', value: confirmedExpenses.filter(item => item.creditCardId === card.id).reduce((sum, item) => sum + item.amount, 0) })).filter(row => row.value > 0).sort((a, b) => b.value - a.value);
  const income = dashboard?.confirmedIncome ?? 0;
  const expense = dashboard?.confirmedExpense ?? 0;
  const balance = dashboard?.balance ?? 0;
  const margin = income > 0 ? balance / income * 100 : 0;
  const pendingIncome = pending.filter(item => item.type === 1).reduce((sum, item) => sum + item.amount, 0);
  const pendingExpense = pending.filter(item => item.type === 2).reduce((sum, item) => sum + item.amount, 0);
  const transactionRows = items.map(item => [item.occurredOn, item.type === 1 ? 'Receita' : 'Despesa', item.description ?? '', categories.find(category => category.id === item.categoryId)?.name ?? '', item.type === 2 ? paymentMethodName[item.paymentMethod ?? 0] ?? '' : '', cards.find(card => card.id === item.creditCardId)?.name ?? '', item.status === 1 ? 'Pendente' : item.status === 2 ? 'Confirmado' : 'Cancelado', item.amount]);
  const exportCsv = () => {
    const escape = (value: string | number | undefined) => `"${String(value ?? '').replaceAll('"', '""')}"`;
    const header = ['Data', 'Tipo', 'Descrição', 'Categoria', 'Forma de pagamento', 'Cartão', 'Status', 'Valor'];
    const csv = `\uFEFF${[header, ...transactionRows].map(row => row.map(value => escape(value)).join(';')).join('\r\n')}`;
    const url = URL.createObjectURL(new Blob([csv], { type: 'text/csv;charset=utf-8' }));
    const link = document.createElement('a'); link.href = url; link.download = `${safeFileName()}.csv`; link.click(); URL.revokeObjectURL(url);
  };
  const exportExcel = () => {
    const excelDate = (isoDate: string) => Math.floor(Date.parse(`${isoDate}T00:00:00Z`) / 86400000) + 25569;
    const periodInvoices = invoices.filter(invoice => invoice.currencyCode === 'BRL' && invoice.status !== 4
      && invoice.billingPeriod.slice(0, 7) >= period.from.slice(0, 7)
      && invoice.billingPeriod.slice(0, 7) <= period.to.slice(0, 7));
    const dailyRows: (string | number)[][] = [];
    const dailyChartData: { label: string; income: number; expense: number }[] = [];
    let accumulated = 0;
    for (let cursor = new Date(`${period.from}T00:00:00Z`), end = new Date(`${period.to}T00:00:00Z`); cursor <= end; cursor.setUTCDate(cursor.getUTCDate() + 1)) {
      const isoDate = cursor.toISOString().slice(0, 10);
      const dayIncome = items.filter(item => item.occurredOn === isoDate && item.type === 1 && item.status === 2).reduce((sum, item) => sum + item.amount, 0);
      const dayExpense = items.filter(item => item.occurredOn === isoDate && item.type === 2 && item.status === 2 && item.paymentMethod !== 4).reduce((sum, item) => sum + item.amount, 0)
        + periodInvoices.filter(invoice => invoice.billingPeriod === isoDate).reduce((sum, invoice) => sum + invoice.totalAmount, 0);
      accumulated += dayIncome - dayExpense;
      dailyRows.push([excelDate(isoDate), dayIncome, dayExpense, dayIncome - dayExpense, accumulated]);
      dailyChartData.push({ label: `${isoDate.slice(8, 10)}/${isoDate.slice(5, 7)}`, income: dayIncome, expense: dayExpense });
    }
    const analyticalTransactions = items.map(item => [item.id, excelDate(item.occurredOn), Number(item.occurredOn.slice(0, 4)), Number(item.occurredOn.slice(5, 7)), item.type === 1 ? 'Receita' : 'Despesa', item.description ?? '', categories.find(category => category.id === item.categoryId)?.name ?? '', item.type === 2 ? paymentMethodName[item.paymentMethod ?? 0] ?? '' : '', cards.find(card => card.id === item.creditCardId)?.name ?? '', item.status === 1 ? 'Pendente' : item.status === 2 ? 'Confirmado' : 'Cancelado', item.amount, item.type === 1 ? item.amount : -item.amount, item.installmentNumber ?? '', item.installmentCount ?? '', item.purchaseId ?? '']);
    const categoryAnalysis = categories.map(category => {
      const records = items.filter(item => item.categoryId === category.id && item.status === 2);
      const value = records.reduce((sum, item) => sum + item.amount, 0);
      const base = category.type === 1 ? income : expense;
      return [category.name, category.type === 1 ? 'Receita' : 'Despesa', value, base > 0 ? value / base : 0, records.length, records.length > 0 ? value / records.length : 0];
    });
    const cardAnalysis = cards.map(card => {
      const cardExpenses = confirmedExpenses.filter(item => item.creditCardId === card.id);
      const cardInvoices = invoices.filter(invoice => invoice.creditCardId === card.id);
      return [card.name, card.creditLimit, card.usedLimit, card.availableLimit, cardExpenses.reduce((sum, item) => sum + item.amount, 0), cardInvoices.reduce((sum, invoice) => sum + invoice.totalAmount, 0), cardInvoices.filter(invoice => invoice.status === 1).length, cardInvoices.filter(invoice => invoice.status === 2).length, cardInvoices.filter(invoice => invoice.status === 3).length];
    });
    const lastTransactionRow = Math.max(2, analyticalTransactions.length + 1);
    const incomeFormula = `ROUND(SUMIFS('Lançamentos'!$K$2:$K$${lastTransactionRow},'Lançamentos'!$E$2:$E$${lastTransactionRow},"Receita",'Lançamentos'!$J$2:$J$${lastTransactionRow},"Confirmado"),2)`;
    const expenseFormula = `ROUND(SUM('Fluxo Diário'!C2:C${dailyRows.length + 1}),2)`;
    const balanceFormula = 'ROUND(B6-B7,2)';
    downloadWorkbook(`${safeFileName()}.xlsx`, [
      { name: 'Dashboard', rows: [], dashboard: { title: 'Relatório Financeiro', subtitle: `Período de ${formatDate(period.from)} a ${formatDate(period.to)} • Valores em BRL`, income: { formula: incomeFormula, value: income }, expense: { formula: expenseFormula, value: expense }, balance: { formula: balanceFormula, value: balance }, margin: { formula: 'IF(B6=0,0,B8/B6)', value: margin / 100 }, largestCategory: categoryRows[0]?.label ?? 'Sem despesas', mostUsedCard: cardRows[0]?.label ?? 'Sem gastos em cartões', openInvoices: invoices.filter(invoice => invoice.status === 1).length, activeGoals: goals.filter(goal => goal.status === 1).length, daily: dailyChartData, categories: categoryRows.map(row => ({ label: row.label, value: row.value })) } },
      { name: 'Fluxo Diário', rows: [['Data', 'Receitas', 'Despesas', 'Resultado diário', 'Saldo acumulado'], ...dailyRows], currencyColumns: [1, 2, 3, 4], dateColumns: [0], columnWidths: [14, 16, 16, 18, 18], freezeHeader: true, autoFilter: true },
      { name: 'Lançamentos', rows: [['ID', 'Data', 'Ano', 'Mês', 'Tipo', 'Descrição', 'Categoria', 'Forma de pagamento', 'Cartão', 'Status', 'Valor', 'Valor com sinal', 'Parcela', 'Total parcelas', 'ID da compra'], ...analyticalTransactions], currencyColumns: [10, 11], dateColumns: [1], columnWidths: [38, 14, 10, 8, 12, 30, 20, 22, 20, 14, 16, 18, 10, 14, 38], freezeHeader: true, autoFilter: true },
      { name: 'Categorias', rows: [['Categoria', 'Tipo', 'Total confirmado', 'Participação', 'Lançamentos', 'Ticket médio'], ...categoryAnalysis], currencyColumns: [2, 5], percentColumns: [3], columnWidths: [24, 12, 18, 14, 14, 16], freezeHeader: true, autoFilter: true },
      { name: 'Cartões', rows: [['Cartão', 'Limite', 'Limite usado', 'Limite disponível', 'Gasto confirmado no período', 'Total em faturas', 'Faturas abertas', 'Faturas fechadas', 'Faturas pagas'], ...cardAnalysis], currencyColumns: [1, 2, 3, 4, 5], columnWidths: [22, 16, 16, 18, 24, 18, 16, 17, 15], freezeHeader: true, autoFilter: true },
      { name: 'Faturas', rows: [['Cartão', 'Competência', 'Vencimento', 'Status', 'Valor'], ...invoices.map(invoice => [cards.find(card => card.id === invoice.creditCardId)?.name ?? 'Cartão arquivado', excelDate(invoice.billingPeriod), excelDate(invoice.dueOn), invoiceStatus[invoice.status], invoice.totalAmount])], currencyColumns: [4], dateColumns: [1, 2], columnWidths: [22, 14, 14, 14, 16], freezeHeader: true, autoFilter: true },
      { name: 'Metas', rows: [['Meta', 'Valor desejado', 'Data-alvo', 'Status'], ...goals.map(goal => [goal.name, goal.targetAmount, excelDate(goal.targetDate), goal.status === 1 ? 'Ativa' : goal.status === 2 ? 'Atingida' : 'Cancelada'])], currencyColumns: [1], dateColumns: [2], columnWidths: [30, 18, 14, 14], freezeHeader: true, autoFilter: true },
      { name: 'Recorrências', rows: [['Categoria', 'Tipo', 'Descrição', 'Valor', 'Frequência', 'Próxima ocorrência', 'Término', 'Ativa'], ...recurring.map(item => [categories.find(category => category.id === item.categoryId)?.name ?? '', item.type === 1 ? 'Receita' : 'Despesa', item.description ?? '', item.amount, frequencyName[item.frequency], excelDate(item.nextOccurrenceOn), item.endsOn ? excelDate(item.endsOn) : '', item.isActive ? 'Sim' : 'Não'])], currencyColumns: [3], dateColumns: [5, 6], columnWidths: [22, 12, 30, 16, 14, 18, 14, 10], freezeHeader: true, autoFilter: true },
      { name: 'Checks', rows: [['Verificação', 'Calculado', 'Esperado', 'Diferença', 'Tolerância', 'Status'], ['Receitas confirmadas', { formula: "'Dashboard'!B6", value: income }, income, { formula: 'ROUND(B2-C2,2)', value: 0 }, 0.01, { formula: 'IF(ABS(D2)<=E2,"OK","REVISAR")', value: 'OK' }], ['Despesas confirmadas', { formula: "'Dashboard'!B7", value: expense }, expense, { formula: 'ROUND(B3-C3,2)', value: 0 }, 0.01, { formula: 'IF(ABS(D3)<=E3,"OK","REVISAR")', value: 'OK' }], ['Resultado do período', { formula: "'Dashboard'!B8", value: balance }, balance, { formula: 'ROUND(B4-C4,2)', value: 0 }, 0.01, { formula: 'IF(ABS(D4)<=E4,"OK","REVISAR")', value: 'OK' }], ['Total de lançamentos', items.length, items.length, { formula: 'B5-C5', value: 0 }, 0, { formula: 'IF(ABS(D5)<=E5,"OK","REVISAR")', value: 'OK' }]], currencyColumns: [1, 2, 3, 4], columnWidths: [28, 18, 18, 16, 14, 14], freezeHeader: true, statusColumn: 5 }
    ]);
  };
  const exportPdf = () => {
    if (import.meta.env.MODE === 'desktop') {
      const desktop = window as Window & { chrome?: { webview?: { postMessage: (message: string) => void } } };
      desktop.chrome?.webview?.postMessage('export-pdf');
      return;
    }
    const previousTitle = document.title;
    document.title = safeFileName();
    window.addEventListener('afterprint', () => { document.title = previousTitle; }, { once: true });
    window.print();
  };
  const ReportRows = ({ rows, total }: { rows: { id: string; label: string; color: string; value: number }[]; total: number }) => rows.length === 0 ? <Empty text="Nenhum valor confirmado neste período." /> : <div className="report-ranking">{rows.map(row => <div key={row.id}><span><i style={{ background: row.color }} /><strong>{row.label}</strong></span><span className="report-value"><strong>{formatMoney(row.value)}</strong><small>{total > 0 ? `${Math.round(row.value / total * 100)}%` : '0%'}</small></span><div className="report-progress"><i style={{ width: `${total > 0 ? row.value / total * 100 : 0}%`, background: row.color }} /></div></div>)}</div>;
  return <>
    <div className="page-title report-title"><div><span className="eyebrow">ANÁLISE FINANCEIRA</span><h1>Relatórios</h1><p className="muted">Entenda o resultado do período e exporte os lançamentos.</p></div><div className="report-controls"><label className="export-file-name">Nome do arquivo<input value={exportFileName} maxLength={120} onChange={event => setExportFileName(event.currentTarget.value)} /></label><div className="period-control"><button aria-label="Mês anterior" disabled={busy === 'period'} onClick={() => void onChangePeriod(-1)}>‹</button><strong>{formatMonth(period.from)}</strong><button aria-label="Próximo mês" disabled={busy === 'period'} onClick={() => void onChangePeriod(1)}>›</button></div><div className="report-export-actions"><button type="button" className="secondary" onClick={exportPdf}>Exportar PDF</button><button type="button" className="secondary" onClick={exportExcel}>Exportar Excel</button><button type="button" className="secondary" onClick={exportCsv} disabled={items.length === 0}>CSV</button></div></div></div>
    <section className="summary report-summary" aria-label="Indicadores do relatório"><article className="balance"><span>Resultado do período</span><strong>{formatMoney(balance)}</strong><small>{margin.toLocaleString('pt-BR', { maximumFractionDigits: 1 })}% das receitas</small></article><article><span>Receitas confirmadas</span><strong className="income">{formatMoney(income)}</strong><small>{items.filter(item => item.type === 1 && item.status === 2).length} lançamento(s)</small></article><article><span>Despesas confirmadas</span><strong className="expense">{formatMoney(expense)}</strong><small>{confirmedExpenses.length} lançamento(s)</small></article><article><span>Movimentações pendentes</span><strong>{pending.length}</strong><small>+{formatMoney(pendingIncome)} · -{formatMoney(pendingExpense)}</small></article></section>
    {forecast}
    <section className="report-grid"><article className="panel"><SectionHeader title="Despesas por categoria" description="Participação sobre as despesas confirmadas." /><ReportRows rows={categoryRows} total={expense} /></article><article className="panel"><SectionHeader title="Gastos por cartão" description="Valores confirmados atribuídos a cada cartão." /><ReportRows rows={cardRows} total={expense} /></article><article className="panel report-detail"><SectionHeader title="Resumo operacional" description={`Período de ${formatDate(period.from)} a ${formatDate(period.to)}.`} /><div className="report-facts"><div><span>Maior categoria de despesa</span><strong>{categoryRows[0]?.label ?? 'Sem despesas'}</strong><small>{formatMoney(categoryRows[0]?.value ?? 0)}</small></div><div><span>Cartão mais utilizado</span><strong>{cardRows[0]?.label ?? 'Sem gastos em cartões'}</strong><small>{formatMoney(cardRows[0]?.value ?? 0)}</small></div><div><span>Participação dos cartões</span><strong>{expense > 0 ? `${Math.round((dashboard?.confirmedCardExpense ?? 0) / expense * 100)}%` : '0%'}</strong><small>{formatMoney(dashboard?.confirmedCardExpense ?? 0)}</small></div><div><span>Saldo médio por dia</span><strong>{formatMoney(balance / Math.max(1, new Date(`${period.to}T12:00:00`).getDate()))}</strong><small>Resultado distribuído no período</small></div></div></article></section>
  </>;
}

function TransactionsView({ categories, cards, items, forecast, period, onChangePeriod, onNewRecurrence, onNewCard, confirmDeletion, busy, notice, action, reloadFinancial, reloadCategories }: {
  categories: Category[]; cards: CreditCard[]; items: Transaction[]; forecast: ReactNode;
  period: { from: string; to: string }; onChangePeriod: (direction: number) => Promise<void>;
  onNewRecurrence: () => void; onNewCard: () => void; confirmDeletion: (confirmation: DeleteConfirmation) => void;
  busy: string | null; notice: Notice;
  action: (key: string, operation: () => Promise<void>, success: string) => Promise<void>;
  reloadFinancial: () => Promise<void>; reloadCategories: () => Promise<void>;
}) {
  const [kind, setKind] = useState<TransactionKind>(2);
  const [paymentMethod, setPaymentMethod] = useState<1 | 2 | 3 | 4>(1);
  const categoryDialog = useRef<HTMLDialogElement>(null);
  const [categoryDialogOpen, setCategoryDialogOpen] = useState(false);
  const [colorChoice, setColorChoice] = useState(pastelCategoryColors[0].value);
  const options = categories.filter(category => category.type === kind);
  const submitTransaction = (event: FormEvent<HTMLFormElement>) => { event.preventDefault(); const form = event.currentTarget; const data = new FormData(form); const amount = parseMoney(String(data.get('amount'))); const installmentCount = kind === 2 && paymentMethod === 4 ? Number(data.get('installmentCount')) : 1; void action('transaction', async () => { if (!Number.isFinite(amount) || amount <= 0 || !Number.isInteger(installmentCount) || installmentCount < 1 || installmentCount > 120) throw new Error(); const payload = { categoryId: data.get('categoryId'), amount, currencyCode: 'BRL', occurredOn: data.get('date'), description: data.get('description') || null, ...(kind === 2 ? { paymentMethod, creditCardId: paymentMethod >= 3 ? data.get('creditCardId') : null, installmentCount } : {}) }; await request(`/api/${kind === 1 ? 'incomes' : 'expenses'}`, { method: 'POST', body: JSON.stringify(payload) }); form.reset(); setPaymentMethod(1); await Promise.all([reloadFinancial(), reloadCategories()]); }, kind === 2 && paymentMethod === 4 ? installmentCount > 1 ? `Compra dividida em ${installmentCount} parcelas e adicionada automaticamente às faturas.` : 'Compra adicionada automaticamente à fatura do cartão.' : 'Lançamento adicionado ao saldo do período.'); };
  const submitCategory = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const form = event.currentTarget;
    const data = new FormData(form);
    const color = colorChoice === 'custom' ? data.get('customColor') : colorChoice;
    void action('category', async () => {
      await request('/api/categories', { method: 'POST', body: JSON.stringify({
        name: data.get('name'), type: Number(data.get('type')), color, icon: data.get('icon') || null,
      }) });
      form.reset();
      setColorChoice(pastelCategoryColors[0].value);
      await reloadCategories();
    }, 'Categoria criada.');
  };
  const deleteTransaction = (item: Transaction) => confirmDeletion({
    title: 'Excluir lançamento?',
    description: `O lançamento de ${formatMoney(item.amount, item.currencyCode)} em ${formatDate(item.occurredOn)} será removido.`,
    remove: () => void action(`delete-${item.id}`, async () => {
      await request(`/api/${item.type === 1 ? 'incomes' : 'expenses'}/${item.id}`, { method: 'DELETE' });
      await Promise.all([reloadFinancial(), reloadCategories()]);
    }, 'Lançamento excluído.'),
  });
  const renderTransaction = (item: Transaction) => (<TransactionRow key={item.id} item={item} category={categories.find(category => category.id === item.categoryId)} card={cards.find(card => card.id === item.creditCardId)} actions={<>
        <span className={`status status-${item.status}`}>{item.status === 1 ? 'Pendente' : item.status === 2 ? 'Confirmado' : 'Cancelado'}</span>
        <button type="button" className="danger-link" disabled={busy === `delete-${item.id}`} onClick={() => deleteTransaction(item)}>Excluir</button>
      </>} />);
  return <><PageTitle eyebrow="MOVIMENTAÇÕES" title="Lançamentos" description="Registre e acompanhe entradas e saídas." /><section className="launch-form"><article className="panel"><SectionHeader title="Novo lançamento" action={<div className="launch-heading-actions">
      <button type="button" className="secondary" onClick={onNewRecurrence}>Criar recorrência</button>
      <button type="button" className="secondary" aria-haspopup="dialog" onClick={() => { categoryDialog.current?.showModal(); setCategoryDialogOpen(true); }}>Gerenciar categorias</button>
    </div>} /><div className="segmented"><button type="button" aria-pressed={kind === 2} className={kind === 2 ? 'active expense-active' : ''} onClick={() => setKind(2)}>Despesa</button><button type="button" aria-pressed={kind === 1} className={kind === 1 ? 'active income-active' : ''} onClick={() => setKind(1)}>Receita</button></div><form onSubmit={submitTransaction}><label>Categoria<select name="categoryId" required defaultValue=""><option value="" disabled>Selecione</option>{options.map(category => <option key={category.id} value={category.id}>{categoryLabel(category)}</option>)}</select></label><div className="form-row"><label>{paymentMethod === 4 && kind === 2 ? 'Valor total da compra' : 'Valor em reais'}<input name="amount" inputMode="decimal" placeholder="0,00" required /></label><label>Data<input name="date" type="date" defaultValue={localIsoDate()} required /></label></div>{kind === 2 && <><label>Forma de pagamento<select name="paymentMethod" value={paymentMethod} onChange={event => setPaymentMethod(Number(event.target.value) as 1 | 2 | 3 | 4)}><option value="1">Pix</option><option value="2">Dinheiro</option><option value="3">Cartão à vista</option><option value="4">Cartão de crédito</option></select></label>{paymentMethod >= 3 && <div className="transaction-card-picker">
        <label>Cartão utilizado
          <select name="creditCardId" required defaultValue="">
            <option value="" disabled>Selecione um cartão</option>
            {cards.map(card => <option key={card.id} value={card.id}>{card.name} · disponível {formatMoney(card.availableLimit)}</option>)}
          </select>
        </label>
        <button type="button" className="secondary" onClick={onNewCard}>Criar cartão</button>
      </div>}
      {paymentMethod === 4 && <label>Quantidade de parcelas<select name="installmentCount" required defaultValue="1" aria-describedby="installment-help">{Array.from({ length: 24 }, (_, index) => index + 1).map(count => <option key={count} value={count}>{count === 1 ? '1 parcela (à vista no crédito)' : `${count} parcelas`}</option>)}</select><small id="installment-help" className="field-help field-help-spaced">O valor total compromete o limite agora; uma parcela será lançada a cada mês.</small></label>}</>}<label>Descrição<input name="description" maxLength={160} placeholder="Ex.: supermercado" /></label><button className="primary" disabled={busy === 'transaction' || (kind === 2 && paymentMethod >= 3 && cards.length === 0)}>{busy === 'transaction' ? 'Salvando…' : 'Adicionar lançamento'}</button></form></article><dialog ref={categoryDialog} className="category-dialog" onClose={() => setCategoryDialogOpen(false)} aria-labelledby="category-dialog-title"><header className="category-dialog-header"><h2 id="category-dialog-title">Categorias</h2><button type="button" className="secondary" onClick={() => categoryDialog.current?.close()}>Fechar</button></header>{categoryDialogOpen && <NoticeView notice={notice} />}<form onSubmit={submitCategory}><label>Nome<input name="name" maxLength={80} placeholder="Ex.: Alimentação" required /></label><div className="form-row"><label>Tipo<select name="type"><option value="2">Despesa</option><option value="1">Receita</option></select></label><label>Ícone (opcional)<select name="icon" defaultValue=""><option value="">Sem ícone</option>{categoryIcons.map(icon => <option key={icon}>{icon}</option>)}</select></label></div><fieldset className="category-swatches">
        <legend>Cor da categoria</legend>
        <div className="category-swatch-grid">
          {pastelCategoryColors.map(({ label, value }) => (
            <label key={value} className="category-swatch">
              <input type="radio" name="color" value={value} checked={colorChoice === value} onChange={() => setColorChoice(value)} />
              <span aria-hidden="true" style={{ backgroundColor: value }} />
              {label}
            </label>
          ))}
        </div>
        <div className="custom-category-color">
          <label><input type="radio" name="color" value="custom" checked={colorChoice === 'custom'} onChange={() => setColorChoice('custom')} /> Cor personalizada</label>
          <input type="color" name="customColor" className="color-picker" aria-label="Escolher cor personalizada" defaultValue="#356f66" onChange={() => setColorChoice('custom')} />
        </div>
      </fieldset><button className="secondary" disabled={busy === 'category'}>Criar categoria</button></form><div className="chips">{categories.map(category => <span key={category.id} style={{ borderLeftColor: category.color ?? '#7a8b3a' }}>{categoryLabel(category)}<button type="button" aria-label={`Arquivar categoria ${category.name}`} onClick={() => { if (window.confirm(`Arquivar a categoria ${category.name}?`)) void action(`category-${category.id}`, async () => { await request(`/api/categories/${category.id}`, { method: 'DELETE' }); await reloadCategories(); }, 'Categoria arquivada.'); }}>×</button></span>)}</div></dialog></section>
    <section className="panel transactions">
      <SectionHeader title="Mês das previsões" action={<div className="period-control">
        <button type="button" aria-label="Mês anterior" disabled={Boolean(busy)} onClick={() => void onChangePeriod(-1)}>‹</button>
        <strong>{formatMonth(period.from)}</strong>
        <button type="button" aria-label="Mês seguinte" disabled={Boolean(busy)} onClick={() => void onChangePeriod(1)}>›</button>
      </div>} />
    </section>
    {forecast}
    <section className="panel transactions">
      <SectionHeader title="Todos os lançamentos" description={`${items.length} registro(s) encontrado(s).`} />
      {items.length === 0 ? <Empty text="Ainda não há lançamentos." /> : <div className="transaction-list">{items.map(renderTransaction)}</div>}
    </section>
  </>;
}

function GoalsView({ goals, busy, action, reload }: { goals: FinancialGoal[]; busy: string | null; action: (key: string, operation: () => Promise<void>, success: string) => Promise<void>; reload: () => Promise<void> }) {
  const submit = (event: FormEvent<HTMLFormElement>) => { event.preventDefault(); const form = event.currentTarget; const data = new FormData(form); const amount = parseMoney(String(data.get('amount'))); void action('goal', async () => { if (!Number.isFinite(amount) || amount <= 0) throw new Error(); await request('/api/financial-goals', { method: 'POST', body: JSON.stringify({ name: data.get('name'), targetAmount: amount, currencyCode: 'BRL', targetDate: data.get('date') }) }); form.reset(); await reload(); }, 'Meta criada.'); };
  return <><PageTitle eyebrow="PLANEJAMENTO" title="Metas financeiras" description="Defina objetivos com valor e prazo." /><section className="feature-grid"><article className="panel"><SectionHeader title="Nova meta" /><form onSubmit={submit}><label>Nome<input name="name" maxLength={100} placeholder="Ex.: Reserva de emergência" required /></label><label>Valor desejado<input name="amount" inputMode="decimal" placeholder="0,00" required /></label><label>Data-alvo<input name="date" type="date" min={localIsoDate()} required /></label><button className="primary" disabled={busy === 'goal'}>Criar meta</button></form></article><article className="panel span-two"><SectionHeader title="Suas metas" description="O backend atual permite criar e consultar metas." />{goals.length === 0 ? <Empty text="Você ainda não criou nenhuma meta." /> : <div className="card-list">{goals.map(goal => <article key={goal.id}><div className="round-icon">◎</div><div><strong>{goal.name}</strong><small>Até {formatDate(goal.targetDate)}</small></div><div className="right"><strong>{formatMoney(goal.targetAmount, goal.currencyCode)}</strong><span className={`status status-${goal.status}`}>{goal.status === 1 ? 'Ativa' : goal.status === 2 ? 'Atingida' : 'Cancelada'}</span></div></article>)}</div>}</article></section></>;
}

function RecurringView({ recurring, categories, confirmDeletion, busy, action, reload }: { recurring: RecurringTransaction[]; categories: Category[]; confirmDeletion: (confirmation: DeleteConfirmation) => void; busy: string | null; action: (key: string, operation: () => Promise<void>, success: string) => Promise<void>; reload: () => Promise<void> }) {
  const [kind, setKind] = useState<TransactionKind>(2);
  const submit = (event: FormEvent<HTMLFormElement>) => { event.preventDefault(); const form = event.currentTarget; const data = new FormData(form); const amount = parseMoney(String(data.get('amount'))); void action('recurring', async () => { if (!Number.isFinite(amount) || amount <= 0) throw new Error(); await request('/api/recurring-transactions', { method: 'POST', body: JSON.stringify({ categoryId: data.get('categoryId'), type: kind, amount, currencyCode: 'BRL', frequency: Number(data.get('frequency')), nextOccurrenceOn: data.get('nextDate'), endsOn: data.get('endsOn') || null, description: data.get('description') || null }) }); form.reset(); await reload(); }, 'Recorrência criada.'); };
  const deleteRecurrence = (item: RecurringTransaction) => confirmDeletion({
    title: 'Excluir recorrência?',
    description: 'As próximas ocorrências serão canceladas. Os lançamentos já registrados ficam no histórico.',
    remove: () => void action(`recurring-delete-${item.id}`, async () => {
      await request(`/api/recurring-transactions/${item.id}`, { method: 'DELETE' });
      await reload();
    }, 'Recorrência excluída.'),
  });
  return <><PageTitle eyebrow="AUTOMAÇÃO" title="Recorrências" description="Cadastre compromissos que se repetem." /><section className="feature-grid"><article className="panel"><SectionHeader title="Nova recorrência" /><div className="segmented"><button type="button" aria-pressed={kind === 2} className={kind === 2 ? 'active expense-active' : ''} onClick={() => setKind(2)}>Despesa</button><button type="button" aria-pressed={kind === 1} className={kind === 1 ? 'active income-active' : ''} onClick={() => setKind(1)}>Receita</button></div><form onSubmit={submit}><label>Categoria<select name="categoryId" required defaultValue=""><option value="" disabled>Selecione</option>{categories.filter(category => category.type === kind).map(category => <option key={category.id} value={category.id}>{categoryLabel(category)}</option>)}</select></label><div className="form-row"><label>Valor<input name="amount" inputMode="decimal" placeholder="0,00" required /></label><label>Frequência<select name="frequency"><option value="2">Mensal</option><option value="1">Semanal</option><option value="3">Anual</option></select></label></div><div className="form-row"><label>Próxima ocorrência<input name="nextDate" type="date" defaultValue={localIsoDate()} required /></label><label>Termina em (opcional)<input name="endsOn" type="date" /></label></div><label>Descrição<input name="description" maxLength={160} /></label><button className="primary" disabled={busy === 'recurring'}>Criar recorrência</button></form></article><article className="panel span-two"><SectionHeader title="Recorrências cadastradas" />{recurring.length === 0 ? <Empty text="Nenhuma recorrência cadastrada." /> : <div className="card-list">{recurring.map(item => { const category = categories.find(entry => entry.id === item.categoryId); return <article key={item.id}>{category?.icon && <div className="round-icon" aria-hidden="true">{category.icon}</div>}<div><strong>{item.description || category?.name || 'Categoria'}</strong><small>{item.description && category ? `${category.name} · ` : ''}{frequencyName[item.frequency]}{item.isActive && ` · próxima em ${formatDate(item.nextOccurrenceOn)}`}</small></div><div className="right"><strong className={item.type === 1 ? 'income' : 'expense'}>{item.type === 1 ? '+' : '-'} {formatMoney(item.amount)}</strong><span className="status status-1">{item.isActive ? 'Ativa' : 'Inativa'}</span><button type="button" className="danger-link" disabled={busy === `recurring-delete-${item.id}`} onClick={() => deleteRecurrence(item)}>Excluir</button></div></article>; })}</div>}</article></section></>;
}

function CardsView({ cards, invoices, invoice, setInvoice, busy, action, reload }: { cards: CreditCard[]; invoices: Invoice[]; invoice: Invoice | null; setInvoice: (invoice: Invoice | null) => void; busy: string | null; action: (key: string, operation: () => Promise<void>, success: string) => Promise<void>; reload: () => Promise<void> }) {
  const [selectedCardId, setSelectedCardId] = useState<string | null>(invoice?.creditCardId ?? null);
  const selectedCard = cards.find(card => card.id === selectedCardId);
  const selectedInvoices = selectedCardId ? invoices.filter(entry => entry.creditCardId === selectedCardId) : [];
  const selectCard = (card: CreditCard) => {
    const cardInvoices = invoices.filter(entry => entry.creditCardId === card.id);
    setSelectedCardId(card.id);
    setInvoice(cardInvoices[0] ?? null);
  };
  const createCard = (event: FormEvent<HTMLFormElement>) => { event.preventDefault(); const form = event.currentTarget; const data = new FormData(form); const limit = parseMoney(String(data.get('limit'))); void action('card', async () => { if (!Number.isFinite(limit) || limit <= 0) throw new Error(); await request('/api/credit-cards', { method: 'POST', body: JSON.stringify({ name: data.get('name'), creditLimit: limit, currencyCode: 'BRL', closingDay: Number(data.get('closingDay')), dueDay: Number(data.get('dueDay')), color: data.get('color') }) }); form.reset(); await reload(); }, 'Cartão criado.'); };
  const addItem = (event: FormEvent<HTMLFormElement>) => { event.preventDefault(); if (!invoice) return; const form = event.currentTarget; const data = new FormData(form); const amount = parseMoney(String(data.get('amount'))); void action('invoice-item', async () => { if (!Number.isFinite(amount) || amount <= 0) throw new Error(); const updated = await request<Invoice>(`/api/invoices/${invoice.id}/items`, { method: 'POST', body: JSON.stringify({ description: data.get('description'), amount, purchasedOn: data.get('purchasedOn'), installmentNumber: Number(data.get('installmentNumber')), installmentCount: Number(data.get('installmentCount')) }) }); setInvoice(updated); form.reset(); await reload(); }, 'Item adicionado à fatura.'); };
  const changeInvoiceStatus = (target: Invoice, operation: 'close' | 'pay') => action(`invoice-${operation}-${target.id}`, async () => { const updated = await request<Invoice>(`/api/invoices/${target.id}/${operation}`, { method: 'POST' }); if (invoice?.id === target.id) setInvoice(updated); await reload(); }, operation === 'close' ? 'Fatura fechada.' : 'Fatura marcada como paga.');
  return <>
    <PageTitle eyebrow="CRÉDITO" title="Cartões e faturas" description="Controle limites e compras parceladas." />
    <section className="workspace">
      <article className="panel"><SectionHeader title="Novo cartão" /><form onSubmit={createCard}><label>Nome<input name="name" maxLength={80} placeholder="Ex.: Cartão principal" required /></label><label>Limite<input name="limit" inputMode="decimal" placeholder="0,00" required /></label><div className="form-row"><label>Dia de fechamento<input name="closingDay" type="number" min="1" max="28" required /></label><label>Dia de vencimento<input name="dueDay" type="number" min="1" max="28" required /></label></div><label>Cor do cartão<input name="color" className="color-picker" type="color" defaultValue="#0f766e" required /></label><button className="primary" disabled={busy === 'card'}>Criar cartão</button></form></article>
      <article className="panel"><SectionHeader title="Seus cartões" description="Clique em um cartão para consultar somente as faturas dele." />{cards.length === 0 ? <Empty text="Nenhum cartão cadastrado." /> : <div className="credit-cards">{cards.map(card => <article key={card.id} className={selectedCardId === card.id ? 'selected' : ''} style={{ background: `linear-gradient(135deg, ${card.color ?? '#0f766e'}, #082f33)` }}><button type="button" className="credit-card-open" aria-pressed={selectedCardId === card.id} onClick={() => selectCard(card)}><small>{card.name}</small><strong>{formatMoney(card.availableLimit)} disponíveis</strong><span>{formatMoney(card.usedLimit)} comprometidos · limite de {formatMoney(card.creditLimit)}</span><span>Fecha dia {card.closingDay} · vence dia {card.dueDay}</span><b>Ver faturas →</b></button><button type="button" className="card-link" onClick={() => { if (window.confirm(`Arquivar o cartão ${card.name}?`)) void action(`card-${card.id}`, async () => { await request(`/api/credit-cards/${card.id}`, { method: 'DELETE' }); if (selectedCardId === card.id) { setSelectedCardId(null); setInvoice(null); } await reload(); }, 'Cartão arquivado.'); }}>Arquivar</button></article>)}</div>}</article>
    </section>
    <section className="panel invoice-panel"><SectionHeader title={selectedCard ? `Faturas · ${selectedCard.name}` : 'Faturas do cartão'} description={selectedCard ? 'Selecione uma competência para abrir os detalhes.' : 'As faturas aparecem somente depois que você selecionar um cartão acima.'} />{!selectedCard ? <Empty text="Clique em um cartão para consultar as faturas." /> : selectedInvoices.length === 0 ? <Empty text="Este cartão ainda não possui faturas. Elas serão criadas automaticamente na primeira compra no crédito." /> : <div className="invoice-grid selected-invoice-grid">
      <div className="invoice-browser"><h3>Competências</h3><div className="invoice-list">{selectedInvoices.map(entry => <article key={entry.id} className={invoice?.id === entry.id ? 'selected' : ''}><button type="button" className="invoice-select" onClick={() => setInvoice(entry)}><span><strong>{formatMonth(entry.billingPeriod)}</strong><small>Vence {formatDate(entry.dueOn)}</small></span><span className="right"><strong>{formatMoney(entry.totalAmount)}</strong><small className={`status status-${entry.status}`}>{invoiceStatus[entry.status]}</small></span></button>{entry.status === 1 && <button type="button" className="secondary compact" disabled={busy === `invoice-close-${entry.id}`} onClick={() => void changeInvoiceStatus(entry, 'close')}>Fechar</button>}{entry.status === 2 && <button type="button" className="primary compact" disabled={busy === `invoice-pay-${entry.id}`} onClick={() => void changeInvoiceStatus(entry, 'pay')}>Marcar paga</button>}</article>)}</div></div>
      <div className="invoice-detail"><h3>Detalhes da fatura</h3>{!invoice || invoice.creditCardId !== selectedCardId ? <Empty text="Selecione uma competência para ver os detalhes." /> : <><div className="invoice-summary"><strong>{formatMoney(invoice.totalAmount)}</strong><span>{selectedCard.name} · {formatMonth(invoice.billingPeriod)}</span><span>{invoiceStatus[invoice.status]} · vence {formatDate(invoice.dueOn)}</span></div>{invoice.status === 1 ? <form className="nested-form" onSubmit={addItem}><label>Descrição<input name="description" required /></label><div className="form-row"><label>Valor da parcela<input name="amount" inputMode="decimal" required /></label><label>Compra em<input name="purchasedOn" type="date" defaultValue={localIsoDate()} required /></label></div><div className="form-row"><label>Parcela atual<input name="installmentNumber" type="number" min="1" defaultValue="1" required /></label><label>Total de parcelas<input name="installmentCount" type="number" min="1" max="120" defaultValue="1" required /></label></div><button className="primary" disabled={busy === 'invoice-item'}>Adicionar item</button></form> : <p className="muted invoice-locked">Esta fatura não aceita novos itens porque já foi fechada.</p>}</>}</div>
    </div>}</section>
  </>;
}

function PageTitle({ eyebrow, title, description }: { eyebrow: string; title: string; description: string }) { return <div className="page-title"><div><span className="eyebrow">{eyebrow}</span><h1>{title}</h1><p className="muted">{description}</p></div></div>; }
function RecentTransactions({ items, categories, cards }: { items: Transaction[]; categories: Category[]; cards: CreditCard[] }) { return <section className="panel transactions"><SectionHeader title="Lançamentos recentes" description="Últimas movimentações do período." />{items.length === 0 ? <Empty text="Nenhum lançamento neste período." /> : <div className="transaction-list">{items.map(item => <TransactionRow key={item.id} item={item} category={categories.find(category => category.id === item.categoryId)} card={cards.find(card => card.id === item.creditCardId)} actions={<span className={`status status-${item.status}`}>{item.status === 1 ? 'Pendente' : item.status === 2 ? 'Confirmado' : 'Cancelado'}</span>} />)}</div>}</section>; }
function TransactionRow({ item, category, card, actions }: { item: Transaction; category?: Category; card?: CreditCard; actions: ReactNode }) { const installments = item.paymentMethod === 4 ? ` · parcela ${item.installmentNumber ?? 1}/${item.installmentCount ?? 1}` : ''; const payment = item.type === 2 && item.paymentMethod ? ` · ${paymentMethodName[item.paymentMethod]}${card ? ` (${card.name})` : ''}${installments}` : ''; return <article className="transaction">{category?.icon && <div className="round-icon" aria-hidden="true" style={{ background: `${category?.color ?? '#64748b'}18`, color: category?.color ?? '#64748b' }}>{category.icon}</div>}<div className="transaction-description"><strong>{item.description || category?.name || 'Sem descrição'}</strong><small>{category?.name ?? 'Categoria'} · {formatDate(item.occurredOn)}{payment}</small></div><strong className={item.type === 1 ? 'income' : 'expense'}>{item.type === 1 ? '+' : '-'} {formatMoney(item.amount, item.currencyCode)}</strong><div className="row-actions">{actions}</div></article>; }
function Empty({ text }: { text: string }) { return <div className="empty"><span><Icon name="empty" size={24} /></span><p>{text}</p></div>; }
