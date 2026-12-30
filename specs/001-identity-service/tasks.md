---

description: "Tarefas de implementação do serviço de identidade da Conexão Solidária"
---

# Tasks: Serviço de Identidade da Conexão Solidária

**Input**: Design documents from `/specs/001-identity-service/`

**Prerequisites**: plan.md (required), spec.md (required for user stories), research.md, data-model.md, contracts/

**Tests**: obrigatórios (constitution, B-IV). Cada tarefa é uma fatia vertical: traz os seus testes e termina com a suíte inteira passando. As regras comuns a todas as tarefas estão em [Notes](#notes).

**Organization**: Tasks are grouped by user story to enable independent implementation and testing of each story.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies)
- **[Story]**: Which user story this task belongs to (e.g., US1, US2, US3)
- Include exact file paths in descriptions

## Path Conventions

- Código em `src/Solidaria.Identity.<Camada>/` e testes em `tests/`, conforme a estrutura do [plan.md](./plan.md)
- Os caminhos são relativos à raiz do repositório

---

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: solução, padrão de código, hook e CI

- [X] T001 Criar a solução com um teste passando em cada projeto de teste. `global.json` fixa o SDK `10.0.200` com `rollForward` `latestFeature`, sem `test.runner`. `Solidaria.Identity.slnx` reúne `src/Solidaria.Identity.Domain/Solidaria.Identity.Domain.csproj`, `src/Solidaria.Identity.Application/Solidaria.Identity.Application.csproj`, `src/Solidaria.Identity.Infrastructure/Solidaria.Identity.Infrastructure.csproj`, `src/Solidaria.Identity.Api/Solidaria.Identity.Api.csproj` (com `InvariantGlobalization`, `UserSecretsId` e um `Program.cs` mínimo), `tests/Solidaria.Identity.UnitTests/Solidaria.Identity.UnitTests.csproj` (referencia Infrastructure) e `tests/Solidaria.Identity.IntegrationTests/Solidaria.Identity.IntegrationTests.csproj` (referencia Api), em `net10.0`, com as referências entre camadas da constitution (B-I) e os pacotes do R12 do research.md. Testes: `tests/Solidaria.Identity.UnitTests/Arquitetura/DependenciasEntreCamadasTests.cs` confere que o assembly Domain só referencia a biblioteca do .NET, e `tests/Solidaria.Identity.IntegrationTests/Suporte/PostgresFixtureTests.cs` confere que `tests/Solidaria.Identity.IntegrationTests/Suporte/PostgresFixture.cs` sobe um `postgres:17-alpine` e cria bancos vazios de nomes diferentes. O container é compartilhado por uma collection fixture, em `tests/Solidaria.Identity.IntegrationTests/Suporte/PostgresCollection.cs`
- [X] T002 Ajustar o padrão de código existente, sem mudar mais nada nele. Em `.editorconfig`, pôr `[*.cs]` logo antes das regras do bloco "Analyzer enforcement", acrescentar a esse bloco a linha `dotnet_diagnostic.IDE0058.severity = none` e remover a seção final do Reqnroll. Em `.gitattributes`, remover a linha `*.feature` e o bloco `*.feature.cs` com o seu comentário. Em `Directory.Build.props`, acrescentar `Nullable`, `GenerateDocumentationFile` e `<NoWarn>$(NoWarn);CS1591</NoWarn>`. Corrigir o código já criado em `src/` e `tests/` que as regras passarem a acusar (depends on T001)
- [X] T003 Ativar o hook de pre-commit. Criar `.config/dotnet-tools.json` com `dotnet new tool-manifest -o .config` (sem o `-o`, o SDK 10 cria o arquivo na raiz) e instalar `csharpier` 1.4.3, `husky` 0.9.2 e `dotnet-ef` 10.0.16. Depois de `dotnet husky install`, `.husky/pre-commit` chama `dotnet husky run`, e `.husky/task-runner.json` executa `dotnet csharpier check .`, `dotnet format style --verify-no-changes` e `dotnet build`, sem a tarefa de exemplo do Husky (depends on T002)
- [X] T004 Criar `.github/workflows/ci.yml`: um job em `ubuntu-latest`, em todo push e pull request, com `actions/checkout@v7`, `actions/setup-dotnet@v6` lendo o `global.json`, `dotnet tool restore`, as mesmas checagens do hook e `dotnet test` (depends on T003)

**Checkpoint**: a solução compila sem warnings, há um teste passando em cada projeto de teste e o hook está ativo

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: domínio, persistência, subida do serviço, erros, autorização negada por padrão e observabilidade

**⚠️ CRITICAL**: No user story work can begin until this phase is complete

- [ ] T005 Criar os value objects `NomeCompleto.cs`, `Email.cs`, `Cpf.cs` e `Senha.cs` em `src/Solidaria.Identity.Domain/Usuarios/`, com as regras de data-model.md para `Usuario.Nome`, `Usuario.Email` e `Usuario.Cpf` e as de `Senha`, e as exceções `DomainException.cs`, `ConflitoException.cs` e `NaoAutenticadoException.cs` em `src/Solidaria.Identity.Domain/Excecoes/`, as duas últimas derivadas da primeira. `Reconstituir` existe em todos menos em `Senha`. Testes em `tests/Solidaria.Identity.UnitTests/Usuarios/NomeCompletoTests.cs`, `tests/Solidaria.Identity.UnitTests/Usuarios/EmailTests.cs`, `tests/Solidaria.Identity.UnitTests/Usuarios/CpfTests.cs` e `tests/Solidaria.Identity.UnitTests/Usuarios/SenhaTests.cs`: cada regra e cada limite, a normalização, os casos de borda da spec e `ToString()` igual a `***` em `Email`, `Cpf` e `Senha` (depends on T002)
- [ ] T006 Criar a entidade `src/Solidaria.Identity.Domain/Usuarios/Usuario.cs`, com `CriarDoador` e `CriarGestorOng`, e o enum `src/Solidaria.Identity.Domain/Usuarios/Perfil.cs`, conforme `Usuario.Id`, `Usuario.Nome`, `Usuario.Email`, `Usuario.Cpf`, `Usuario.SenhaHash` e `Usuario.Perfil` em data-model.md. Testes em `tests/Solidaria.Identity.UnitTests/Usuarios/UsuarioTests.cs`: perfil e CPF de cada fábrica e `Id` diferente a cada criação (depends on T005)
- [ ] T007 Criar o esquema do banco: `src/Solidaria.Identity.Infrastructure/Persistencia/IdentityDbContext.cs`, `src/Solidaria.Identity.Infrastructure/Persistencia/UsuarioConfiguration.cs` e a migration `Inicial` em `src/Solidaria.Identity.Infrastructure/Persistencia/Migrations/`, conforme a tabela `usuarios` e os campos `Usuario.Id`, `Usuario.Nome`, `Usuario.Email`, `Usuario.Cpf`, `Usuario.SenhaHash` e `Usuario.Perfil` em data-model.md. `src/Solidaria.Identity.Infrastructure/DependencyInjection.cs` expõe `AddInfrastructure`, chamado em `src/Solidaria.Identity.Api/Program.cs`, com o contexto e as opções `src/Solidaria.Identity.Infrastructure/Configuracao/BancoOptions.cs` e `src/Solidaria.Identity.Infrastructure/Configuracao/BancoOptionsValidator.cs`, validadas na subida. Gerar a migration com um valor fictício de `Banco__ConnectionString` só no terminal. Testes: `tests/Solidaria.Identity.UnitTests/Configuracao/BancoOptionsValidatorTests.cs` recusa connection string ausente ou malformada, citando a chave sem o valor; `tests/Solidaria.Identity.IntegrationTests/Persistencia/EsquemaDoBancoTests.cs` confere por SQL os dois índices únicos, a check constraint e vários gestores com `cpf` nulo (depends on T003, T006)
- [ ] T008 Criar o repositório e a unidade de trabalho: `src/Solidaria.Identity.Domain/Usuarios/IUsuarioRepository.cs` (`ExisteAsync` por email ou CPF em uma só consulta, `ObterPorEmailAsync` e `Adicionar`), `src/Solidaria.Identity.Application/Abstracoes/IUnitOfWork.cs`, `src/Solidaria.Identity.Infrastructure/Persistencia/UsuarioRepository.cs` e o `SaveChangesAsync` de `src/Solidaria.Identity.Infrastructure/Persistencia/IdentityDbContext.cs`, que traduz `23505` em `ConflitoException` com o texto do contracts/openapi.yaml, guardado em um só lugar no Domain. Registrar em `src/Solidaria.Identity.Infrastructure/DependencyInjection.cs`. Testes em `tests/Solidaria.Identity.IntegrationTests/Persistencia/UsuarioRepositoryTests.cs`, com as três consultas nos dois perfis, e `tests/Solidaria.Identity.IntegrationTests/Persistencia/UnidadeDeTrabalhoTests.cs`, com email e CPF repetidos (depends on T007)
- [ ] T009 Preparar o banco na subida: `src/Solidaria.Identity.Infrastructure/Inicializacao/PreparadorDoBanco.cs` aplica as migrations ou falha se houver pendentes, conforme `Banco:AplicarMigrationsNaSubida`, e `src/Solidaria.Identity.Infrastructure/Inicializacao/InicializacaoHostedService.cs` o chama antes de a porta abrir. Criar o suporte aos testes, já com todas as variáveis do contracts/execucao.md preenchidas com valores válidos e sobrescrevíveis: `tests/Solidaria.Identity.IntegrationTests/Suporte/ApiFactory.cs` (a API em memória, com opção de outra instância no mesmo banco e com a mesma chave) e `tests/Solidaria.Identity.IntegrationTests/Suporte/ProcessoDaApi.cs` (executa a DLL da Api com argumentos, variáveis e limite de tempo, e devolve código de saída e saída de texto). Testes em `tests/Solidaria.Identity.IntegrationTests/Inicializacao/InicializacaoDoBancoTests.cs`: opção ligada, também com duas instâncias juntas em um banco vazio; opção desligada com migration pendente, banco fora do ar e connection string ausente terminam com código diferente de zero, sem abrir a porta. Cada caso confere também o texto da causa, porque o código sozinho não distingue a falha esperada de outra qualquer (depends on T007)
- [ ] T010 Implementar o modo `migrate` em `src/Solidaria.Identity.Api/Program.cs`, que aplica as migrations e termina sem exigir outra configuração. Testes em `tests/Solidaria.Identity.IntegrationTests/Inicializacao/ModoMigrateTests.cs`: código 0 só com `Banco__ConnectionString`, também na segunda execução, e código diferente de zero com o banco fora do ar, com a causa na mensagem e sem a senha (depends on T009)
- [ ] T011 Padronizar os erros em Problem Details: `src/Solidaria.Identity.Api/Erros/DomainExceptionHandler.cs` traduz as exceções de domínio, e `src/Solidaria.Identity.Api/Program.cs` configura os controllers, a validação da borda do R4 do research.md e a remoção do `traceId`. Testes com um controller que só existe em `tests/Solidaria.Identity.IntegrationTests/Erros/ControllerDeTeste.cs`, já com `[AllowAnonymous]`: `tests/Solidaria.Identity.IntegrationTests/Erros/TratamentoDeErrosTests.cs` confere 400, 401, 409 e 500 genérico, com os títulos do contracts/openapi.yaml e sem a mensagem interna no 500; `tests/Solidaria.Identity.IntegrationTests/Erros/ValidacaoDaBordaTests.cs` confere todos os campos com erro juntos, com os nomes do JSON, e JSON malformado sem repetir o conteúdo (depends on T010)
- [ ] T012 Negar acesso por padrão em `src/Solidaria.Identity.Api/Program.cs`, com `JwtBearer`, `MapInboundClaims = false` e a fallback policy que exige usuário autenticado. A chave de validação entra na User Story 3. Teste em `tests/Solidaria.Identity.IntegrationTests/Seguranca/AutorizacaoPadraoTests.cs`: rota inexistente sem token devolve 401 (depends on T011)
- [ ] T013 Configurar a observabilidade do R11 do research.md em `src/Solidaria.Identity.Api/Program.cs` e `src/Solidaria.Identity.Api/appsettings.json`: Serilog em JSON no stdout, por `AddSerilog` e sem `CreateBootstrapLogger`, que falha com várias instâncias nos testes; OpenTelemetry com exporter OTLP só quando `OTEL_EXPORTER_OTLP_ENDPOINT` existir. Testes: `tests/Solidaria.Identity.IntegrationTests/Observabilidade/LogsTests.cs` confere JSON em cada linha e uma linha por requisição, sem query string; `tests/Solidaria.Identity.IntegrationTests/Observabilidade/TelemetriaTests.cs`, com um receptor OTLP HTTP local em `tests/Solidaria.Identity.IntegrationTests/Suporte/ReceptorOtlp.cs`, confere que traces e métricas chegam com `service.name` `fiap-solidaria-identity` (depends on T012)

**Checkpoint**: Foundation ready - user story implementation can now begin. O serviço sobe com o banco migrado e nega tudo por padrão

---

## Phase 3: User Story 1 - Cadastro de doador (Priority: P1) 🎯 MVP

**Goal**: uma pessoa informa nome, email, CPF e senha, sem login, e passa a ter uma conta de Doador.

**Independent Test**: enviar um cadastro válido e conferir o perfil Doador e a resposta só com o identificador. Depois enviar cadastros inválidos e repetidos e conferir as recusas.

### Implementation for User Story 1

- [ ] T014 [P] [US1] Criar o hash de senha: `src/Solidaria.Identity.Application/Abstracoes/IHashDeSenha.cs` (`Gerar` e `Verificar`) e `src/Solidaria.Identity.Infrastructure/Seguranca/HashDeSenhaBCrypt.cs`, para `Usuario.SenhaHash` em data-model.md e conforme o R7 do research.md. Testes em `tests/Solidaria.Identity.UnitTests/Seguranca/HashDeSenhaBCryptTests.cs`: hash de 60 caracteres, sem a senha e diferente a cada chamada; senha certa, senha errada e senha de 72 bytes com texto extra, que devolve falso (depends on T005)
- [ ] T015 [US1] Criar `src/Solidaria.Identity.Application/Doadores/CadastrarDoadorUseCase.cs`, `src/Solidaria.Identity.Application/Doadores/CadastrarDoadorRequest.cs` (com `[Required]` e `IValidatableObject`, que chama o `Validar` dos value objects) e `src/Solidaria.Identity.Application/Doadores/CadastrarDoadorResponse.cs`. Testes em `tests/Solidaria.Identity.UnitTests/Doadores/CadastrarDoadorUseCaseTests.cs`, com dublês: grava um `Doador` com o hash e devolve só o id; email ou CPF existente lança `ConflitoException` e nada é gravado; dado inválido não consulta o repositório (depends on T008, T014)
- [ ] T016 [US1] Publicar `POST /doadores` anônimo em `src/Solidaria.Identity.Api/Controllers/DoadoresController.cs`, conforme contracts/openapi.yaml, com os registros de DI em `src/Solidaria.Identity.Api/Program.cs` e `src/Solidaria.Identity.Infrastructure/DependencyInjection.cs`. Testes: `tests/Solidaria.Identity.IntegrationTests/Doadores/CadastroDeDoadorTests.cs` (201 só com `id`, campo `role` extra ainda cria `Doador`, CPF com e sem pontuação, 400 com os quatro campos e sem os valores, dados inválidos e repetidos juntos devolvem 400); `tests/Solidaria.Identity.IntegrationTests/Doadores/ConflitoDeCadastroTests.cs` (email, email em outra caixa, CPF, os dois e email de um gestor gravado direto no banco devolvem 409 com corpo idêntico, SC-004); `tests/Solidaria.Identity.IntegrationTests/Doadores/CadastroSimultaneoTests.cs` (em cada repetição, um 201 e uma só conta com aquele email ou CPF, SC-003) (depends on T013, T015)

**Checkpoint**: At this point, User Story 1 should be fully functional and testable independently

---

## Phase 4: User Story 2 - Login e emissão do token (Priority: P1)

**Goal**: um Doador ou GestorONG informa email e senha e recebe um token de acesso.

**Independent Test**: com uma conta existente, fazer login e conferir o token, o tipo e a validade. Depois comparar as respostas para email inexistente e senha errada.

### Implementation for User Story 2

- [ ] T017 [US2] Carregar a chave de assinatura e validá-la na subida: `src/Solidaria.Identity.Infrastructure/Seguranca/ChaveDeAssinatura.cs` (`Kid` é o thumbprint da RFC 7638; `ImportFromPem` também aceita PKCS#1, então conferir o rótulo do PEM), `src/Solidaria.Identity.Infrastructure/Configuracao/JwtOptions.cs` (validade padrão de 60 minutos) e `src/Solidaria.Identity.Infrastructure/Configuracao/JwtOptionsValidator.cs`, registrados em `src/Solidaria.Identity.Infrastructure/DependencyInjection.cs`. Testes: `tests/Solidaria.Identity.UnitTests/Seguranca/ChaveDeAssinaturaTests.cs` (aceita PKCS#8 de 2048 bits; recusa ausente, texto inválido, PKCS#1, só a parte pública e 1024 bits; `Kid` estável entre cargas) e `tests/Solidaria.Identity.IntegrationTests/Inicializacao/ConfiguracaoDoTokenTests.cs`, com o processo real (chave ausente ou inválida e `Jwt__ExpiracaoMinutos` igual a `0`, `-5` ou texto impedem a subida, citando a configuração e sem mostrar a chave) (depends on T009)
- [ ] T018 [US2] Emitir o token do contracts/token.md: `src/Solidaria.Identity.Application/Abstracoes/IEmissorDeToken.cs`, `src/Solidaria.Identity.Application/Tokens/TokenResponse.cs`, `src/Solidaria.Identity.Infrastructure/Seguranca/ContratoDoToken.cs` (emissor e destinatário) e `src/Solidaria.Identity.Infrastructure/Seguranca/EmissorDeTokenJwt.cs`. Testes em `tests/Solidaria.Identity.UnitTests/Seguranca/EmissorDeTokenJwtTests.cs`: cabeçalho e claims exatos, sem nenhuma outra; `role` nos dois perfis; `jti` diferente em cada emissão; `ExpiraEmSegundos` igual a `exp` menos `iat`, na validade padrão e em outra (depends on T006, T017)
- [ ] T019 [US2] Publicar `POST /tokens` anônimo: `src/Solidaria.Identity.Application/Tokens/AutenticarUsuarioRequest.cs`, `src/Solidaria.Identity.Application/Tokens/AutenticarUsuarioUseCase.cs` e `src/Solidaria.Identity.Api/Controllers/TokensController.cs`, com os registros de DI em `src/Solidaria.Identity.Api/Program.cs` e `src/Solidaria.Identity.Infrastructure/DependencyInjection.cs`. Testes: `tests/Solidaria.Identity.UnitTests/Tokens/AutenticarUsuarioUseCaseTests.cs`, com dublês (credencial certa; email inexistente, senha errada e email malformado lançam `NaoAutenticadoException` com a mesma mensagem, e o malformado não consulta o repositório); `tests/Solidaria.Identity.IntegrationTests/Tokens/LoginTests.cs`, com um usuário de cada perfil gravado direto no banco e emails diferentes do gestor da `ApiFactory` (200 com `Bearer`, 3600 e o `role` certo; email em outra caixa; 400 por campo ausente; 401 com corpo idêntico em todos os casos do contracts/openapi.yaml) (depends on T016, T018)

**Checkpoint**: At this point, User Stories 1 AND 2 should both work independently

---

## Phase 5: User Story 3 - Outros serviços confiam no token (Priority: P1)

**Goal**: um serviço consumidor verifica sozinho, com as chaves públicas, se o token é autêntico, quem é a pessoa e qual é o seu perfil.

**Independent Test**: obter as chaves no endereço público, sem credencial, e validar um token do login, conferindo cada campo do contrato. Repetir com tokens adulterados e expirados.

### Implementation for User Story 3

- [ ] T020 [US3] Publicar `GET /.well-known/jwks.json` anônimo: `ObterChavesPublicas` em `src/Solidaria.Identity.Application/Abstracoes/IEmissorDeToken.cs` e `src/Solidaria.Identity.Infrastructure/Seguranca/EmissorDeTokenJwt.cs`, `src/Solidaria.Identity.Application/Tokens/JwksResponse.cs`, `src/Solidaria.Identity.Application/Tokens/ObterChavesPublicasUseCase.cs` e `src/Solidaria.Identity.Api/Controllers/JwksController.cs`, com o registro em `src/Solidaria.Identity.Api/Program.cs`. Testes: `tests/Solidaria.Identity.UnitTests/Tokens/ObterChavesPublicasUseCaseTests.cs`; `tests/Solidaria.Identity.IntegrationTests/Tokens/JwksTests.cs` (só `kty`, `use`, `alg`, `kid`, `n` e `e`, com o `kid` do token); `tests/Solidaria.Identity.IntegrationTests/Tokens/ValidacaoPorConsumidorTests.cs`, só com o JWKS e o contrato (aceita o token do login e lê `sub` e `role`; recusa conteúdo alterado, outra chave, expirado, outro emissor e outro destinatário; aceita um token emitido antes de reiniciar a API, SC-005) (depends on T019)
- [ ] T021 [US3] Validar o token também na própria API, em `src/Solidaria.Identity.Api/Program.cs`: `JwtBearer` com a `ChaveDeAssinatura`, só `RS256`, emissor, destinatário, expiração e `RoleClaimType` igual a `role`. Testes acrescentados a `tests/Solidaria.Identity.IntegrationTests/Seguranca/AutorizacaoPadraoTests.cs`: rota inexistente devolve 404 com token válido e 401 com token adulterado ou expirado (depends on T020)

**Checkpoint**: User Stories 1, 2 e 3 funcionam. O contrato do token está publicado para os consumidores

---

## Phase 6: User Story 4 - Gestor inicial disponível desde a primeira execução (Priority: P2)

**Goal**: com nome, email e senha na configuração, a ONG já tem um GestorONG capaz de entrar assim que o serviço sobe.

**Independent Test**: iniciar com a base vazia e fazer login como gestor. Reiniciar e conferir que nada mudou. Iniciar com cada configuração inválida e conferir que o serviço não sobe.

### Implementation for User Story 4

- [ ] T022 [P] [US4] Criar `src/Solidaria.Identity.Application/Gestores/GarantirGestorInicialUseCase.cs`, com a corrida entre instâncias tratada como no R3 do research.md. Testes em `tests/Solidaria.Identity.UnitTests/Gestores/GarantirGestorInicialUseCaseTests.cs`, com dublês: cria o gestor sem CPF quando não existe; não grava nada quando já existe; falha sem gravar quando o email é de um Doador; se a gravação lançar `ConflitoException`, relê a conta e segue se for gestor ou falha se for Doador (depends on T008, T014)
- [ ] T023 [US4] Garantir o gestor na subida: `src/Solidaria.Identity.Infrastructure/Configuracao/GestorInicialOptions.cs` e `src/Solidaria.Identity.Infrastructure/Configuracao/GestorInicialOptionsValidator.cs` (com o `Validar` dos value objects), e a chamada ao use case em `src/Solidaria.Identity.Infrastructure/Inicializacao/InicializacaoHostedService.cs`, depois de preparar o banco, com os registros em `src/Solidaria.Identity.Infrastructure/DependencyInjection.cs` e `src/Solidaria.Identity.Api/Program.cs`. Testes: `tests/Solidaria.Identity.IntegrationTests/Inicializacao/GestorInicialTests.cs` (login logo após a primeira subida; 10 reinícios sem criar nem alterar conta, SC-007; outro nome e outra senha na configuração não mudam o gestor; duas instâncias juntas criam um só) e `tests/Solidaria.Identity.IntegrationTests/Inicializacao/ConfiguracaoDoGestorTests.cs`, com o processo real (cada campo ausente e inválido impede a subida e é citado sem o valor, também com o gestor já criado; email de um Doador impede a subida, cita `GestorInicial:Email` e deixa a conta intacta) (depends on T019, T022)

**Checkpoint**: o gestor entra na plataforma sem passo manual, e uma configuração inválida impede a subida

---

## Phase 7: User Story 5 - Verificação da saúde do serviço (Priority: P3)

**Goal**: o ambiente consulta, sem credencial, se o serviço está no ar e se está pronto.

**Independent Test**: consultar as duas indicações com o serviço normal e depois com o banco de dados indisponível.

### Implementation for User Story 5

- [ ] T024 [US5] Publicar `/health/live`, `/health/ready` e `/health` anônimos em `src/Solidaria.Identity.Api/Program.cs`, com `src/Solidaria.Identity.Api/Health/BancoHealthCheck.cs` (`CanConnectAsync` com limite de 3 segundos) e `src/Solidaria.Identity.Api/Health/HealthResponseWriter.cs` (o JSON do contracts/openapi.yaml, sem exceção nem connection string). Testes: `tests/Solidaria.Identity.IntegrationTests/Health/HealthTests.cs` (200 nos três e o formato de `/health`) e `tests/Solidaria.Identity.IntegrationTests/Health/HealthComBancoParadoTests.cs`, com um container só deste teste e porta de host fixa, porque a aleatória muda ao religar (com o banco parado, `live` 200 e os outros 503; religado, os três voltam a 200 sem reiniciar a API) (depends on T013)

**Checkpoint**: All user stories should now be independently functional

---

## Phase 8: Polish & Cross-Cutting Concerns

**Purpose**: documentação da API, inspeção de vazamentos, imagem e README

- [ ] T025 Publicar a documentação anônima da API em `src/Solidaria.Identity.Api/Program.cs`: `/openapi/v1.json`, com o esquema Bearer em `src/Solidaria.Identity.Api/Documentacao/BearerSecurityTransformer.cs`, e o Swagger UI em `/swagger`, antes de `UseAuthorization` para a fallback policy não o bloquear. Testes em `tests/Solidaria.Identity.IntegrationTests/Documentacao/DocumentacaoDaApiTests.cs`: os dois respondem sem credencial, e o documento traz o esquema `Bearer` e as rotas de cadastro, login e JWKS com os status do contracts/openapi.yaml, sem exigir token nelas (depends on T021, T024)
- [ ] T026 Verificar que nada sensível sai do serviço (SC-006, FR-031), corrigindo em `src/` o vazamento que aparecer. `tests/Solidaria.Identity.IntegrationTests/Suporte/VerificadorDeVazamento.cs` procura senha, CPF, email, token e chave privada em um texto, e `tests/Solidaria.Identity.IntegrationTests/Suporte/VerificadorDeVazamentoTests.cs` confere que ele acusa cada um. `tests/Solidaria.Identity.IntegrationTests/Seguranca/InspecaoDeSaidasTests.cs` executa cadastros, conflitos, logins aceitos e recusados e JSON malformado, e verifica logs, respostas, conteúdo dos tokens e o que chega ao `ReceptorOtlp`. A única exceção é o token na resposta do próprio login (depends on T021, T023)
- [ ] T027 Gerar e publicar a imagem: `Dockerfile` multi-stage (`sdk:10.0` e `aspnet:10.0-noble-chiseled`), que aceita o argumento `migrate` e copia para o build também `global.json`, `Directory.Build.props` e `.editorconfig`; `.dockerignore`; e, em `.github/workflows/ci.yml`, o `docker build` depois dos testes e, só em push na `main`, o login no GHCR com `GITHUB_TOKEN` (`packages: write`) e o push das tags do SHA e `latest`. Conferir com um `docker build` local e a execução do modo `migrate` contra um PostgreSQL, o que também mostra se o Npgsql funciona sem as bibliotecas de Kerberos (R13 do research.md) (depends on T004, T025)
- [ ] T028 Atualizar `README.md` com o que o serviço faz, como desenvolver (`dotnet tool restore`, `dotnet husky install`, user-secrets, build e testes) e os links para os contratos e o repositório ops. Depois, executar as seções 1 a 8 de `specs/001-identity-service/quickstart.md` com a imagem real e corrigir o que divergir (depends on T026, T027)

---

## Phase 9: Manual (feita por uma pessoa)

**Purpose**: o que depende da conta do dono do repositório no GitHub. Nenhum agente deve executar esta fase

- [ ] T029 Depois do merge na `main` e da primeira publicação por `.github/workflows/ci.yml`, conferir no GitHub se o pacote `ghcr.io/reinaldogez/fiap-solidaria-identity` ficou público e, se não ficou, mudar a visibilidade nas configurações do pacote, o que só a interface web permite (depends on T027)

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: sem dependências
- **Foundational (Phase 2)**: depende do Setup e bloqueia as histórias. A única exceção é T014, que só precisa de T005
- **User Stories (Phase 3 a 7)**: dependem da Foundational
- **Polish (Phase 8)**: depende de todas as histórias
- **Manual (Phase 9)**: depende do merge na `main`

### User Story Dependencies

- **User Story 1 (P1)**: só da Foundational
- **User Story 2 (P1)**: usa o hash de senha da US1. Os testes gravam as contas direto no banco, sem passar pelo cadastro
- **User Story 3 (P1)**: valida tokens emitidos pela US2
- **User Story 4 (P2)**: usa o hash da US1 e o login da US2
- **User Story 5 (P3)**: só da Foundational

```text
Setup → Foundational ─┬→ US1 → US2 ─┬→ US3 ─┐
                      │             └→ US4 ─┼→ Polish → Manual
                      └→ US5 ───────────────┘
```

### Within Each User Story

- Domínio e use cases, depois infraestrutura, depois endpoints
- Os testes de cada parte ficam na mesma tarefa que a implementa
- Nenhuma tarefa deixa teste vermelho para a seguinte

### Parallel Opportunities

- A ordem natural é sequencial: quase toda tarefa altera `Program.cs` ou `DependencyInjection.cs`
- T014 pode andar junto com a Foundational, depois de T005
- T022 pode andar junto com a US2 e a US3
- Mesmo em paralelo, os commits são um de cada vez, porque o hook e a suíte usam a solução inteira

---

## Parallel Example: User Story 1

```bash
Task: "T014 hash de senha (US1)"
Task: "T007 esquema do banco (Foundational)"
```

## Parallel Example: User Story 4

```bash
Task: "T022 use case do gestor inicial (US4)"
Task: "T020 JWKS (US3)"
```

---

## Implementation Strategy

### MVP First (User Story 1 Only)

1. Complete Phase 1: Setup
2. Complete Phase 2: Foundational (CRITICAL - blocks all stories)
3. Complete Phase 3: User Story 1
4. **STOP and VALIDATE**: testar o cadastro sozinho

### Incremental Delivery

1. Setup + Foundational: o serviço sobe com o banco migrado e nega tudo por padrão
2. US1: cadastro
3. US2 e US3: login e contrato do token, o que o Campaigns precisa para integrar
4. US4: gestor inicial
5. US5: health, necessário para subir no Kubernetes do ops
6. Polish: imagem publicada

---

## Notes

- **Ciclo de cada tarefa**: escrever os testes, executá-los e ver que falham pelo motivo esperado, implementar e terminar com `dotnet test` passando nos dois projetos de teste. Se a mudança afetar um teste de tarefa anterior, ele é ajustado na mesma tarefa.
- **Um commit por tarefa**, com a caixa marcada neste arquivo no mesmo commit. Antes de commitar, rode `dotnet csharpier format .`. A partir de T003, o hook precisa passar.
- **Padrão de código**: depois de T002, nenhuma tarefa altera `.editorconfig`, `.gitattributes`, `.csharpierignore` nem `Directory.Build.props`. Se o build acusar uma regra, corrija o código, sem `#pragma` nem novos `NoWarn`. As que mais aparecem: IDE0130 (namespace igual à pasta), IDE0290 (construtor primário), IDE0005 (`using` sobrando) e CA2000 (descartar o que é `IDisposable`, também nos testes).
- **Testes**: xUnit 2.9.3 pelo VSTest, com `Assert` e nomes no formato `Metodo_Cenario_ResultadoEsperado`. As classes que usam o banco entram na collection do PostgreSQL, e cada teste cria o seu próprio banco. Os testes de integração precisam do Docker em execução.
- **Dados de teste**: chaves RSA e senhas de banco são geradas na execução. Nenhum segredo entra no repositório.
- [P] tasks = different files, no dependencies
- [Story] label maps task to specific user story for traceability
- Stop at any checkpoint to validate story independently
