import React from 'react';

/**
 * Captura falhas de carregamento de chunk (code-splitting via `lazy()`).
 *
 * Cenário real: a aba fica aberta, o servidor é atualizado (novo build) e os arquivos de chunk
 * ganham hashes novos. Ao navegar para outra página, o `import()` dinâmico tenta buscar um chunk
 * que não existe mais → a promise rejeita, o React desmonta a árvore e a tela fica CINZA/vazia,
 * sem nenhuma mensagem. Aqui detectamos esse caso específico e recarregamos a página uma vez
 * (o `sessionStorage` evita loop de reload se a falha for por outro motivo, ex.: sem rede).
 */
interface Props {
  children: React.ReactNode;
  fallback?: React.ReactNode;
}

interface State {
  hasError: boolean;
}

const RELOAD_FLAG = 'homesync:chunk-reloaded';

function isChunkLoadError(error: Error): boolean {
  const msg = `${error?.name ?? ''} ${error?.message ?? ''}`.toLowerCase();
  return (
    msg.includes('chunkloaderror') ||
    msg.includes('loading chunk') ||
    msg.includes('failed to fetch dynamically imported module') ||
    msg.includes('importing a module script failed') ||
    msg.includes('error loading dynamically imported module')
  );
}

export class ChunkErrorBoundary extends React.Component<Props, State> {
  state: State = { hasError: false };

  static getDerivedStateFromError(): State {
    return { hasError: true };
  }

  componentDidCatch(error: Error) {
    if (isChunkLoadError(error) && !sessionStorage.getItem(RELOAD_FLAG)) {
      // Versão nova disponível no servidor: recarrega para buscar o index.html atualizado.
      sessionStorage.setItem(RELOAD_FLAG, '1');
      window.location.reload();
      return;
    }
    console.error('Erro não tratado ao renderizar a página:', error);
  }

  componentDidMount() {
    // Chegou aqui renderizando normalmente ⇒ o reload anterior resolveu; libera para o futuro.
    sessionStorage.removeItem(RELOAD_FLAG);
  }

  render() {
    if (this.state.hasError) {
      return (
        this.props.fallback ?? (
          <div className="empty-state" style={{ padding: '48px 16px', textAlign: 'center' }}>
            <div className="empty-state-icon">🔄</div>
            <p>Não foi possível carregar esta página.</p>
            <button className="btn btn-primary" onClick={() => window.location.reload()}>
              Recarregar
            </button>
          </div>
        )
      );
    }
    return this.props.children;
  }
}
