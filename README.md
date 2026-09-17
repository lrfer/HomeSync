# ⚜️ HomeSync

O **HomeSync** é uma plataforma moderna e integrada de gestão residencial voltada para famílias. O ecossistema permite organizar rotinas diárias, planejar refeições (receitas e dietas), controlar a despensa de alimentos, gerenciar listas de compras coletivas e monitorar a integridade geral do sistema através de um painel de administração integrado.

> **Status:** 4 fases do Plano de Melhorias concluídas (segurança, JWT/auth, migrações EF Core, features avançadas). Contexto, convenções do front (design system) e decisões de backend estão em `CLAUDE.md`; auditorias históricas em `docs/`.

---

## 🏗️ Arquitetura do Sistema

O projeto é dividido em três componentes principais:

```mermaid
graph TD
    A[Frontend Web/Mobile - Capacitor/React] -->|API REST & SignalR| B[Backend API - C# .NET 10]
    C[Painel System Admin - React] -->|API REST| B
    B -->|Persistência de Dados| D[(PostgreSQL + EF Core)]
    B -->|Cache Distribuído| G[(Redis)]
    B -->|Integração de Issues| E[GitHub API]
    B -->|OCR & IA| F[Gemini API]
```

1. **`backend/`**: API REST desenvolvida em C# .NET 10 com arquitetura CQRS caseiro (MediatorBus). Utiliza **PostgreSQL** com Entity Framework Core para persistência relacional, **Redis** (`IDistributedCache`) para cache distribuído de permissões/sessão (resiliente — degrada para o banco se o Redis cair), SignalR para sincronização em tempo real, FluentValidation para validação de requisições, policies de rate limiting para segurança, e integração com GitHub API e Gemini (OCR, geração de planos de refeição com IA).

2. **`frontend/`**: Aplicativo móvel e web desenvolvido em React, TypeScript e TailwindCSS. Utiliza Capacitor para empacotamento nativo em dispositivos móveis (Android/iOS). Suporta sincronização offline via IndexedDB.

3. **`system-admin/`**: Painel administrativo web exclusivo para administradores do sistema (`SystemAdmin`). Permite monitorar logs em tempo real, gerenciar usuários e famílias, visualizar timeline de issues no GitHub e reportar bugs diretamente para o repositório.

---

## ⚡ Como Executar a Aplicação (Docker Compose)

A maneira mais rápida e fácil de rodar o ecossistema completo do HomeSync é utilizando o Docker Compose:

### Pré-requisitos
- Docker instalado em sua máquina.
- Docker Compose habilitado.

### Executando o projeto
No diretório raiz (onde está o arquivo `docker-compose.yml`), execute:

```bash
docker compose up -d --build
```

Isso iniciará:
- Um contêiner **PostgreSQL** exposto na porta `5432`.
- Um contêiner **Redis** (cache distribuído) exposto na porta `6379`, protegido por senha.
- A API do **Backend** exposta na porta `5000` (mapeada internamente para a porta 8080 do contêiner).
- O **Frontend** principal rodando sob um servidor Nginx exposto na porta `3000`.
- O **Painel System Admin** (Nginx) exposto na porta `3001`.

> Para testar apenas o app mobile (sem a versão web), suba só o essencial e economize RAM: `docker compose up -d db redis backend`.

---

## 🛠️ Configuração de Variáveis de Ambiente & Chaves

As configurações principais da API do backend podem ser definidas via arquivo `backend/appsettings.json` (não incluído no repositório por questões de segurança) ou via variáveis de ambiente no `docker-compose.yml`.

> ⚠️ **Segurança:** `backend/appsettings.json` NÃO está versionado. Use `backend/appsettings.example.json` como template para criar o arquivo local com suas credenciais reais.

### Chaves Necessárias para o Sistema

| Variável (appsettings.json) | Variável de Ambiente | Descrição | Obrigatório |
| :--- | :--- | :--- | :--- |
| `ConnectionStrings:DefaultConnection` | `ConnectionStrings__DefaultConnection` | Connection string do PostgreSQL | ✅ Sim |
| `ConnectionStrings:Redis` | `ConnectionStrings__Redis` | Connection string do Redis (`host:porta,password=...`). Sem ela, o cache cai para memória (só dev) | ❌ Opcional (recomendado em prod multi-instância) |
| `REDIS_PASSWORD` (.env) | — | Senha do Redis usada pelo `docker-compose.yml` (default dev: `homesync_redis_dev`) | ❌ Opcional (defina em prod) |
| `Jwt:Secret` | `Jwt__Secret` | Chave secreta (mín. 32 caracteres) para assinatura de Tokens JWT | ✅ Sim |
| `Google:ApiKey` | `Google__ApiKey` | Chave de API do Google Gemini para OCR de recibos e nutrição | ❌ Opcional (nécessária para OCR) |
| `GitHub:Token` | `GitHub__Token` | Personal Access Token (PAT) com escopo `repo` para criar issues | ❌ Opcional (necessária para "Reportar Bug") |
| `GitHub:Owner` | `GitHub__Owner` | Proprietário/Organização do repositório no GitHub | ❌ Opcional |
| `GitHub:Repo` | `GitHub__Repo` | Nome do repositório correspondente no GitHub | ❌ Opcional |
| `AdminSeed:Email` | `AdminSeed__Email` | E-mail do usuário admin inicial (seed) | ❌ Opcional (dev apenas) |
| `AdminSeed:Password` | `AdminSeed__Password` | Senha do usuário admin inicial (seed) | ❌ Opcional (dev apenas) |
| `SuperAdminEmails` | `SuperAdminEmails__0` | Lista de e-mails com role SystemAdmin no primeiro acesso | ✅ Sim (padrão: `admin@homesync.com`) |

### Exemplo de `appsettings.json`

Copie `appsettings.example.json` e preencha com suas credenciais:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Database=HomeSyncDb;Username=postgres;Password=SENHA_AQUI"
  },
  "Jwt": {
    "Secret": "MinimoDe32CaracteresParaHmacSha256AqUi!"
  },
  "Google": {
    "ApiKey": "AIzaSy..."
  },
  "GitHub": {
    "Token": "ghp_...",
    "Owner": "seu-usuario-github",
    "Repo": "HomeSync"
  },
  "AdminSeed": {
    "Email": "admin@seudominio.com",
    "Password": "SenhaForteDoAdmin123!"
  },
  "SuperAdminEmails": ["admin@homesync.com"]
}
```

---

## 🔒 Segurança

### Implementado (todas as fases concluídas)

- ✅ **Credenciais removidas do repositório:** `appsettings.json` não é mais versionado; use `appsettings.example.json` como template.
- ✅ **IDOR corrigido:** Endpoints de família, perfil e itens validam pertencimento via `OwnerId` em `UserProfile`.
- ✅ **JWT endurecido:** PBKDF2-SHA256 600k iterações, issuer/audience, expiração 1h + refresh token.
- ✅ **EF Core Migrations:** `InitialCreate` + `MigrateAsync` no startup.
- ✅ **2FA TOTP** para SystemAdmin (Otp.NET).
- ✅ **Recuperação de senha** real via e-mail (MailKit).
- ✅ **Push notifications** de validade da dispensa (Capacitor + Web Notification API).
- ✅ **AuthContext** no frontend (eliminado prop-drilling de auth).
- ✅ **SignalR** via `accessTokenFactory` (token não exposto em query string).
- ✅ **Cache distribuído (Redis)** com `requirepass`; cache de permissões resiliente (fail-open) e invalidado em toda mutação de papel/família.

---

## 💻 Desenvolvimento Local

Se você preferir rodar cada subprojeto de forma independente em ambiente de desenvolvimento:

### 1. Backend API
Certifique-se de ter o [.NET SDK 10](https://dotnet.microsoft.com/download/dotnet/10.0) instalado.
```bash
cd backend
dotnet restore
dotnet run
```
* A API rodará em modo local por padrão em `http://localhost:5046` ou `https://localhost:7196`.

### 2. Frontend Aplicativo
Certifique-se de ter o [Node.js](https://nodejs.org/) instalado.
```bash
cd frontend
npm install
npm run dev
```
* O aplicativo estará acessível em `http://localhost:5173`.
* Para gerar a build nativa mobile com o Capacitor:
  ```bash
  npm run build
  npx cap sync
  ```

### 3. Painel Administrativo (System Admin)
```bash
cd system-admin
npm install
npm run dev
```
* O painel administrativo estará acessível em `http://localhost:5173` (ou porta alternativa se a 5173 estiver ocupada).
* Para logar no painel, o usuário deve possuir a role `SystemAdmin` no banco de dados PostgreSQL.

---

## 📂 Documentação de Endpoints da API

Todos os endpoints estão documentados e expostos através do **Scalar API Reference** na rota `/scalar/v1` da API (ex: `http://localhost:5000/scalar/v1` em execução Docker).

Abaixo estão listados todos os endpoints da API estruturados por componente:

### 1. Autenticação e Família (`api/v1/auth`)
* **`POST /api/v1/auth/login`**: Realiza autenticação do usuário. Retorna o usuário (com suas permissões e role) e o token JWT correspondente.
* **`POST /api/v1/auth/register`**: Registra uma nova conta de usuário.
* **`POST /api/v1/auth/create-family`**: Cria um novo grupo familiar e define o usuário criador como `FamilyAdmin` (retorna o código exclusivo de convite da família).
* **`POST /api/v1/auth/join-family`**: Adiciona o usuário a uma família existente informando o código de convite.
* **`PUT /api/v1/auth/change-password`**: Altera a senha do usuário autenticado.
* **`DELETE /api/v1/auth/delete-account`**: Exclui permanentemente a conta do usuário logado.
* **`GET /api/v1/auth/users`** *(Apenas SystemAdmin)*: Lista todos os usuários cadastrados no sistema.
* **`DELETE /api/v1/auth/users/{id}`** *(Apenas SystemAdmin)*: Exclui permanentemente o cadastro de um usuário específico.
* **`GET /api/v1/auth/families`** *(Apenas SystemAdmin)*: Lista todas as famílias cadastradas no banco de dados.
* **`PUT /api/v1/auth/update-member-role/{id}`**: Modifica a role e as abas permitidas no aplicativo para um integrante da família (ou usuário geral).

### 2. Despensa (`api/v1/pantry`)
* **`GET /api/v1/pantry`**: Retorna todos os itens disponíveis na despensa da família.
* **`GET /api/v1/pantry/{id}`**: Retorna detalhes de um item de despensa específico.
* **`GET /api/v1/pantry/expiring`**: Filtra itens da despensa próximos da data de vencimento.
* **`POST /api/v1/pantry`**: Cria e adiciona um novo item à despensa.
* **`PUT /api/v1/pantry/{id}`**: Atualiza dados de um item de despensa.
* **`PATCH /api/v1/pantry/{id}/deduct`**: Deduz uma quantidade específica de um item da despensa.
* **`DELETE /api/v1/pantry/{id}`**: Remove um item de despensa por ID.
* **`POST /api/v1/pantry/parse-product-ocr`**: Processa imagem de tabela nutricional de um produto via OCR (Gemini) e retorna macros consolidadas.

### 3. Receitas (`api/v1/recipes`)
* **`GET /api/v1/recipes`**: Retorna a listagem de receitas.
* **`GET /api/v1/recipes/{id}`**: Retorna os detalhes (ingredientes e passo a passo) de uma receita.
* **`GET /api/v1/recipes/search`**: Pesquisa receitas por texto.
* **`GET /api/v1/recipes/category/{category}`**: Filtra receitas por categoria culinária.
* **`GET /api/v1/recipes/tags`**: Filtra receitas por tags associadas.
* **`GET /api/v1/recipes/available`**: Filtra receitas que podem ser cozinhadas cruzando os ingredientes necessários com o inventário atual da despensa.
* **`POST /api/v1/recipes`**: Cria e adiciona uma nova receita.
* **`PUT /api/v1/recipes/{id}`**: Atualiza informações de uma receita.
* **`DELETE /api/v1/recipes/{id}`**: Exclui uma receita.
* **`POST /api/v1/recipes/{id}/cook`**: Executa a preparação de uma receita, deduzindo os ingredientes correspondentes na despensa, emitindo alerta SignalR e gravando logs de auditoria da família.

### 4. Dieta e Plano Alimentar (`api/v1/diet`)
* **`GET /api/v1/diet/{date}`**: Retorna as refeições ingeridas e metas diárias de macronutrientes de uma data.
* **`GET /api/v1/diet/range`**: Retorna os diários de dieta compreendidos num intervalo de datas (usado para gráficos históricos).
* **`POST /api/v1/diet/{date}/entries`**: Adiciona uma nova entrada (receita cozinhada ou produto avulso) ao histórico de consumo de um dia.
* **`PUT /api/v1/diet`**: Atualiza as metas de dieta diária.
* **`DELETE /api/v1/diet/{id}`**: Remove um diário de dieta específico.
* **`GET /api/v1/diet/plan/{weekStart}`**: Retorna o plano alimentar semanal para a data de início especificada.
* **`POST /api/v1/diet/plan/{weekStart}/generate-ai`**: Cria um plano semanal inteligente utilizando inteligência artificial (Gemini) com base nos itens da despensa e receitas cadastradas.
* **`PUT /api/v1/diet/plan`**: Cria ou substitui manualmente um plano alimentar semanal.
* **`DELETE /api/v1/diet/plan/{id}`**: Exclui um plano alimentar semanal por ID.
* **`GET /api/v1/diet/plan/{weekStart}/shopping-list`**: Gera e estima a lista de compras para a semana, calculando a diferença entre os ingredientes requeridos no plano de refeições e a despensa em estoque, e projetando custos estimados.

### 5. Lista de Compras (`api/v1/shopping`)
* **`GET /api/v1/shopping`**: Retorna os itens ativos na lista de compras.
* **`POST /api/v1/shopping`**: Adiciona um item à lista de compras.
* **`POST /api/v1/shopping/batch`**: Adiciona múltiplos itens de compras em lote (utilizado na importação de lista).
* **`PUT /api/v1/shopping/{id}`**: Edita um item de compra (nome, quantidade, preço, categoria).
* **`PATCH /api/v1/shopping/{id}/check`**: Marca/desmarca um item como comprado sem tocar nos demais campos (usado pelo modo compras).
* **`DELETE /api/v1/shopping/{id}`**: Exclui um item da lista de compras.
* **`POST /api/v1/shopping/finish`**: Finaliza a compra do escopo: abastece a dispensa com os marcados, grava o registro de compra e remove os marcados da lista.
* **`GET /api/v1/shopping/suggested-price`**: Retorna o último preço praticado para um produto baseado no histórico de compras.
* **`GET /api/v1/shopping/suggestions`** e **`GET /api/v1/shopping/smart-suggestions`**: Autocompletar de nomes e sugestões de recompra por frequência/recência.
* **`GET /api/v1/shopping/expenses`** e **`GET /api/v1/shopping/expenses/monthly`**: Gastos do período (a partir dos registros de compra) e série mensal para o gráfico.
* **`GET /api/v1/shopping/purchases`**: Registros de compra concluídos no período (aba Compras Realizadas).
* **`POST /api/v1/shopping/purchases`**: Registra uma compra fora da lista (nota fiscal/OCR ou manual): abastece a dispensa e grava o registro na mesma transação.
* **`PUT /api/v1/shopping/purchases/{id}/items`**: Conciliação com a nota: substitui as linhas do registro e ajusta a dispensa pela diferença.
* **`DELETE /api/v1/shopping/completed`**: Remove em lote todos os itens que já foram marcados como comprados.
* **`GET /api/v1/shopping/family/logs`**: Retorna o log de atividades recentes e auditoria dos familiares (restrito à própria família via `[FamilyAccessFilter]`).
* **`POST /api/v1/shopping/parse-receipt-ocr`**: Analisa a imagem de um cupom fiscal via OCR (Gemini), extrai produtos e preços e calcula o total gasto de forma inteligente.

### 6. Sistema e Auditoria (`api/v1/logs`)
* **`POST /api/v1/logs/client`**: Recebe e armazena relatórios de erro e logs de travamento/crash vindos das aplicações cliente. Rate-limitado para evitar abuso.
* **`GET /api/v1/logs`** *(Apenas SystemAdmin)*: Retorna logs de auditoria do sistema com filtragem e paginação avançada.
* **`DELETE /api/v1/logs`** *(Apenas SystemAdmin)*: Limpa todo o histórico de logs do banco de dados.
* **`POST /api/v1/logs/report-bug`** *(Apenas SystemAdmin)*: Cria e publica uma issue diretamente no repositório GitHub configurado, aplicando auto-labeling de severidade e origem, com sanitização de PII (e-mail e UserId).

### 7. Perfis (`api/v1/auth`)
* **`GET /api/v1/auth/profiles`**: Retorna todos os perfis do usuário autenticado (filtrados por `OwnerId` para garantir segurança).
* **`POST /api/v1/auth/profiles`**: Cria um novo perfil de usuário ou família.
* **`DELETE /api/v1/auth/profiles/{id}`**: Exclui um perfil.

> **Nota sobre segurança:** A validação de `X-Active-Profile-Id` é realizada no `PermissionMiddleware` — o perfil solicitado deve pertencer ao usuário/família autenticada (validação contra `UserProfile.OwnerId`).

---

## ⚖️ Padrão de Unidades e Nutrição

Todo o ecossistema HomeSync segue um padrão rigoroso e unificado para o armazenamento e cálculo de macronutrientes, a fim de garantir consistência entre receitas, listas de compras e metas dietéticas.

### Base Canônica
- **Sólidos**: O sistema armazena macronutrientes e calorias **sempre em base de 100g**.
- **Líquidos**: O sistema armazena macronutrientes e calorias **sempre em base de 100ml**.
- **Sódio**: Armazenado e trafegado sempre em **miligramas (mg)**.

> **Importante:** O **Catálogo Global** e o repositório nutricional centralizado (incluindo o crowdsourcing) gravam as proporções estritamente nessas bases canônicas. É responsabilidade do Frontend apresentar conversores baseados nas porções (ex: "Fatia de 30g") para consumo humano.

### Tabela de Conversões Suportada
O `UnitConverterService` implementa as seguintes regras matemáticas seguras:
- **Líquidos:** `1 L = 1000 ml`
- **Sólidos (Massa):** `1 kg = 1000 g`
- As conversões cruzadas só são autorizadas em densidades conhecidas (ex: `1 copo` -> ml -> peso específico do ingrediente).

---

## 🏛️ Padrões de Arquitetura

### CQRS (Command Query Responsibility Segregation)

O backend implementa CQRS com um `MediatorBus` caseiro:

- **Commands:** Modelos que alteram estado (Create, Update, Delete). Implementam `ICommand<TResult>`.
- **Queries:** Modelos que lêem estado sem efeitos colaterais. Implementam `IQuery<TResult>`.
- **Handlers:** Localizados em `backend/Features/{Feature}/{FeatureName}Commands.cs` e `{FeatureName}Queries.cs`.

Exemplo:
```csharp
// Command — alterar estado
public class CreateProfileCommand : ICommand<UserProfile>
{
    public UserProfile Profile { get; set; }
}

// Query — ler estado
public class GetAllProfilesQuery : IQuery<List<UserProfile>> { }
```

Handlers são auto-registrados no DI via reflection em `Program.cs` (linhas 50–78).

### Validação e Autorização

- **FluentValidation:** Validação de DTOs em cada comando.
- **PermissionMiddleware:** Valida `AllowedTabs` por usuário e perfil ativo; valida `X-Active-Profile-Id` contra `UserProfile.OwnerId`.
- **Ownership Scoping:** Queries e handlers injetam `IUserContext` para filtrar dados por `FamilyId ?? UserId`.

### Segurança

- **JWT Bearer:** Token com claims `sub` (UserId), `family_id`, `role`. Expiração 1h com refresh token (7 dias).
- **Password Hashing:** PBKDF2-SHA256 com 600.000 iterações.
- **Rate Limiting:** Aplicado globalmente e especificamente em `/logs/client`.

### Data Access

- **Entity Framework Core:** Todos os modelos em `backend/Models/` são entidades EF Core.
- **Repository Pattern:** `IRepository<T>` abstrai acesso a dados; `SqlRepository<T>` implementa com LINQ.
- **EF Core Migrations:** `InitialCreate` migration executada via `MigrateAsync()` no startup.

---

## 📚 Estrutura de Pastas

```
HomeSync/
├── backend/
│   ├── Controllers/           # Orquestração de requisições HTTP
│   ├── Features/              # Lógica de negócio por feature (CQRS)
│   │   ├── Auth/
│   │   ├── Pantry/
│   │   ├── Recipes/
│   │   ├── Diet/
│   │   └── Shopping/
│   ├── Models/                # Entidades EF Core
│   ├── Repositories/          # Data access
│   ├── Middleware/            # PermissionMiddleware, etc.
│   ├── Services/              # Serviços (UserContext, TokenService, etc.)
│   ├── Exceptions/            # Exceções customizadas
│   ├── DTOs/                  # Request/Response DTOs
│   ├── Program.cs             # Configuração de DI e pipeline
│   └── appsettings.example.json  # Template de configuração
├── frontend/
│   ├── src/
│   │   ├── pages/             # React pages
│   │   ├── components/        # React components
│   │   ├── services/          # API client, logger
│   │   ├── styles/            # TailwindCSS
│   │   └── App.tsx
│   └── package.json
├── system-admin/              # Painel administrativo (React)
├── tools/                     # Utilitários de dev one-off (ver tools/README.md)
├── docs/                      # Auditorias e planos históricos
├── docker-compose.yml         # Orquestração de serviços
├── CLAUDE.md                  # Contexto, convenções do front e decisões de backend
├── COMO_EXECUTAR.md           # Guia de execução
└── README.md                  # Este arquivo
```

---

## 🤝 Contribuindo

1. Leia `CLAUDE.md`: convenções do design system do front (Dialog, FormField, ActionRow, NumberInput, tokens) e decisões do fluxo de compras.
2. Siga os padrões CQRS e Repository no backend.
3. Use FluentValidation para validar requisições.
4. Adicione ownership checks (injetar `IUserContext` e comparar contra `FamilyId ?? UserId`).
5. Teste endpoints com [Scalar API Reference](http://localhost:5000/scalar/v1) em desenvolvimento.

---

## 📝 Licença

MIT
