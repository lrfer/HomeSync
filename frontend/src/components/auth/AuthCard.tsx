import React, { useState } from 'react';
import HomeSyncIcon from '../HomeSyncIcon';
import { useAuth } from '../../context/AuthContext';
import { useSnackbar } from '../../context/SnackbarContext';
import { authApi } from '../../services/api';

export function AuthCard() {
  const { login } = useAuth();
  const { showSnackbar } = useSnackbar();

  const [loginEmail, setLoginEmail] = useState('');
  const [loginName, setLoginName] = useState('');
  const [loginPassword, setLoginPassword] = useState('');
  const [showPassword, setShowPassword] = useState(false);
  const [loginFamilyCode, setLoginFamilyCode] = useState('');
  const [isRegister, setIsRegister] = useState(false);
  const [isForgotPassword, setIsForgotPassword] = useState(false);
  const [loginLoading, setLoginLoading] = useState(false);

  const handleLogin = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!loginEmail) return;
    if (!loginPassword) {
      showSnackbar('Senha é obrigatória.', 'error');
      return;
    }
    setLoginLoading(true);
    try {
      let user;
      if (isRegister) {
        user = await authApi.register(
          loginEmail,
          loginPassword,
          loginName || null,
          loginFamilyCode || null
        );
      } else {
        user = await authApi.login(loginEmail, loginPassword);
      }
      login(user, localStorage.getItem('jwtToken') || '', localStorage.getItem('refreshToken') || undefined);
      showSnackbar(isRegister ? 'Conta criada com sucesso!' : 'Bem-vindo ao HomeSync!', 'success');
    } catch (err: any) {
      const isNetwork = err.message?.toLowerCase().includes('fetch') || err.message?.toLowerCase().includes('network');
      const msg = isNetwork
        ? 'Não foi possível conectar ao servidor. Verifique sua conexão e tente novamente.'
        : err.message || (isRegister
          ? 'Não foi possível criar a conta. Verifique os dados e tente novamente.'
          : 'E-mail ou senha incorretos. Verifique suas credenciais e tente novamente.');
      showSnackbar(msg, 'error');
    }
    setLoginLoading(false);
  };

  const handleForgotPassword = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!loginEmail) {
      showSnackbar('E-mail é obrigatório.', 'error');
      return;
    }
    setLoginLoading(true);
    try {
      const res = await authApi.forgotPassword(loginEmail);
      showSnackbar(res.message || 'Instruções enviadas com sucesso!', 'success');
      setIsForgotPassword(false);
    } catch (err: any) {
      showSnackbar(err.message || 'Erro ao processar solicitação.', 'error');
    }
    setLoginLoading(false);
  };

  return (
    <div className="login-container">
      <div className="glass-card login-card">
        <HomeSyncIcon size={72} />
        <h2 style={{ margin: 'var(--space-sm) 0 var(--space-xs) 0', fontFamily: 'var(--font-display)' }}>
          Home<span style={{ background: 'linear-gradient(135deg, #8b5cf6, #06b6d4)', WebkitBackgroundClip: 'text', WebkitTextFillColor: 'transparent', backgroundClip: 'text' }}>Sync</span>
        </h2>
        <p style={{ color: 'var(--text-secondary)', fontSize: '0.9rem', marginBottom: 'var(--space-lg)' }}>Gestão Integrada de Lar, Gastos e Alimentação</p>

        {isForgotPassword ? (
          <form onSubmit={handleForgotPassword} className="flex flex-col gap-sm" style={{ textAlign: 'left' }}>
            <h3 style={{ marginBottom: 'var(--space-sm)', textAlign: 'center' }}>Recuperar Senha</h3>
            <p style={{ color: 'var(--text-secondary)', fontSize: '0.85rem', marginBottom: 'var(--space-md)', textAlign: 'center' }}>
              Informe seu e-mail para receber as instruções de redefinição de senha.
            </p>

            <div>
              <label className="form-label">E-mail</label>
              <input
                type="email"
                className="login-input"
                placeholder="Ex: seuemail@email.com"
                value={loginEmail}
                onChange={(e) => setLoginEmail(e.target.value)}
                required
              />
            </div>

            <button
              type="submit"
              className="btn btn-primary"
              style={{ width: '100%', marginTop: 'var(--space-sm)' }}
              disabled={loginLoading}
            >
              {loginLoading ? 'Enviando...' : 'Enviar Instruções'}
            </button>

            <button
              type="button"
              onClick={() => setIsForgotPassword(false)}
              className="btn btn-secondary"
              style={{ width: '100%', marginTop: 'var(--space-xs)' }}
            >
              Voltar para o Login
            </button>
          </form>
        ) : (
          <form onSubmit={handleLogin} className="flex flex-col gap-sm" style={{ textAlign: 'left' }}>
            <div className="login-tab-bar">
              <button
                type="button"
                onClick={() => setIsRegister(false)}
                className="login-tab-btn"
                style={{ color: !isRegister ? 'var(--accent-primary)' : 'var(--text-secondary)', fontWeight: !isRegister ? 'bold' : 'normal' }}
              >
                Login
              </button>
              <button
                type="button"
                onClick={() => setIsRegister(true)}
                className="login-tab-btn"
                style={{ color: isRegister ? 'var(--accent-primary)' : 'var(--text-secondary)', fontWeight: isRegister ? 'bold' : 'normal' }}
              >
                Cadastrar-se
              </button>
            </div>

            <div>
              <label className="form-label">E-mail</label>
              <input
                type="email"
                className="login-input"
                placeholder="Ex: seuemail@email.com"
                value={loginEmail}
                onChange={(e) => setLoginEmail(e.target.value)}
                required
              />
            </div>

            <div>
              <label className="form-label">Senha</label>
              <div className="password-field">
                <input
                  type={showPassword ? 'text' : 'password'}
                  className="login-input"
                  placeholder="Sua senha"
                  value={loginPassword}
                  onChange={(e) => setLoginPassword(e.target.value)}
                  required
                />
                <button
                  type="button"
                  className="password-toggle"
                  onClick={() => setShowPassword(!showPassword)}
                  title={showPassword ? "Ocultar Senha" : "Mostrar Senha"}
                >
                  {showPassword ? "👁️" : "🙈"}
                </button>
              </div>
            </div>

            {!isRegister && (
              <div style={{ textAlign: 'right' }}>
                <button
                  type="button"
                  onClick={() => setIsForgotPassword(true)}
                  className="login-forgot-btn"
                >
                  Esqueci minha senha
                </button>
              </div>
            )}

            {isRegister && (
              <>
                <div>
                  <label className="form-label">Nome (Opcional)</label>
                  <input
                    type="text"
                    className="login-input"
                    placeholder="Ex: Luiz"
                    value={loginName}
                    onChange={(e) => setLoginName(e.target.value)}
                  />
                </div>

                <div>
                  <label className="form-label">Código da Família (Opcional)</label>
                  <input
                    type="text"
                    className="login-input"
                    placeholder="Ex: ABCD12"
                    value={loginFamilyCode}
                    onChange={(e) => setLoginFamilyCode(e.target.value)}
                  />
                </div>
              </>
            )}

            <button
              type="submit"
              className="btn btn-primary"
              style={{ width: '100%', marginTop: 'var(--space-sm)' }}
              disabled={loginLoading}
            >
              {loginLoading ? 'Carregando...' : (isRegister ? 'Registrar e Entrar' : 'Acessar App')}
            </button>
          </form>
        )}

        <div className="login-divider">
          <span>OU</span>
        </div>

        <button
          type="button"
          className="btn btn-secondary"
          style={{ width: '100%', display: 'flex', alignItems: 'center', justifyContent: 'center', gap: '8px', opacity: 0.5, cursor: 'not-allowed' }}
          disabled
        >
          <svg width="18" height="18" viewBox="0 0 24 24"><path d="M22.56 12.25c0-.78-.07-1.53-.2-2.25H12v4.26h5.92c-.26 1.37-1.04 2.53-2.21 3.31v2.77h3.57c2.08-1.92 3.28-4.74 3.28-8.09z" fill="#4285F4"/><path d="M12 23c2.97 0 5.46-.98 7.28-2.66l-3.57-2.77c-.98.66-2.23 1.06-3.71 1.06-2.86 0-5.29-1.93-6.16-4.53H2.18v2.84C3.99 20.53 7.7 23 12 23z" fill="#34A853"/><path d="M5.84 14.09c-.22-.66-.35-1.36-.35-2.09s.13-1.43.35-2.09V7.06H2.18C1.43 8.55 1 10.22 1 12s.43 3.45 1.18 4.94l2.85-2.22.81-.63z" fill="#FBBC05"/><path d="M12 5.38c1.62 0 3.06.56 4.21 1.64l3.15-3.15C17.45 2.09 14.97 1 12 1 7.7 1 3.99 3.47 2.18 7.06l3.66 2.84c.87-2.6 3.3-4.52 6.16-4.52z" fill="#EA4335"/></svg>
          Entrar com Google
        </button>
        <p style={{ fontSize: '0.75rem', color: 'var(--text-secondary)', marginTop: '8px' }}>Google SSO em homologação (Use e-mail acima para teste)</p>
      </div>
    </div>
  );
}
