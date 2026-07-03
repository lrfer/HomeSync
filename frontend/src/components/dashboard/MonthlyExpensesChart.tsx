import { BarChart, Bar, XAxis, YAxis, CartesianGrid, Tooltip, ResponsiveContainer } from 'recharts';

export interface ExpenseChartData {
  label: string;
  totalSpent: number;
}

interface MonthlyExpensesChartProps {
  data: ExpenseChartData[];
  formatCurrency: (val: number) => string;
  tooltipLabel: string;
}

export default function MonthlyExpensesChart({ data, formatCurrency, tooltipLabel }: MonthlyExpensesChartProps) {
  return (
    <ResponsiveContainer width="100%" height={220}>
      <BarChart data={data} margin={{ top: 4, right: 8, left: 0, bottom: 0 }}>
        <CartesianGrid strokeDasharray="3 3" stroke="rgba(255,255,255,0.08)" />
        <XAxis dataKey="label" tick={{ fill: 'var(--text-secondary)', fontSize: 12 }} axisLine={false} tickLine={false} />
        <YAxis tickFormatter={(v: number) => formatCurrency(v)} tick={{ fill: 'var(--text-secondary)', fontSize: 11 }} axisLine={false} tickLine={false} width={80} />
        <Tooltip
          formatter={(value: number) => [formatCurrency(value), tooltipLabel]}
          contentStyle={{ background: 'var(--surface-2)', border: '1px solid var(--border-color)', borderRadius: '8px', color: 'var(--text-primary)' }}
          cursor={{ fill: 'rgba(255,255,255,0.04)' }}
        />
        <Bar dataKey="totalSpent" fill="url(#barGradient)" radius={[4, 4, 0, 0]} />
        <defs>
          <linearGradient id="barGradient" x1="0" y1="0" x2="0" y2="1">
            <stop offset="0%" stopColor="var(--accent-primary)" stopOpacity={0.9} />
            <stop offset="100%" stopColor="var(--accent-secondary, var(--accent-primary))" stopOpacity={0.5} />
          </linearGradient>
        </defs>
      </BarChart>
    </ResponsiveContainer>
  );
}
