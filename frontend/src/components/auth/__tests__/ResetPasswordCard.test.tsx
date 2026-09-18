import { render, screen, fireEvent, waitFor } from '@testing-library/react';
import { MemoryRouter, Routes, Route } from 'react-router-dom';
import { ResetPasswordCard } from '../ResetPasswordCard';

// R22-F2: a tela existia no backend e não no front — o link do e-mail caía no login e o token
// se perdia. Estes testes fixam o fluxo inteiro da tela.

jest.mock('react-i18next', () => ({
  useTranslation: () => ({ t: (key: string) => key }),
}));

const resetPassword = jest.fn();
jest.mock('../../../services/api', () => ({
  authApi: { resetPassword: (...a: unknown[]) => resetPassword(...a) },
}));

const showSnackbar = jest.fn();
jest.mock('../../../context/SnackbarContext', () => ({
  useSnackbar: () => ({ showSnackbar }),
}));

function renderAt(url: string) {
  return render(
    <MemoryRouter initialEntries={[url]}>
      <Routes>
        <Route path="/reset-password" element={<ResetPasswordCard />} />
        <Route path="/" element={<div>tela-de-login</div>} />
      </Routes>
    </MemoryRouter>
  );
}

function preencher(nova: string, confirmacao: string) {
  fireEvent.change(screen.getByPlaceholderText('reset.newPasswordPlaceholder'), { target: { value: nova } });
  fireEvent.change(screen.getByPlaceholderText('reset.confirmPasswordPlaceholder'), { target: { value: confirmacao } });
  fireEvent.click(screen.getByText('reset.submit'));
}

describe('ResetPasswordCard', () => {
  beforeEach(() => {
    jest.clearAllMocks();
  });

  it('sem token na URL mostra o aviso e não oferece o formulário', () => {
    renderAt('/reset-password');

    expect(screen.getByText('reset.missingToken')).toBeTruthy();
    expect(screen.queryByPlaceholderText('reset.newPasswordPlaceholder')).toBeNull();
  });

  it('senhas diferentes: acusa no campo e não chama o servidor', async () => {
    renderAt('/reset-password?token=abc');

    preencher('SenhaForte1!', 'OutraSenha1!');

    await waitFor(() => expect(screen.getByText('reset.passwordsDoNotMatch')).toBeTruthy());
    expect(resetPassword).not.toHaveBeenCalled();
  });

  it('sucesso: envia o token da URL, avisa e volta para o login', async () => {
    resetPassword.mockResolvedValueOnce({ message: 'ok' });
    renderAt('/reset-password?token=tok-123');

    preencher('SenhaForte1!', 'SenhaForte1!');

    await waitFor(() => expect(resetPassword).toHaveBeenCalledWith('tok-123', 'SenhaForte1!'));
    await waitFor(() => expect(screen.getByText('tela-de-login')).toBeTruthy());
    expect(showSnackbar).toHaveBeenCalledWith('reset.success', 'success');
  });

  it('erro de validação do servidor (política de senha) aparece no campo', async () => {
    resetPassword.mockRejectedValueOnce({ errors: { NewPassword: ['Senha fraca demais'] } });
    renderAt('/reset-password?token=tok-123');

    preencher('fraca', 'fraca');

    await waitFor(() => expect(screen.getByText('Senha fraca demais')).toBeTruthy());
    expect(screen.queryByText('tela-de-login')).toBeNull();
  });

  it('token expirado: mostra o erro e permanece na tela', async () => {
    resetPassword.mockRejectedValueOnce(new Error('Token inválido ou expirado'));
    renderAt('/reset-password?token=velho');

    preencher('SenhaForte1!', 'SenhaForte1!');

    await waitFor(() => expect(showSnackbar).toHaveBeenCalledWith(expect.any(String), 'error'));
    expect(screen.queryByText('tela-de-login')).toBeNull();
  });
});
