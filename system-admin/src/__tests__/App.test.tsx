import { describe, test, expect, vi, afterEach } from 'vitest';
import { render, screen, fireEvent } from '@testing-library/react';
import App from '../App';

// Mocka a camada de rede: o roteamento não deve depender de chamadas reais.
vi.mock('../services/api', () => ({
  fetchUsers: vi.fn().mockResolvedValue([]),
  fetchFamilies: vi.fn().mockResolvedValue([]),
  fetchDbStats: vi.fn().mockResolvedValue(null),
  clearLogs: vi.fn().mockResolvedValue(undefined),
}));

afterEach(() => {
  localStorage.clear();
  vi.clearAllMocks();
});

describe('AdminShell (R18-QA1 smoke / roteamento)', () => {
  test('mostra o LoginPage quando não há sessão', () => {
    render(<App />);
    expect(screen.getByText('Painel de Controle HomeSync')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Acessar Painel' })).toBeInTheDocument();
  });

  test('renderiza o shell com sessão e troca a aba (users → dashboard)', async () => {
    localStorage.setItem('system_admin_user', JSON.stringify({
      id: '1', email: 'admin@homesync.com', name: 'Admin', role: 'SystemAdmin', allowedTabs: [],
    }));
    render(<App />);

    // Aba padrão = users.
    expect(await screen.findByText('Lista de Usuários')).toBeInTheDocument();

    // Navega para o Dashboard via activeTab.
    fireEvent.click(screen.getByText('📊 Dashboard'));
    expect(screen.getByText('Status do Sistema')).toBeInTheDocument();
    // Aguarda o carregamento assíncrono do Dashboard assentar (evita warning de act()).
    expect(await screen.findByText('Usuários Ativos')).toBeInTheDocument();
  });
});
