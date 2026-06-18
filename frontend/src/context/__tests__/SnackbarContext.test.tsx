import React from 'react';
import { render, screen, act } from '@testing-library/react';
import { SnackbarProvider, useSnackbar } from '../SnackbarContext';

function TestConsumer() {
  const { showSnackbar } = useSnackbar();
  return (
    <div>
      <button onClick={() => showSnackbar('Mensagem de sucesso', 'success')}>Success</button>
      <button onClick={() => showSnackbar('Mensagem de erro', 'error')}>Error</button>
      <button onClick={() => showSnackbar('Mensagem de aviso', 'warning')}>Warning</button>
      <button onClick={() => showSnackbar('Mensagem padrão')}>Default</button>
    </div>
  );
}

describe('SnackbarProvider', () => {
  it('renderiza filhos sem snackbars', () => {
    render(
      <SnackbarProvider>
        <span>Conteúdo filho</span>
      </SnackbarProvider>
    );

    expect(screen.getByText('Conteúdo filho')).toBeTruthy();
    expect(document.querySelector('.snackbar')).toBeNull();
  });

  it('exibe snackbar de sucesso', async () => {
    render(
      <SnackbarProvider>
        <TestConsumer />
      </SnackbarProvider>
    );

    await act(async () => {
      screen.getByRole('button', { name: 'Success' }).click();
    });

    expect(screen.getByText('Mensagem de sucesso')).toBeTruthy();
    expect(document.querySelector('.snackbar-success')).toBeTruthy();
  });

  it('exibe snackbar de erro', async () => {
    render(
      <SnackbarProvider>
        <TestConsumer />
      </SnackbarProvider>
    );

    await act(async () => {
      screen.getByRole('button', { name: 'Error' }).click();
    });

    expect(screen.getByText('Mensagem de erro')).toBeTruthy();
    expect(document.querySelector('.snackbar-error')).toBeTruthy();
  });

  it('exibe snackbar de aviso', async () => {
    render(
      <SnackbarProvider>
        <TestConsumer />
      </SnackbarProvider>
    );

    await act(async () => {
      screen.getByRole('button', { name: 'Warning' }).click();
    });

    expect(screen.getByText('Mensagem de aviso')).toBeTruthy();
    expect(document.querySelector('.snackbar-warning')).toBeTruthy();
  });

  it('usa tipo info quando type não é especificado', async () => {
    render(
      <SnackbarProvider>
        <TestConsumer />
      </SnackbarProvider>
    );

    await act(async () => {
      screen.getByRole('button', { name: 'Default' }).click();
    });

    expect(screen.getByText('Mensagem padrão')).toBeTruthy();
    expect(document.querySelector('.snackbar-info')).toBeTruthy();
  });

  it('exibe múltiplas snackbars simultaneamente', async () => {
    render(
      <SnackbarProvider>
        <TestConsumer />
      </SnackbarProvider>
    );

    await act(async () => {
      screen.getByRole('button', { name: 'Success' }).click();
      screen.getByRole('button', { name: 'Error' }).click();
    });

    expect(screen.getByText('Mensagem de sucesso')).toBeTruthy();
    expect(screen.getByText('Mensagem de erro')).toBeTruthy();
  });

  it('remove snackbar ao clicar no botão fechar', async () => {
    render(
      <SnackbarProvider>
        <TestConsumer />
      </SnackbarProvider>
    );

    await act(async () => {
      screen.getByRole('button', { name: 'Success' }).click();
    });

    expect(screen.getByText('Mensagem de sucesso')).toBeTruthy();

    await act(async () => {
      screen.getByRole('button', { name: '✕' }).click();
    });

    expect(screen.queryByText('Mensagem de sucesso')).toBeNull();
  });

  it('exibe ícone correto por tipo', async () => {
    render(
      <SnackbarProvider>
        <TestConsumer />
      </SnackbarProvider>
    );

    await act(async () => {
      screen.getByRole('button', { name: 'Success' }).click();
    });

    expect(screen.getByText('🟢')).toBeTruthy();
  });
});

  it('remove snackbar automaticamente após 4 segundos', async () => {
    jest.useFakeTimers();

    render(
      <SnackbarProvider>
        <TestConsumer />
      </SnackbarProvider>
    );

    await act(async () => {
      screen.getByRole('button', { name: 'Success' }).click();
    });

    expect(screen.getByText('Mensagem de sucesso')).toBeTruthy();

    await act(async () => {
      jest.advanceTimersByTime(4000);
    });

    expect(screen.queryByText('Mensagem de sucesso')).toBeNull();

    jest.useRealTimers();
  });
});

describe('useSnackbar fora do provider', () => {
  it('lança erro quando usado fora do SnackbarProvider', () => {
    const spy = jest.spyOn(console, 'error').mockImplementation(() => {});

    expect(() => render(<TestConsumer />)).toThrow(
      'useSnackbar deve ser utilizado dentro de um SnackbarProvider'
    );

    spy.mockRestore();
  });
});
