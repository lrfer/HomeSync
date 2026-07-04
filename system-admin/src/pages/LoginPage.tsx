import React, { useState } from 'react';
import { useAuth } from '../context/AuthContext';
import { loginUser, registerUser } from '../services/api';
import { getErrorMessage } from '../utils/errors';

export default function LoginPage() {
  const { setCurrentUser } = useAuth();
  const [emailInput, setEmailInput] = useState('');
  const [passwordInput, setPasswordInput] = useState('');
  const [loginError, setLoginError] = useState('');
  const [isRegisterMode, setIsRegisterMode] = useState(false);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setLoginError('');
    if (!emailInput.trim()) { setLoginError('Por favor, informe seu e-mail.'); return; }
    if (!passwordInput.trim()) { setLoginError('Por favor, informe sua senha.'); return; }

    try {
      const resData = isRegisterMode
        ? await registerUser(emailInput.trim(), passwordInput)
        : await loginUser(emailInput.trim(), passwordInput);

      if (resData.user.role !== 'SystemAdmin') {
        setLoginError('Apenas Administradores do Sistema (SystemAdmin) têm acesso a este painel.');
        return;
      }

      localStorage.setItem('system_admin_token', resData.token);
      if (resData.refreshToken) {
        localStorage.setItem('system_admin_refresh_token', resData.refreshToken);
      }
      setCurrentUser(resData.user);
    } catch (err: unknown) {
      setLoginError(getErrorMessage(err, 'Falha ao conectar com o backend. O servidor está rodando?'));
    }
  };

  return (
    <div className="auth-page">
      <div className="auth-card">
        <div className="auth-header">
          <div className="auth-logo">⚜</div>
          <h1 className="auth-title">System Admin</h1>
          <p className="auth-subtitle">Painel de Controle HomeSync</p>
        </div>

        <div style={{ display: 'flex', justifyContent: 'space-around', marginBottom: '16px', borderBottom: '1px solid rgba(255,255,255,0.08)', paddingBottom: '10px' }}>
          <button
            type="button"
            onClick={() => setIsRegisterMode(false)}
            style={{ background: 'none', border: 'none', color: !isRegisterMode ? '#f97316' : '#a3a3a3', fontWeight: !isRegisterMode ? 'bold' : 'normal', cursor: 'pointer', fontSize: '1rem' }}
          >
            Login
          </button>
          <button
            type="button"
            onClick={() => setIsRegisterMode(true)}
            style={{ background: 'none', border: 'none', color: isRegisterMode ? '#f97316' : '#a3a3a3', fontWeight: isRegisterMode ? 'bold' : 'normal', cursor: 'pointer', fontSize: '1rem' }}
          >
            Cadastrar-se
          </button>
        </div>

        {loginError && <div className="alert-error">{loginError}</div>}
        <form onSubmit={handleSubmit}>
          <div className="form-group" style={{ marginBottom: '16px' }}>
            <label className="form-label" htmlFor="email">E-mail Administrativo</label>
            <input
              id="email"
              type="email"
              className="search-input"
              style={{ paddingLeft: '16px' }}
              placeholder="Ex: lr_fernando@hotmail.com"
              value={emailInput}
              onChange={e => setEmailInput(e.target.value)}
              required
            />
          </div>
          <div className="form-group" style={{ marginBottom: '24px' }}>
            <label className="form-label" htmlFor="password">Senha</label>
            <input
              id="password"
              type="password"
              className="search-input"
              style={{ paddingLeft: '16px' }}
              placeholder="Informe sua senha"
              value={passwordInput}
              onChange={e => setPasswordInput(e.target.value)}
              required
            />
          </div>
          <button type="submit" className="btn btn-primary" style={{ width: '100%', padding: '14px' }}>
            {isRegisterMode ? 'Registrar e Acessar' : 'Acessar Painel'}
          </button>
        </form>
      </div>
    </div>
  );
}
