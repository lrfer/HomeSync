# HomeSync — Como Executar

## Índice

1. [Pré-requisitos](#1-pré-requisitos)
2. [Rodar os testes](#2-rodar-os-testes)
3. [Notas de segurança](#3-️-notas-de-segurança)
4. [Subir via Docker (modo produção)](#4-subir-via-docker-modo-produção)
5. [Subir em modo dev (hot-reload)](#5-subir-em-modo-dev-hot-reload)
6. [Subir no mobile (Android + ngrok)](#6-subir-no-mobile-android--ngrok)
7. [Escalabilidade e Alta Disponibilidade](#7--escalabilidade-e-alta-disponibilidade)

---

## 1. Pré-requisitos

| Ferramenta | Versão mínima | Observação |
|---|---|---|
| Docker Desktop | qualquer recente | precisa estar rodando |
| .NET SDK | 10 | para backend e testes |
| Node.js | 20 | para frontends e Capacitor |
| Android Studio | qualquer recente | apenas para mobile |
| ADB | via Android Studio | para deploy no dispositivo |

O arquivo `A:\HomeSync\.env` já existe com as variáveis preenchidas (JWT, admin, API keys).

---

## 2. Rodar os testes

### Backend — xUnit (386 testes)

Cobre handlers CQRS, controllers, validators, services, middleware e integração com banco real via Testcontainers.

```powershell
cd A:\HomeSync\backend\Tests

# Rodar todos os testes
dotnet test

# Com output verboso (ver nome de cada teste)
dotnet test --logger "console;verbosity=normal"

# Com cobertura de código
dotnet test --collect:"XPlat Code Coverage"
```

> Os testes de integração (`AuthIntegrationTests`, `PantryIntegrationTests`, `RecipeIntegrationTests`) sobem um PostgreSQL real via Testcontainers — o Docker precisa estar rodando.

### Frontend — Jest (99 testes)

Cobre utilitários (`macroCalculator`, `platform`, `showMessage`, `mealTypes`), serviços (`conversions`, `logger`), contextos React (`AuthContext`, `SnackbarContext`) e os primeiros testes de componente (`DietDiary` — regressão de renderização).

```powershell
cd A:\HomeSync\frontend

# Rodar todos os testes
npm test

# Modo watch (re-executa ao salvar)
npm run test:watch

# Com relatório de cobertura
npm run test:coverage
```

### Frontend — Type-check (sem testes)

A partir de 2026-06-19 o `npm run build` **roda o TypeScript antes do Vite** (`tsc -p tsconfig.build.json && vite build`), então erros de tipo passam a quebrar o build (antes o `vite build` só transpilava). Para checar tipos isoladamente, sem buildar:

```powershell
cd A:\HomeSync\frontend
npm run typecheck   # tsc -p tsconfig.build.json (exclui os arquivos de teste)
```

> O `tsconfig.build.json` exclui `**/*.test.ts(x)` e `__tests__/`, então o gate valida só o código de produção. O `system-admin` já fazia type-check no build (`tsc -b`).

---

## 3. ⚠️ Notas de segurança

| Item | Detalhe |
|---|---|
| `ASPNETCORE_ENVIRONMENT=Development` | Habilitado no `docker-compose.yml` para auto-migração. **Nunca exponha esse container publicamente** — o endpoint `POST /auth/google-login` aceita qualquer e-mail sem senha em modo Development. |
| Chaves de Data Protection | Armazenadas no volume Docker `dp-keys` (`/app/dp-keys`). Se o volume for apagado (`docker volume rm homesync_dp-keys`), os `TwoFactorSecret` no banco ficam ilegíveis e os SystemAdmins precisam reconfigurar o 2FA. |
| `Jwt:Secret` | Nunca commitar o valor real. Use sempre a variável `JWT_SECRET` no arquivo `.env`. |

---

## 4. Subir via Docker (modo produção)

Sobe todos os 4 serviços de uma vez: PostgreSQL, Backend, Frontend e Admin.

```powershell
cd A:\HomeSync

# Primeira vez ou após alterar código — rebuilda as imagens
docker compose build

# Subir em background
docker compose up -d

# Acompanhar logs em tempo real
docker compose logs -f

# Parar tudo
docker compose down
```

| Serviço | URL |
|---|---|
| Frontend | http://localhost:3000 |
| Admin | http://localhost:3001 |
| API | http://localhost:5000/api/v1 |
| PostgreSQL | localhost:5432 |

---

## 5. Subir em modo dev (hot-reload)

Abrir **terminais separados** para cada serviço.

**Terminal 1 — PostgreSQL (só o banco via Docker)**

```powershell
cd A:\HomeSync
docker compose up db -d
```

**Terminal 2 — Backend .NET**

```powershell
cd A:\HomeSync\backend
dotnet run
# API disponível em: http://localhost:5000
```

**Terminal 3 — Frontend**

```powershell
cd A:\HomeSync\frontend
npm run dev
# Disponível em: http://localhost:5173
```

**Terminal 4 — Admin (opcional)**

```powershell
cd A:\HomeSync\system-admin
npm run dev
# Disponível em: http://localhost:5174
```

---

## 6. Subir no mobile (Android + ngrok)

O celular não está na mesma rede Wi-Fi que o PC, então o ngrok cria um túnel HTTPS público para o backend local.

### Passo 1 — Verificar dispositivo conectado

```powershell
adb devices
```

A saída esperada é:

```
List of devices attached
XXXXXXXXXXXXXXXX   device
```

Se aparecer `unauthorized`: desbloqueie o celular e aceite o prompt de **Depuração USB**.  
Se o dispositivo não aparecer: troque o cabo (use um que suporte dados) ou reinstale o driver ADB pelo Android Studio → SDK Manager → SDK Tools → Google USB Driver.

### Passo 2 — Garantir que o Docker está rodando

O backend para mobile sempre usa a versão Docker (porta 5000). Nunca suba uma instância separada com `dotnet run`.

```powershell
cd A:\HomeSync
docker compose up -d
# Confirmar que o backend está Up:
docker ps
```

### Passo 3 — Abrir o túnel ngrok

```powershell
C:\ngrok\ngrok.exe http 5000
```

Copie a URL gerada, ex: `https://abc123.ngrok-free.app`

> O ngrok gera uma URL nova a cada execução. Sempre copie a URL atual antes de buildar.

### Passo 4 — Configurar a URL da API

Edite `A:\HomeSync\frontend\.env`:

```env
VITE_API_BASE_URL=https://abc123.ngrok-free.app/api/v1
```

### Passo 5 — Build e sync Capacitor

```powershell
cd A:\HomeSync\frontend

# Build do app web com a URL do ngrok embutida
# (agora roda tsc primeiro — se houver erro de tipo, o build falha de propósito)
npm run build

# Sincronizar os arquivos web com o projeto Android
npx cap sync android
```

> Se o `npm run build` falhar com erros de TypeScript, rode `npm run typecheck` para ver a lista completa e corrija antes de prosseguir. Antes, com `vite build` puro, esses erros vazavam para o APK silenciosamente.

### Passo 6 — Instalar e rodar no dispositivo

> No Windows, `npx cap run android` falha com `'gradlew' is not recognized`. Use o fluxo manual abaixo.

```powershell
# Build do APK via gradlew.bat (dentro da pasta android)
cd A:\HomeSync\frontend\android
.\gradlew.bat assembleDebug

# Instalar no dispositivo conectado
adb -s <SERIAL> install -r app\build\outputs\apk\debug\app-debug.apk

# Abrir o app no celular
adb -s <SERIAL> shell am start -n com.homesync.app/.MainActivity
```

```powershell
# Alternativa: abrir no Android Studio para debugar
cd A:\HomeSync\frontend
npx cap open android
```

### Passo 7 — Reverter o .env após os testes

```env
VITE_API_BASE_URL=
```

Deixar em branco faz o app usar `/api/v1` relativo, correto para builds de produção via nginx.

---

### Passo 8 — Limpar cache e versão antiga no celular (quando necessário)

Versões antigas do app em cache podem causar telas em branco, tokens de sessão inválidos ou comportamento inesperado após atualizações grandes.

**Opção A — Reinstalar o APK (mais rápido):**

```powershell
# Desinstala a versão atual e instala a nova do zero
adb -s <SERIAL> uninstall com.homesync.app
adb -s <SERIAL> install app-debug.apk
```

**Opção B — Limpar dados sem desinstalar:**

```powershell
# Apaga todos os dados do app (localStorage, cache, tokens) sem remover o APK
adb -s <SERIAL> shell pm clear com.homesync.app
```

**Opção C — Pelo próprio celular:**

Configurações → Aplicativos → HomeSync → Armazenamento → **Limpar dados** e **Limpar cache**

> Use esta opção sempre que trocar a URL do ngrok e o app continuar usando a URL antiga, ou quando aparecer erro de token/sessão expirada após reiniciar o backend.

---

### Resumo de portas

| O quê | URL / Porta |
|---|---|
| Backend dev | http://localhost:5046 |
| Backend docker | http://localhost:5000 |
| Frontend dev | http://localhost:5173 |
| Frontend docker | http://localhost:3000 |
| Admin dev | http://localhost:5174 |
| Admin docker | http://localhost:3001 |
| API no celular | URL atual do ngrok + `/api/v1` |

---

## 7. 🚀 Escalabilidade e Alta Disponibilidade

O sistema atualmente foi desenhado para rodar em uma **única instância** (monolito simples). Se houver necessidade de escalar o backend para múltiplas instâncias (ex: réplicas no Kubernetes), as seguintes adaptações na infraestrutura e no código são obrigatórias:

### 7.1 Cache Distribuído (Redis)
O backend utiliza `IMemoryCache` (cache em memória) para armazenar resultados como contagens de banco de dados (`GetDbStatsQueryHandler`) e chaves temporárias para Rate Limiting/Anti-Abuse. Em um ambiente com múltiplos nós, o cache em memória diverge entre as instâncias, causando inconsistência. 
- **Ação:** Substituir o `IMemoryCache` por um cache distribuído (ex: Redis) via `IDistributedCache`.

### 7.2 Migrations Simultâneas
Atualmente o sistema chama `context.Database.MigrateAsync()` automaticamente na inicialização (`Program.cs`) via `ASPNETCORE_ENVIRONMENT=Development` ou lógica similar. Se múltiplas réplicas subirem ao mesmo tempo, elas podem tentar aplicar a mesma migration simultaneamente, corrompendo a estrutura ou causando deadlocks.
- **Ação:** Desabilitar a migração automática no startup ao rodar em múltiplas instâncias. Utilizar um **Init Container** ou **Job (Kubernetes)** que rode a migration de forma isolada antes de subir os pods da API, ou implementar um sistema de **Distributed Lock**.

### 7.3 Segurança: User Enumeration no Fluxo Unificado
A funcionalidade de "Acesso Rápido" (Login e Cadastro num único formulário de e-mail e senha) permite deduzir quais contas existem no sistema através das mensagens de erro (ex: informando se a senha é incorreta, logo a conta existe).
- **Ação:** O negócio aceitou esse risco ("User Enumeration") em troca de uma melhor experiência do usuário em um app focado no uso familiar. Caso a política de segurança mude, o fluxo deverá ser dividido em duas etapas de validação assíncrona.
