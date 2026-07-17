# Requisitos — 2FA "de verdade" (levantamento inicial)

> Documento de levantamento. O 2FA atual é um MVP (TOTP só para SystemAdmin). Aqui está o que
> existe, o que falta para um 2FA completo/robusto, e as decisões que dependem do dono.
> Ver também os itens deferidos em `next_steps.md` (memória) e `PLANO_COMITE_2026-06-19.md`.

## 1. Estado atual (o que JÁ existe)

- **Método:** TOTP (RFC 6238) via `Otp.NET`. Janela de validação `previous:1, future:1` (3 códigos aceitos).
- **Escopo:** **SOMENTE `SystemAdmin`** (`TwoFactorController` barra não-admin em todas as rotas).
- **Setup:** `POST /api/v1/auth/setup-2fa` → gera segredo Base32 + URI `otpauth://` (para QR). Segredo **pendente** guardado no Redis (cifrado, TTL ~10 min).
- **Ativação:** `POST /api/v1/auth/confirm-2fa` com código TOTP → persiste `User.TwoFactorSecret` **cifrado em repouso** (`ITotpSecretProtector`, DataProtection).
- **Login 2 passos:** senha OK → backend devolve um `pendingToken` (Redis, ~5 min) → `POST /verify-2fa` (`VerifyTotpCommand`) valida pendingToken + código e só então emite o JWT.
- **Desativar:** `DELETE /api/v1/auth/disable-2fa`.

## 2. GAPS para um 2FA "de verdade" (o que falta)

| # | Gap | Severidade | Nota |
|---|-----|-----------|------|
| G1 | **Sem códigos de recuperação (backup codes)** | 🔴 | Perder o celular/authenticator = **perder acesso** sem caminho de recuperação. É o gap mais crítico. |
| G2 | **Sem proteção anti-brute-force no verify** | 🟡 | `VerifyTotpCommandHandler` não invalida o pendingToken após código errado; só há rate-limit por IP (`LoginPolicy` 10/min). Trocar de IP acelera o chute (3 códigos válidos por janela). |
| G3 | **Desativar 2FA sem step-up** | 🟡 | `disable-2fa` exige só JWT válido — um access token roubado remove o 2º fator. Deveria exigir TOTP/senha atual. |
| G4 | **2FA só para SystemAdmin** | 🟡 | Nenhum usuário comum pode proteger a conta. "De verdade" = disponível a todos (opt-in) e/ou obrigatório por política de papel. |
| G5 | **Sem "lembrar este dispositivo" (trusted devices)** | 🟢 | Toda sessão nova pede TOTP; fricção alta. Opcional, melhora UX. |
| G6 | **Sem auditoria de eventos 2FA** | 🟡 | Ativação/desativação/falhas de TOTP não são logadas — importante para conta privilegiada. |
| G7 | **Sem rate-limit dedicado no verify** | 🟡 | Reusa `LoginPolicy`; um limite por (conta+IP) específico do verify seria mais preciso. |
| G8 | **Método único (TOTP)** | 🟢 | Sem fallback por e-mail-OTP nem WebAuthn/passkey. Futuro. |
| G9 | **Sem reset administrativo** | 🟡 | Se um usuário perde o 2FA, não há fluxo do SystemAdmin para resetar com segurança. |

## 3. Requisitos FUNCIONAIS propostos

### RF1 — Códigos de recuperação (fecha G1) — PRIORIDADE MÁXIMA
- Ao ativar 2FA, gerar **N=10 códigos** de uso único (ex.: 8–10 chars). Mostrar **uma vez**.
- Guardar apenas o **hash** de cada código (reusar `TokenHasher`/SHA-256, como refresh/reset).
- No login, aceitar um backup code no lugar do TOTP; **consumir** (marcar usado) ao usar.
- Permitir **regenerar** o conjunto (invalida os antigos) — exige step-up.
- Avisar quando restarem poucos (ex.: ≤2).

### RF2 — Lockout do verify (fecha G2/G7)
- Contador de tentativas por pendingToken (ou por conta): após **5 falhas**, invalidar o pendingToken (força reiniciar o login) e/ou bloqueio temporal exponencial.
- Rate-limit dedicado do endpoint verify por (conta+IP).

### RF3 — Step-up para operações sensíveis (fecha G3)
- `disable-2fa` e `regenerar backup codes` exigem **código TOTP atual OU senha** no corpo.

### RF4 — 2FA para todos os usuários (fecha G4)
- Endpoints de setup/confirm/disable disponíveis a qualquer usuário autenticado (não só SystemAdmin).
- **Política:** obrigatório para `SystemAdmin`/`FamilyAdmin`? Opcional para `Member`? (decisão D1).

### RF5 — Trusted devices "lembrar por 30 dias" (fecha G5) — opcional
- Após um TOTP válido, emitir um cookie/token de dispositivo confiável (hasheado no banco, com expiração e possibilidade de revogar todos).

### RF6 — Auditoria (fecha G6)
- Registrar em `SystemLog`/tabela de auditoria: 2FA ativado, desativado, falha de verificação, backup code usado, dispositivo confiável adicionado, reset administrativo.

### RF7 — Reset administrativo (fecha G9)
- SystemAdmin pode desativar/resetar o 2FA de um usuário (com auditoria) para desbloquear quem perdeu o dispositivo.

## 4. Requisitos NÃO-funcionais / segurança
- Segredo TOTP e backup codes **nunca em texto claro** no banco (segredo cifrado — já feito; backup codes hasheados).
- Verify deve ser **constante no tempo** onde aplicável e não vazar se a conta tem 2FA (evitar enumeração).
- Todas as respostas de erro genéricas (sem revelar "código certo, conta errada" etc.).
- Backup codes exibidos uma única vez, download/cópia oferecidos no front.

## 5. Modelo de dados (mudanças propostas)
- **Nova tabela `TwoFactorBackupCode`**: `Id`, `UserId` (FK, index), `CodeHash` (unique por usuário), `UsedAt` (nullable), `CreatedAt`.
- **Nova tabela `TrustedDevice`** (se RF5): `Id`, `UserId`, `TokenHash`, `Label/UserAgent`, `ExpiresAt`, `CreatedAt`, `RevokedAt`.
- **`User`**: já tem `TwoFactorSecret`; adicionar `TwoFactorEnabledAt` (nullable) para saber quando/se está ativo sem depender só do secret != null.
- Migração com `pgcrypto`/EF normal; sem seed.

## 6. Endpoints (proposta)
- `POST /auth/setup-2fa` (existente) — remover a restrição SystemAdmin (RF4).
- `POST /auth/confirm-2fa` (existente) — ao confirmar, **retornar os backup codes** (RF1).
- `POST /auth/verify-2fa` (existente) — aceitar `totpCode` **OU** `backupCode`; aplicar lockout (RF2).
- `DELETE /auth/disable-2fa` (existente) — exigir step-up (RF3).
- `POST /auth/2fa/backup-codes/regenerate` (novo) — step-up (RF1/RF3).
- `POST /auth/2fa/admin-reset/{userId}` (novo, SystemAdmin) — reset administrativo (RF7).
- (RF5) `GET/DELETE /auth/2fa/trusted-devices`.

## 7. Fluxos-chave
1. **Ativar:** setup → QR/otpauth → confirm(TOTP) → **exibe 10 backup codes** → grava `TwoFactorEnabledAt`.
2. **Login com 2FA:** senha → pendingToken → verify(TOTP **ou** backupCode) → JWT. Falhas incrementam contador; 5 falhas invalidam o pendingToken.
3. **Perdeu o app:** usa backup code no login **ou** SystemAdmin faz `admin-reset`.
4. **Desativar:** step-up (TOTP/senha) → limpa secret + backup codes + `TwoFactorEnabledAt`.

## 8. Fases sugeridas de implementação
- **Fase 1 (segurança essencial):** RF1 (backup codes) + RF2 (lockout) + RF3 (step-up). Fecha G1/G2/G3.
- **Fase 2 (alcance):** RF4 (2FA p/ todos + política) + RF6 (auditoria) + RF7 (reset admin).
- **Fase 3 (UX/robustez):** RF5 (trusted devices) + RF8 futuro (WebAuthn/passkey, email-OTP).

## 9. DECISÕES EM ABERTO (precisam do dono)
- **D1 — Política:** 2FA obrigatório para quais papéis? (Sugestão: obrigatório p/ SystemAdmin, opcional p/ os demais.)
- **D2 — Escopo do app:** o 2FA de usuário comum aparece no app mobile/web, ou fica só no fluxo de conta? (o system-admin é local-only, mas o backend de auth é público.)
- **D3 — Trusted devices:** vale a Fase 3 agora, ou só backup codes por ora?
- **D4 — Reset administrativo:** exige confirmação extra do SystemAdmin (senha/TOTP dele)?
- **D5 — Método futuro:** priorizar WebAuthn/passkey ou e-mail-OTP como 2º método?
