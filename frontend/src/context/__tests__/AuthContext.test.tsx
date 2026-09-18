import React from 'react';
import { render, screen, act } from '@testing-library/react';

// R19-A5: o AuthContext agora limpa os caches de resposta da API (ETag/304) em login/logout/
// troca de perfil — mocka o módulo para não puxar i18n/offlineSync reais no ambiente de teste.
// R23-F1: o logout passou a delegar tudo ao `endSession` (o mesmo caminho do 401), então o
// contexto não mexe mais direto no localStorage — o teste verifica a delegação.
jest.mock('../../services/api/core', () => ({
  clearApiCaches: jest.fn(),
  endSession: jest.fn(),
}));
jest.mock('../../services/offlineSync', () => ({
  purgeForeignQueueActions: jest.fn(async () => {}),
}));

import { AuthProvider, useAuth } from '../AuthContext';
import { clearApiCaches, endSession } from '../../services/api/core';
import { purgeForeignQueueActions } from '../../services/offlineSync';
import { User } from '../../types';

const fakeUser: User = {
  id: 'user_1',
  email: 'test@test.com',
  name: 'Test User',
} as User;

function TestConsumer() {
  const { currentUser, activeProfile, login, logout, setCurrentUser, setActiveProfile } = useAuth();
  return (
    <div>
      <span data-testid="user-email">{currentUser?.email ?? 'null'}</span>
      <span data-testid="profile">{activeProfile ?? 'null'}</span>
      <button onClick={() => login(fakeUser, 'token_abc', 'refresh_xyz')}>Login</button>
      <button onClick={logout}>Logout</button>
      <button onClick={() => setCurrentUser(null)}>Clear User</button>
      <button onClick={() => setActiveProfile('prof_99')}>Set Profile</button>
    </div>
  );
}

describe('AuthProvider — estado inicial', () => {
  it('inicia com usuário e perfil null quando localStorage está vazio', () => {
    render(
      <AuthProvider>
        <TestConsumer />
      </AuthProvider>
    );

    expect(screen.getByTestId('user-email').textContent).toBe('null');
    expect(screen.getByTestId('profile').textContent).toBe('null');
  });

  it('lê usuário do localStorage ao montar', () => {
    (localStorage.getItem as jest.Mock).mockImplementation((key: string) => {
      if (key === 'currentUser') return JSON.stringify(fakeUser);
      if (key === 'activeProfileId') return 'prof_stored';
      return null;
    });

    render(
      <AuthProvider>
        <TestConsumer />
      </AuthProvider>
    );

    expect(screen.getByTestId('user-email').textContent).toBe('test@test.com');
    expect(screen.getByTestId('profile').textContent).toBe('prof_stored');
  });

  it('retorna null quando currentUser no localStorage é JSON inválido', () => {
    (localStorage.getItem as jest.Mock).mockImplementation((key: string) => {
      if (key === 'currentUser') return 'invalid_json{';
      return null;
    });

    render(
      <AuthProvider>
        <TestConsumer />
      </AuthProvider>
    );

    expect(screen.getByTestId('user-email').textContent).toBe('null');
  });
});

describe('AuthProvider — login', () => {
  it('persiste token e refreshToken no localStorage', async () => {
    render(
      <AuthProvider>
        <TestConsumer />
      </AuthProvider>
    );

    await act(async () => {
      screen.getByRole('button', { name: 'Login' }).click();
    });

    expect(localStorage.setItem).toHaveBeenCalledWith('jwtToken', 'token_abc');
    expect(localStorage.setItem).toHaveBeenCalledWith('refreshToken', 'refresh_xyz');
  });

  it('atualiza estado do usuário após login', async () => {
    render(
      <AuthProvider>
        <TestConsumer />
      </AuthProvider>
    );

    await act(async () => {
      screen.getByRole('button', { name: 'Login' }).click();
    });

    expect(screen.getByTestId('user-email').textContent).toBe('test@test.com');
  });

  it('define activeProfile como familyId do usuário quando disponível', async () => {
    const userWithFamily = { ...fakeUser, familyId: 'fam_123' };

    function LoginWithFamily() {
      const { login, activeProfile } = useAuth();
      return (
        <div>
          <span data-testid="profile">{activeProfile ?? 'null'}</span>
          <button onClick={() => login(userWithFamily as User, 'tok')}>Login Family</button>
        </div>
      );
    }

    render(<AuthProvider><LoginWithFamily /></AuthProvider>);

    await act(async () => {
      screen.getByRole('button', { name: 'Login Family' }).click();
    });

    expect(screen.getByTestId('profile').textContent).toBe('fam_123');
  });

  it('define activeProfile como userId quando não há familyId', async () => {
    render(<AuthProvider><TestConsumer /></AuthProvider>);

    await act(async () => {
      screen.getByRole('button', { name: 'Login' }).click();
    });

    expect(screen.getByTestId('profile').textContent).toBe('user_1');
  });
});

describe('AuthProvider — logout', () => {
  it('limpa usuário do estado e localStorage', async () => {
    (localStorage.getItem as jest.Mock).mockImplementation((key: string) => {
      if (key === 'currentUser') return JSON.stringify(fakeUser);
      return null;
    });

    render(<AuthProvider><TestConsumer /></AuthProvider>);

    expect(screen.getByTestId('user-email').textContent).toBe('test@test.com');

    await act(async () => {
      screen.getByRole('button', { name: 'Logout' }).click();
    });

    expect(screen.getByTestId('user-email').textContent).toBe('null');
    expect(screen.getByTestId('profile').textContent).toBe('null');
    // 'logout' (não 'expired'): quem sai pode não voltar, então a fila offline também é apagada.
    expect(endSession).toHaveBeenCalledWith('logout');
  });
});

describe('AuthProvider — login', () => {
  it('descarta alterações offline de OUTROS usuários e dispara a drenagem das próprias', async () => {
    const started = jest.fn();
    window.addEventListener('session-started', started);
    render(<AuthProvider><TestConsumer /></AuthProvider>);

    await act(async () => {
      screen.getByRole('button', { name: 'Login' }).click();
    });

    expect(purgeForeignQueueActions).toHaveBeenCalledWith(fakeUser.id);
    expect(started).toHaveBeenCalledTimes(1);
    window.removeEventListener('session-started', started);
  });
});

describe('AuthProvider — setCurrentUser e setActiveProfile', () => {
  it('setCurrentUser(null) remove usuário do localStorage', async () => {
    render(<AuthProvider><TestConsumer /></AuthProvider>);

    await act(async () => {
      screen.getByRole('button', { name: 'Clear User' }).click();
    });

    expect(localStorage.removeItem).toHaveBeenCalledWith('currentUser');
    expect(screen.getByTestId('user-email').textContent).toBe('null');
  });

  it('setActiveProfile salva no localStorage e atualiza estado', async () => {
    render(<AuthProvider><TestConsumer /></AuthProvider>);

    await act(async () => {
      screen.getByRole('button', { name: 'Set Profile' }).click();
    });

    expect(localStorage.setItem).toHaveBeenCalledWith('activeProfileId', 'prof_99');
    expect(screen.getByTestId('profile').textContent).toBe('prof_99');
  });
});

describe('AuthProvider — caches de API (R19-A5)', () => {
  it('login, logout e troca de perfil limpam os caches de resposta (ETag/304)', async () => {
    render(<AuthProvider><TestConsumer /></AuthProvider>);
    (clearApiCaches as jest.Mock).mockClear();

    await act(async () => {
      screen.getByRole('button', { name: 'Login' }).click();
    });
    expect(clearApiCaches).toHaveBeenCalledTimes(1);

    await act(async () => {
      screen.getByRole('button', { name: 'Set Profile' }).click();
    });
    expect(clearApiCaches).toHaveBeenCalledTimes(2);

    // No logout a limpeza de caches acontece dentro do endSession (coberto em core.test).
    await act(async () => {
      screen.getByRole('button', { name: 'Logout' }).click();
    });
    expect(endSession).toHaveBeenCalledWith('logout');
  });
});

describe('useAuth fora do provider', () => {
  it('lança erro quando usado fora do AuthProvider', () => {
    const spy = jest.spyOn(console, 'error').mockImplementation(() => {});

    expect(() => render(<TestConsumer />)).toThrow(
      'useAuth() deve ser usado dentro de <AuthProvider>'
    );

    spy.mockRestore();
  });
});
