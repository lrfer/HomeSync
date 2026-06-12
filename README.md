# ⚜️ HomeSync

O **HomeSync** é uma plataforma moderna e integrada de gestão residencial voltada para famílias. O ecossistema permite organizar rotinas diárias, planejar refeições (receitas e dietas), controlar a despensa de alimentos, gerenciar listas de compras coletivas e monitorar a integridade geral do sistema através de um painel de administração integrado.

---

## 🏗️ Arquitetura do Sistema

O projeto é dividido em três componentes principais:

```mermaid
graph TD
    A[Frontend Web/Mobile - Capacitor/React] -->|API REST & SignalR| B[Backend API - C# .NET 8]
    C[Painel System Admin - React] -->|API REST| B
    B -->|Persistência de Dados| D[(MongoDB)]
    B -->|Integração de Issues| E[GitHub API]
```

1. **`backend/`**: API REST desenvolvida em C# .NET 8. Utiliza MongoDB como banco de dados NoSQL para alta escalabilidade e flexibilidade de documentos, SignalR para comunicação em tempo real, políticas de rate limiting para segurança, e integração direta com a API do GitHub.
2. **`frontend/`**: Aplicativo móvel e web desenvolvido em React, TypeScript e TailwindCSS. Utiliza Capacitor para empacotamento nativo em dispositivos móveis (Android/iOS).
3. **`system-admin/`**: Painel administrativo web exclusivo para administradores do sistema (`SystemAdmin`). Permite monitorar logs em tempo real, gerenciar permissões de usuários por família, gerenciar bancos de dados brutos de forma visual e reportar bugs diretamente para o repositório do GitHub.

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
- Um contêiner **MongoDB** exposto na porta `27017`.
- A API do **Backend** exposta na porta `5000` (mapeada internamente para a porta 8080 do contêiner).
- O **Frontend** principal rodando sob um servidor Nginx exposto na porta `3000`.

---

## 🛠️ Configuração de Variáveis de Ambiente & Chaves

As configurações principais da API do backend podem ser definidas via arquivo `backend/appsettings.json` ou via variáveis de ambiente no `docker-compose.yml`.

### Chaves Necessárias para o Sistema

| Variável (appsettings.json) | Variável de Ambiente | Descrição | Valor Padrão / Exemplo |
| :--- | :--- | :--- | :--- |
| `MongoDb:ConnectionString` | `MongoDb__ConnectionString` | Connection string do MongoDB | `mongodb://db:27017` (Docker) ou `mongodb://localhost:27017` (Local) |
| `MongoDb:DatabaseName` | `MongoDb__DatabaseName` | Nome do banco de dados no MongoDB | `HomeSyncDb` |
| `Jwt:Secret` | `Jwt__Secret` | Chave secreta de criptografia e assinatura de Tokens JWT | `SuperSecretKeyForHomeSyncDevelopmentPhaseOnly2026!` (min 256 bits) |
| `Google:ApiKey` | `Google__ApiKey` | Chave de API do Google Gemini para OCR e inteligência artificial | *Sua chave de API do Gemini* |
| `GitHub:Token` | `GitHub__Token` | Personal Access Token (PAT) com escopo `repo` para registrar issues | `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` |
| `GitHub:Owner` | `GitHub__Owner` | Proprietário/Organização do repositório no GitHub | `lrfer` |
| `GitHub:Repo` | `GitHub__Repo` | Nome do repositório correspondente no GitHub | `HomeSync` |

---

## 💻 Desenvolvimento Local

Se você preferir rodar cada subprojeto de forma independente em ambiente de desenvolvimento:

### 1. Backend API
Certifique-se de ter o [.NET SDK 8](https://dotnet.microsoft.com/download/dotnet/8.0) instalado.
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
* Para logar no painel, o usuário deve possuir a role `SystemAdmin` na base do MongoDB.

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
* **`PUT /api/v1/shopping/{id}`**: Edita um item de compra (marca como comprado/recebido ou desmarca).
* **`DELETE /api/v1/shopping/{id}`**: Exclui um item da lista de compras.
* **`GET /api/v1/shopping/last-price`**: Retorna o último preço praticado para um produto baseado no histórico de compras.
* **`GET /api/v1/shopping/expenses`**: Consolida as compras feitas num período para fins de controle de gastos.
* **`DELETE /api/v1/shopping/completed`**: Remove em lote todos os itens que já foram marcados como comprados.
* **`GET /api/v1/shopping/family-logs`**: Retorna o log de atividades recentes e auditoria dos familiares.
* **`POST /api/v1/shopping/parse-receipt-ocr`**: Analisa a imagem de um cupom fiscal via OCR (Gemini), extrai produtos e preços e calcula o total gasto de forma inteligente.

### 6. Sistema e Auditoria (`api/v1/logs`)
* **`POST /api/v1/logs/client`**: Recebe e armazena relatórios de erro e logs de travamento/crash vindos das aplicações cliente.
* **`GET /api/v1/logs`** *(Apenas SystemAdmin)*: Retorna logs de auditoria do sistema com filtragem e paginação avançada.
* **`DELETE /api/v1/logs`** *(Apenas SystemAdmin)*: Limpa todo o histórico de logs do banco de dados.
* **`GET /api/v1/logs/db-stats`** *(Apenas SystemAdmin)*: Retorna o uso de disco das coleções no MongoDB e sinaliza alertas se exceder 80% do limite.
* **`POST /api/v1/logs/report-bug`** *(Apenas SystemAdmin)*: Cria e publica uma issue diretamente no repositório GitHub configurado, aplicando auto-labeling de severidade e origem, além de extrair e formatar Inner Exceptions de logs.
* **`GET /api/v1/logs/db-collections`** *(Apenas SystemAdmin)*: Lista todas as tabelas/coleções do MongoDB visualmente.
* **`GET /api/v1/logs/db-collections/{collectionName}`** *(Apenas SystemAdmin)*: Inspeciona e retorna todos os documentos (JSON/BSON) contidos em uma tabela do MongoDB de forma dinâmica.

### 7. Carga Inicial (`api/v1/seed`)
* **`POST /api/v1/seed`**: Popula o banco de dados MongoDB com uma massa de dados mockados (receitas, dispensa, meta de dieta e diários de refeição) para fins de teste imediato da aplicação.
