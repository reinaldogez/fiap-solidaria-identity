---

description: "Tarefas de implementação do serviço de identidade da Conexão Solidária"
---

# Tasks: Serviço de Identidade da Conexão Solidária

**Input**: Design documents from `/specs/001-identity-service/`

**Prerequisites**: plan.md (required), spec.md (required for user stories), research.md, data-model.md, contracts/

**Tests**: obrigatórios (constitution, B-IV). Em cada história, os testes vêm antes da implementação, compilam e falham na execução. As regras comuns a todas as tarefas estão em [Notes](#notes).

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

**Purpose**: solução, pacotes e ferramentas de qualidade

- [ ] T001 Registrar em `specs/001-identity-service/research.md` (R12) e em `specs/001-identity-service/plan.md` (Technical Context) os ajustes de pacotes: `xunit.v3` 4 não roda mais pelo VSTest, então saem `xunit.runner.visualstudio` e `Microsoft.NET.Test.Sdk` e entra o Microsoft.Testing.Platform pelo `global.json`; `Microsoft.IdentityModel.JsonWebTokens` fica em 8.19.2, a que o `JwtBearer` 10.0.16 traz; `Microsoft.Bcl.Cryptography` 10.0.16 vira referência direta, porque a 10.0.2 transitiva tem a vulnerabilidade GHSA-jhxf-6qff-p2jg e o aviso NU1903 quebra o build; a Infrastructure usa `FrameworkReference` de `Microsoft.AspNetCore.App` para Options e `IHostedService`, sem pacotes extras
- [ ] T002 [P] Remover o que é do Reqnroll: em `.editorconfig`, a seção final "Código gerado pelo Reqnroll" com o bloco `[tests/Fcg.Catalog.Tests.Bdd/Features/**.feature.cs]`; em `.gitattributes`, a linha `*.feature` e o bloco `*.feature.cs` com o seu comentário. Não alterar mais nada nos dois arquivos
- [ ] T003 [P] Acrescentar `<Nullable>enable</Nullable>` ao `PropertyGroup` existente de `Directory.Build.props`, sem alterar as outras linhas
- [ ] T004 [P] Criar `global.json` com o SDK `10.0.200`, `rollForward` igual a `latestFeature` e `"test": { "runner": "Microsoft.Testing.Platform" }`
- [ ] T005 Criar `.config/dotnet-tools.json` com `dotnet new tool-manifest -o .config` (sem o `-o`, o SDK 10 cria o arquivo na raiz) e instalar `csharpier` 1.4.3, `husky` 0.9.2 e `dotnet-ef` 10.0.16 (depends on T004)
- [ ] T006 Criar `Solidaria.Identity.slnx` e os quatro projetos de `src/` em `net10.0`, com `ImplicitUsings` e sem repetir o que já está no `Directory.Build.props`: `src/Solidaria.Identity.Domain/Solidaria.Identity.Domain.csproj` (sem referências), `src/Solidaria.Identity.Application/Solidaria.Identity.Application.csproj` (referencia Domain), `src/Solidaria.Identity.Infrastructure/Solidaria.Identity.Infrastructure.csproj` (referencia Application) e `src/Solidaria.Identity.Api/Solidaria.Identity.Api.csproj` (Web SDK, referencia Infrastructure, com `InvariantGlobalization` e `UserSecretsId`), mais um `src/Solidaria.Identity.Api/Program.cs` mínimo e sem os arquivos de exemplo dos templates (depends on T003, T004)
- [ ] T007 Adicionar os pacotes de `src/Solidaria.Identity.Infrastructure/Solidaria.Identity.Infrastructure.csproj`: `Npgsql.EntityFrameworkCore.PostgreSQL` 10.0.4, `EFCore.NamingConventions` 10.0.1, `BCrypt.Net-Next` 4.2.1, `Microsoft.IdentityModel.JsonWebTokens` 8.19.2, `Microsoft.Bcl.Cryptography` 10.0.16 e o `FrameworkReference` de `Microsoft.AspNetCore.App` (depends on T001, T006)
- [ ] T008 Adicionar os pacotes de `src/Solidaria.Identity.Api/Solidaria.Identity.Api.csproj`, nas versões do R12 de `specs/001-identity-service/research.md`: `Microsoft.EntityFrameworkCore.Design` (com `PrivateAssets="all"`), `Microsoft.AspNetCore.Authentication.JwtBearer`, `Microsoft.AspNetCore.OpenApi`, `Swashbuckle.AspNetCore.SwaggerUI`, `Serilog.AspNetCore` e os quatro do OpenTelemetry (depends on T007)
- [ ] T009 Criar `tests/Solidaria.Identity.UnitTests/Solidaria.Identity.UnitTests.csproj` (`OutputType` Exe) com `xunit.v3` 4.0.4 e `NSubstitute` 6.2.0, referenciando Infrastructure, e incluí-lo em `Solidaria.Identity.slnx` (depends on T007)
- [ ] T010 Criar `tests/Solidaria.Identity.IntegrationTests/Solidaria.Identity.IntegrationTests.csproj` (`OutputType` Exe) com `xunit.v3` 4.0.4, `Testcontainers.PostgreSql` 4.17.0 e `Microsoft.AspNetCore.Mvc.Testing` 10.0.16, referenciando Api, e incluí-lo em `Solidaria.Identity.slnx` (depends on T008, T009)
- [ ] T011 Configurar o hook com `dotnet husky install`: `.husky/pre-commit` chama `dotnet husky run`, e `.husky/task-runner.json` executa, nesta ordem, `dotnet csharpier check .`, `dotnet format style --verify-no-changes` e `dotnet build`. Remover a tarefa de exemplo do Husky (depends on T005, T010)

**Checkpoint**: `dotnet build` sem warnings e hook de pre-commit ativo

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: esqueletos usados pelos testes, persistência, subida do serviço, erros, autorização negada por padrão e CI

**⚠️ CRITICAL**: No user story work can begin until this phase is complete

- [ ] T012 [P] Criar `DomainException`, `ConflitoException` e `NaoAutenticadoException` em `src/Solidaria.Identity.Domain/Excecoes/`, um arquivo por classe, as duas últimas derivadas da primeira
- [ ] T013 [P] Criar os esqueletos dos value objects `NomeCompleto.cs`, `Email.cs`, `Cpf.cs` e `Senha.cs` em `src/Solidaria.Identity.Domain/Usuarios/`: `sealed record` com construtor privado, `Valor`, `static string? Validar(string? valor)`, `static X Criar(string valor)`, `static X Reconstituir(string valor)` (menos em `Senha`) e `ToString()` sobrescrito em `Email`, `Cpf` e `Senha`
- [ ] T014 Criar `Perfil.cs` (enum `Doador` e `GestorONG`), o esqueleto `Usuario.cs` e a interface `IUsuarioRepository.cs` em `src/Solidaria.Identity.Domain/Usuarios/`. `Usuario` tem as propriedades do data-model.md com setter privado, construtor privado e as fábricas `CriarDoador(NomeCompleto, Email, Cpf, string senhaHash)` e `CriarGestorOng(NomeCompleto, Email, string senhaHash)`. A interface tem `Task<bool> ExisteAsync(Email, Cpf, CancellationToken)`, `Task<Usuario?> ObterPorEmailAsync(Email, CancellationToken)` e `void Adicionar(Usuario)` (depends on T013)
- [ ] T015 [P] Criar os DTOs de `src/Solidaria.Identity.Application/Tokens/`, como classes e não records: `AutenticarUsuarioRequest.cs` (`Email` e `Senha`, `string?`), `TokenResponse.cs` (`Token`, `Tipo`, `ExpiraEmSegundos`), `ChavePublica.cs` (`Kty`, `Use`, `Alg`, `Kid`, `N`, `E`) e `JwksResponse.cs` (`Keys`)
- [ ] T016 Criar as interfaces em `src/Solidaria.Identity.Application/Abstracoes/`: `IUnitOfWork.cs` (`Task<int> SaveChangesAsync(CancellationToken)`), `IHashDeSenha.cs` (`string Gerar(Senha senha)` e `bool Verificar(string senha, string hash)`) e `IEmissorDeToken.cs` (`TokenResponse Emitir(Usuario usuario)` e `IReadOnlyList<ChavePublica> ObterChavesPublicas()`) (depends on T014, T015)
- [ ] T017 [P] Criar em `src/Solidaria.Identity.Application/Doadores/` as classes `CadastrarDoadorRequest.cs` (`Nome`, `Email`, `Cpf` e `Senha`, `string?`) e `CadastrarDoadorResponse.cs` (`Id`) e o esqueleto `CadastrarDoadorUseCase.cs`, que recebe `IUsuarioRepository`, `IHashDeSenha` e `IUnitOfWork` e tem `Task<CadastrarDoadorResponse> ExecutarAsync(CadastrarDoadorRequest, CancellationToken)` (depends on T016)
- [ ] T018 [P] Criar em `src/Solidaria.Identity.Application/Tokens/` os esqueletos `AutenticarUsuarioUseCase.cs`, que recebe `IUsuarioRepository`, `IHashDeSenha` e `IEmissorDeToken` e tem `Task<TokenResponse> ExecutarAsync(AutenticarUsuarioRequest, CancellationToken)`, e `ObterChavesPublicasUseCase.cs`, que recebe `IEmissorDeToken` e tem `Task<JwksResponse> ExecutarAsync(CancellationToken)` (depends on T016)
- [ ] T019 [P] Criar o esqueleto `src/Solidaria.Identity.Application/Gestores/GarantirGestorInicialUseCase.cs`, que recebe `IUsuarioRepository`, `IHashDeSenha` e `IUnitOfWork` e tem `Task ExecutarAsync(string nome, string email, string senha, CancellationToken)` (depends on T016)
- [ ] T020 [P] Criar o esqueleto `src/Solidaria.Identity.Infrastructure/Seguranca/HashDeSenhaBCrypt.cs`, que implementa `IHashDeSenha` (depends on T016)
- [ ] T021 [P] Criar `src/Solidaria.Identity.Infrastructure/Configuracao/JwtOptions.cs` (`ChavePrivadaPem` e `ExpiracaoMinutos`, com padrão 60) e, em `src/Solidaria.Identity.Infrastructure/Seguranca/`, `ContratoDoToken.cs` (constantes de emissor e destinatário do contracts/token.md) e os esqueletos `ChaveDeAssinatura.cs` (`static string? Validar(string? pem)`, `static ChaveDeAssinatura Carregar(string pem)`, `RsaSecurityKey Chave` e `string Kid`) e `EmissorDeTokenJwt.cs`, que implementa `IEmissorDeToken` e recebe `ChaveDeAssinatura` e `IOptions<JwtOptions>` (depends on T016)
- [ ] T022 [P] Criar em `src/Solidaria.Identity.Infrastructure/Configuracao/` a classe `BancoOptions.cs` (`ConnectionString` e `AplicarMigrationsNaSubida`, com padrão `false`) e o esqueleto `BancoOptionsValidator.cs`, que implementa `IValidateOptions<BancoOptions>`
- [ ] T023 [P] Criar em `src/Solidaria.Identity.Infrastructure/Persistencia/` o `IdentityDbContext.cs`, que implementa `IUnitOfWork` e ainda não tem mapeamento, e o esqueleto `UsuarioRepository.cs`, que implementa `IUsuarioRepository` (depends on T016)
- [ ] T024 [P] Criar `tests/Solidaria.Identity.IntegrationTests/Suporte/PostgresFixture.cs`: um container `postgres:17-alpine` para todo o projeto (assembly fixture), com um método que cria um banco vazio de nome único e devolve a connection string
- [ ] T025 [P] Criar `tests/Solidaria.Identity.IntegrationTests/Suporte/ProcessoDaApi.cs`: executa `dotnet Solidaria.Identity.Api.dll`, já copiada para a saída dos testes, com argumentos e variáveis de ambiente informados e uma porta livre. Devolve o código de saída e tudo o que foi escrito em stdout e stderr. Encerra o processo e falha o teste se um limite de tempo estourar. As falhas de subida são testadas aqui, e não com `WebApplicationFactory`
- [ ] T026 Criar `tests/Solidaria.Identity.IntegrationTests/Suporte/ApiFactory.cs`, um `WebApplicationFactory<Program>` que informa por `UseSetting` todas as variáveis do contracts/execucao.md: banco recebido, migrations na subida, chave RSA gerada na execução e gestor válido. Permite sobrescrever valores e criar outra instância com o mesmo banco e a mesma chave, para simular reinício (depends on T024)
- [ ] T027 [P] Escrever `tests/Solidaria.Identity.UnitTests/Configuracao/BancoOptionsValidatorTests.cs`: connection string ausente, vazia ou malformada falha citando `Banco:ConnectionString`, sem mostrar o valor; a válida passa (depends on T022)
- [ ] T028 [P] Escrever `tests/Solidaria.Identity.IntegrationTests/Persistencia/EsquemaDoBancoTests.cs`: depois das migrations, inserções por SQL confirmam que `ix_usuarios_email` e `ix_usuarios_cpf` recusam repetidos (`23505`), que `ck_usuarios_perfil_cpf` recusa Doador sem CPF e GestorONG com CPF (`23514`) e que vários gestores podem ter `cpf` nulo (depends on T024, T023)
- [ ] T029 [P] Escrever `tests/Solidaria.Identity.IntegrationTests/Inicializacao/InicializacaoDoBancoTests.cs`: com a opção ligada, o esquema é aplicado, também com duas instâncias subindo juntas em um banco vazio; com a opção desligada e migration pendente, o processo termina com código diferente de zero, sem abrir a porta, e a mensagem cita `migrate` e `Banco:AplicarMigrationsNaSubida`; com o banco fora do ar ou sem connection string, também não sobe (depends on T026, T025)
- [ ] T030 [P] Escrever `tests/Solidaria.Identity.IntegrationTests/Inicializacao/ModoMigrateTests.cs`: com o argumento `migrate` e só `Banco__ConnectionString`, o processo aplica o esquema e termina com código 0, também na segunda execução; com o banco fora do ar, termina com código diferente de zero (depends on T024, T025)
- [ ] T031 [P] Escrever `tests/Solidaria.Identity.IntegrationTests/Erros/ValidacaoDaBordaTests.cs`, com um controller anônimo que só existe nos testes e um DTO com um campo `[Required]` e outro validado por `IValidatableObject`: os dois erros vêm juntos no 400, com título "Dados inválidos", chaves com os nomes do JSON e sem `traceId`; JSON malformado não repete o conteúdo enviado (depends on T026)
- [ ] T032 [P] Escrever `tests/Solidaria.Identity.IntegrationTests/Erros/TratamentoDeErrosTests.cs`, com um controller anônimo que só existe nos testes e lança cada exceção: `DomainException` vira 400, `NaoAutenticadoException` 401, `ConflitoException` 409 e exceção inesperada 500 genérico, em `application/problem+json`, com os títulos do contracts/openapi.yaml, sem `traceId` e sem a mensagem interna no 500 (depends on T026, T012)
- [ ] T033 [P] Escrever `tests/Solidaria.Identity.IntegrationTests/Seguranca/AutorizacaoPadraoTests.cs`: rota inexistente sem token devolve 401 (depends on T026)
- [ ] T034 Implementar `src/Solidaria.Identity.Infrastructure/Configuracao/BancoOptionsValidator.cs` (depends on T027)
- [ ] T035 Criar `src/Solidaria.Identity.Infrastructure/Persistencia/UsuarioConfiguration.cs` e expor `Usuarios` em `src/Solidaria.Identity.Infrastructure/Persistencia/IdentityDbContext.cs`, com a tabela, os índices, a check constraint e os conversores que usam `Reconstituir`, seguindo em data-model.md a tabela `usuarios` e os campos `Usuario.Id`, `Usuario.Nome`, `Usuario.Email`, `Usuario.Cpf`, `Usuario.SenhaHash` e `Usuario.Perfil` (depends on T028)
- [ ] T036 Criar `src/Solidaria.Identity.Infrastructure/DependencyInjection.cs` com `AddInfrastructure`, que registra `BancoOptions` com o validador e `ValidateOnStart`, o `IdentityDbContext` com Npgsql e `UseSnakeCaseNamingConvention`, `IUnitOfWork` e `IUsuarioRepository`. Chamá-lo em `src/Solidaria.Identity.Api/Program.cs`. A connection string é lida só quando o contexto é criado (depends on T034, T035)
- [ ] T037 Gerar a migration `Inicial` em `src/Solidaria.Identity.Infrastructure/Persistencia/Migrations/` com `dotnet ef migrations add`, tendo Infrastructure como projeto, Api como startup e `Banco__ConnectionString` com um valor fictício só no terminal. Conferir os nomes gerados com a tabela do data-model.md (depends on T036, T005)
- [ ] T038 Criar `src/Solidaria.Identity.Infrastructure/Inicializacao/PreparadorDoBanco.cs`, que aplica as migrations ou falha se houver pendentes, e `src/Solidaria.Identity.Infrastructure/Inicializacao/InicializacaoHostedService.cs`, que o chama antes de a porta abrir. Registrar os dois em `src/Solidaria.Identity.Infrastructure/DependencyInjection.cs` (depends on T037, T029)
- [ ] T039 Implementar o modo `migrate` em `src/Solidaria.Identity.Api/Program.cs`: aplica as migrations com `PreparadorDoBanco` e termina, sem iniciar o host nem exigir outra configuração (depends on T038, T030)
- [ ] T040 Configurar em `src/Solidaria.Identity.Api/Program.cs` os controllers e a validação da borda, como no R4 do research.md: `ValidateComplexTypesIfChildValidationFails`, `SystemTextJsonValidationMetadataProvider`, `AllowInputFormatterExceptionMessages = false` e o Problem Details de 400 do contracts/openapi.yaml, sem `traceId` (depends on T039, T031)
- [ ] T041 Criar `src/Solidaria.Identity.Api/Erros/DomainExceptionHandler.cs`, um `IExceptionHandler` único que traduz as exceções de domínio, e registrá-lo em `src/Solidaria.Identity.Api/Program.cs`, com o `traceId` removido em `CustomizeProblemDetails` (depends on T040, T032)
- [ ] T042 Configurar em `src/Solidaria.Identity.Api/Program.cs` a autenticação `JwtBearer` com `MapInboundClaims = false` e a fallback policy que exige usuário autenticado. A chave de validação entra na User Story 3 (depends on T041, T033)
- [ ] T043 Configurar o Serilog em `src/Solidaria.Identity.Api/Program.cs` e `src/Solidaria.Identity.Api/appsettings.json`: JSON no stdout, `Microsoft.AspNetCore` em `Warning` e uma linha por requisição, sem corpo nem query string. Usar `AddSerilog`, sem `CreateBootstrapLogger`, que falha com várias instâncias nos testes (depends on T042)
- [ ] T044 Configurar o OpenTelemetry em `src/Solidaria.Identity.Api/Program.cs`: traces do ASP.NET Core e da fonte `Npgsql`, métricas do ASP.NET Core e do runtime, `service.name` igual a `fiap-solidaria-identity` e exporter OTLP só quando `OTEL_EXPORTER_OTLP_ENDPOINT` existir (depends on T043)
- [ ] T045 Criar `.github/workflows/ci.yml`, um job em `ubuntu-latest` para todo push e pull request: `actions/checkout@v7`, `actions/setup-dotnet@v6` com o `global.json`, `dotnet tool restore`, restauração, `dotnet csharpier check .`, `dotnet format style --verify-no-changes`, build e `dotnet test` (depends on T044)

**Checkpoint**: Foundation ready - user story implementation can now begin. O serviço sobe com o banco migrado, nega tudo por padrão, e os testes da base passam

---

## Phase 3: User Story 1 - Cadastro de doador (Priority: P1) 🎯 MVP

**Goal**: uma pessoa informa nome, email, CPF e senha, sem login, e passa a ter uma conta de Doador.

**Independent Test**: enviar um cadastro válido e conferir o perfil Doador e a resposta só com o identificador. Depois enviar cadastros inválidos e repetidos e conferir as recusas.

### Tests for User Story 1

> **NOTE: Write these tests FIRST, ensure they FAIL before implementation**

- [ ] T046 [P] [US1] Escrever `tests/Solidaria.Identity.UnitTests/Usuarios/NomeCompletoTests.cs`: remoção de espaços das pontas, só espaços tratado como ausente, limites de tamanho e caracteres de controle
- [ ] T047 [P] [US1] Escrever `tests/Solidaria.Identity.UnitTests/Usuarios/EmailTests.cs`: normalização, cada regra de formato, limite de tamanho, igualdade entre maiúsculas e minúsculas e `ToString()` igual a `***`
- [ ] T048 [P] [US1] Escrever `tests/Solidaria.Identity.UnitTests/Usuarios/CpfTests.cs`: com e sem pontuação resultam no mesmo valor; recusa de letras, quantidade errada, pontuação fora do padrão, dígitos não ASCII, todos iguais e verificadores errados; `ToString()` igual a `***`
- [ ] T049 [P] [US1] Escrever `tests/Solidaria.Identity.UnitTests/Usuarios/SenhaTests.cs`: mínimo de caracteres; falta de letra, número ou especial; letra acentuada conta como letra e espaço não conta como especial; 72 bytes aceitos e 73 recusados, inclusive com caracteres de mais de um byte; `ToString()` igual a `***`
- [ ] T050 [P] [US1] Escrever `tests/Solidaria.Identity.UnitTests/Usuarios/UsuarioTests.cs`: `CriarDoador` resulta em perfil `Doador` com CPF, `CriarGestorOng` em `GestorONG` sem CPF, e cada criação gera um `Id` diferente
- [ ] T051 [P] [US1] Escrever `tests/Solidaria.Identity.UnitTests/Seguranca/HashDeSenhaBCryptTests.cs` para `Gerar`: hash BCrypt de 60 caracteres, sem a senha no texto e diferente a cada chamada
- [ ] T052 [P] [US1] Escrever `tests/Solidaria.Identity.UnitTests/Doadores/CadastrarDoadorUseCaseTests.cs` com dublês: grava um `Doador` com o hash e devolve só o id; email ou CPF existente lança `ConflitoException` com o texto de conflito do contracts/openapi.yaml, e nada é gravado; dado inválido lança `DomainException` sem consultar o repositório
- [ ] T053 [P] [US1] Escrever `tests/Solidaria.Identity.IntegrationTests/Persistencia/UsuarioRepositoryTests.cs` para `Adicionar` e `ExisteAsync`: encontra pelo email, pelo CPF ou pelos dois, e não encontra dados novos
- [ ] T054 [P] [US1] Escrever `tests/Solidaria.Identity.IntegrationTests/Persistencia/IdentityDbContextTests.cs`: gravar email ou CPF repetido lança `ConflitoException` com o texto de conflito do contracts/openapi.yaml, sem o valor repetido
- [ ] T055 [P] [US1] Escrever `tests/Solidaria.Identity.IntegrationTests/Doadores/CadastroDeDoadorTests.cs`, pela API: 201 só com `id`; campo `role` extra ainda cria `Doador`; CPF com e sem pontuação; 400 com os quatro campos em `errors`, sem os valores enviados; dados inválidos e repetidos juntos devolvem 400
- [ ] T056 [P] [US1] Escrever `tests/Solidaria.Identity.IntegrationTests/Doadores/ConflitoDeCadastroTests.cs`, pela API: email repetido, email com outra caixa, CPF repetido com outra pontuação, os dois repetidos e o email de um gestor já gravado devolvem 409 com corpo idêntico byte a byte (SC-004)
- [ ] T057 [P] [US1] Escrever `tests/Solidaria.Identity.IntegrationTests/Doadores/CadastroSimultaneoTests.cs`, pela API: em repetições com vários cadastros simultâneos de mesmo email ou mesmo CPF, um recebe 201, os outros 409, e só uma conta com aquele dado existe no banco (SC-003)

### Implementation for User Story 1

- [ ] T058 [P] [US1] Implementar `src/Solidaria.Identity.Domain/Usuarios/NomeCompleto.cs` com as regras de `NomeCompleto` em data-model.md, tipo de `Usuario.Nome` em data-model.md (depends on T046)
- [ ] T059 [P] [US1] Implementar `src/Solidaria.Identity.Domain/Usuarios/Email.cs` com as regras de `Email` em data-model.md, tipo de `Usuario.Email` em data-model.md (depends on T047)
- [ ] T060 [P] [US1] Implementar `src/Solidaria.Identity.Domain/Usuarios/Cpf.cs` com as regras de `Cpf` em data-model.md, tipo de `Usuario.Cpf` em data-model.md (depends on T048)
- [ ] T061 [P] [US1] Implementar `src/Solidaria.Identity.Domain/Usuarios/Senha.cs` com as regras de `Senha` em data-model.md. A mensagem do tamanho máximo informa o limite (depends on T049)
- [ ] T062 [US1] Implementar as duas fábricas de `src/Solidaria.Identity.Domain/Usuarios/Usuario.cs`, conforme `Usuario.Id`, `Usuario.Nome`, `Usuario.Email`, `Usuario.Cpf`, `Usuario.SenhaHash` e `Usuario.Perfil` em data-model.md (depends on T050, T058, T059, T060)
- [ ] T063 [P] [US1] Implementar `Gerar` em `src/Solidaria.Identity.Infrastructure/Seguranca/HashDeSenhaBCrypt.cs`, com o fator de custo padrão da biblioteca, para `Usuario.SenhaHash` em data-model.md (depends on T051, T061)
- [ ] T064 [P] [US1] Implementar `Adicionar` e `ExisteAsync`, com uma única consulta, em `src/Solidaria.Identity.Infrastructure/Persistencia/UsuarioRepository.cs` (depends on T053, T062)
- [ ] T065 [P] [US1] Sobrescrever `SaveChangesAsync` em `src/Solidaria.Identity.Infrastructure/Persistencia/IdentityDbContext.cs` para traduzir a violação `23505` em `ConflitoException`. O texto do conflito fica em um só lugar: uma constante em `src/Solidaria.Identity.Domain/Usuarios/Usuario.cs` (depends on T054, T062)
- [ ] T066 [P] [US1] Validar todos os campos em `src/Solidaria.Identity.Application/Doadores/CadastrarDoadorRequest.cs` com `[Required]` e `IValidatableObject`, que chama o `Validar` de cada value object (depends on T058, T059, T060, T061)
- [ ] T067 [US1] Implementar `src/Solidaria.Identity.Application/Doadores/CadastrarDoadorUseCase.cs` (depends on T052, T062, T065)
- [ ] T068 [US1] Criar `src/Solidaria.Identity.Api/Controllers/DoadoresController.cs` com `POST /doadores` anônimo, conforme contracts/openapi.yaml, e registrar `CadastrarDoadorUseCase` em `src/Solidaria.Identity.Api/Program.cs` e `IHashDeSenha` em `src/Solidaria.Identity.Infrastructure/DependencyInjection.cs` (depends on T055, T056, T057, T063, T064, T066, T067)

**Checkpoint**: At this point, User Story 1 should be fully functional and testable independently

---

## Phase 4: User Story 2 - Login e emissão do token (Priority: P1)

**Goal**: um Doador ou GestorONG informa email e senha e recebe um token de acesso.

**Independent Test**: com uma conta existente, fazer login e conferir o token, o tipo e a validade. Depois comparar as respostas para email inexistente e senha errada.

### Tests for User Story 2

- [ ] T069 [P] [US2] Acrescentar a `tests/Solidaria.Identity.UnitTests/Seguranca/HashDeSenhaBCryptTests.cs` os casos de `Verificar`: senha certa, senha errada e senha de 72 bytes seguida de texto extra, que devolve falso (depends on T063)
- [ ] T070 [P] [US2] Escrever `tests/Solidaria.Identity.UnitTests/Seguranca/ChaveDeAssinaturaTests.cs`: aceita RSA PKCS#8 de 2048 bits; recusa chave ausente, texto inválido, PKCS#1, só a parte pública e menos de 2048 bits, sem mostrar o valor; `Kid` é igual em duas cargas da mesma chave e diferente entre chaves
- [ ] T071 [P] [US2] Escrever `tests/Solidaria.Identity.UnitTests/Seguranca/EmissorDeTokenJwtTests.cs` para `Emitir`: cabeçalho e claims exatamente como no contracts/token.md, sem nenhuma outra; `role` como texto nos dois perfis; `jti` diferente em cada emissão; `ExpiraEmSegundos` igual a `exp` menos `iat`, com a validade padrão e com outra configurada (depends on T062)
- [ ] T072 [P] [US2] Escrever `tests/Solidaria.Identity.UnitTests/Tokens/AutenticarUsuarioUseCaseTests.cs` com dublês: credencial certa devolve o token emitido; email inexistente, senha errada e email malformado lançam `NaoAutenticadoException` com a mesma mensagem, e o malformado não consulta o repositório (depends on T062)
- [ ] T073 [P] [US2] Acrescentar a `tests/Solidaria.Identity.IntegrationTests/Persistencia/UsuarioRepositoryTests.cs` os casos de `ObterPorEmailAsync`: devolve o usuário com todos os campos, nos dois perfis, e `null` quando não existe (depends on T064)
- [ ] T074 [P] [US2] Escrever `tests/Solidaria.Identity.IntegrationTests/Tokens/LoginTests.cs`, pela API, com um Doador e um GestorONG gravados direto no banco: 200 com `tipo` `Bearer` e 3600 segundos; `role` de cada perfil; email em outra caixa; 400 sem email ou sem senha; email inexistente, senha errada, email malformado e senha fora das regras devolvem 401 com corpo idêntico e o `detail` do contracts/openapi.yaml (depends on T062, T063)
- [ ] T075 [P] [US2] Escrever `tests/Solidaria.Identity.IntegrationTests/Inicializacao/ConfiguracaoDoTokenTests.cs` com `ProcessoDaApi`: chave ausente, inválida, em PKCS#1 ou de 1024 bits e `Jwt__ExpiracaoMinutos` igual a `0`, `-5` ou texto impedem a subida, e a mensagem cita a configuração, sem mostrar a chave

### Implementation for User Story 2

- [ ] T076 [P] [US2] Implementar `Verificar` em `src/Solidaria.Identity.Infrastructure/Seguranca/HashDeSenhaBCrypt.cs`, com falso para senha acima de 72 bytes em UTF-8 (depends on T069)
- [ ] T077 [P] [US2] Implementar `src/Solidaria.Identity.Infrastructure/Seguranca/ChaveDeAssinatura.cs`, com `Kid` igual ao thumbprint da chave pública (RFC 7638). `ImportFromPem` também aceita PKCS#1, então confira o rótulo do PEM (depends on T070)
- [ ] T078 [US2] Criar `src/Solidaria.Identity.Infrastructure/Configuracao/JwtOptionsValidator.cs`, que usa `ChaveDeAssinatura.Validar` e exige validade positiva, e registrar em `src/Solidaria.Identity.Infrastructure/DependencyInjection.cs` as `JwtOptions` com `ValidateOnStart` e a `ChaveDeAssinatura` como singleton (depends on T077, T075)
- [ ] T079 [US2] Implementar `Emitir` em `src/Solidaria.Identity.Infrastructure/Seguranca/EmissorDeTokenJwt.cs` com `JsonWebTokenHandler` e registrar `IEmissorDeToken` em `src/Solidaria.Identity.Infrastructure/DependencyInjection.cs` (depends on T071, T078)
- [ ] T080 [P] [US2] Implementar `ObterPorEmailAsync` com `AsNoTracking` em `src/Solidaria.Identity.Infrastructure/Persistencia/UsuarioRepository.cs` (depends on T073)
- [ ] T081 [P] [US2] Marcar `Email` e `Senha` como obrigatórios em `src/Solidaria.Identity.Application/Tokens/AutenticarUsuarioRequest.cs`, sem aplicar as regras do cadastro (depends on T074)
- [ ] T082 [P] [US2] Implementar `src/Solidaria.Identity.Application/Tokens/AutenticarUsuarioUseCase.cs` (depends on T072)
- [ ] T083 [US2] Criar `src/Solidaria.Identity.Api/Controllers/TokensController.cs` com `POST /tokens` anônimo, conforme contracts/openapi.yaml, e registrar `AutenticarUsuarioUseCase` em `src/Solidaria.Identity.Api/Program.cs` (depends on T068, T076, T079, T080, T081, T082)

**Checkpoint**: At this point, User Stories 1 AND 2 should both work independently

---

## Phase 5: User Story 3 - Outros serviços confiam no token (Priority: P1)

**Goal**: um serviço consumidor verifica sozinho, com as chaves públicas, se o token é autêntico, quem é a pessoa e qual é o seu perfil.

**Independent Test**: obter as chaves no endereço público, sem credencial, e validar um token do login, conferindo cada campo do contrato. Repetir com tokens adulterados e expirados.

### Tests for User Story 3

- [ ] T084 [P] [US3] Acrescentar a `tests/Solidaria.Identity.UnitTests/Seguranca/EmissorDeTokenJwtTests.cs` os casos de `ObterChavesPublicas`: uma chave, com o mesmo `kid` do token emitido e `n` e `e` iguais aos da chave configurada (depends on T079)
- [ ] T085 [P] [US3] Escrever `tests/Solidaria.Identity.UnitTests/Tokens/ObterChavesPublicasUseCaseTests.cs` com dublê: devolve em `Keys` as chaves do emissor
- [ ] T086 [P] [US3] Escrever `tests/Solidaria.Identity.IntegrationTests/Tokens/JwksTests.cs`: `GET /.well-known/jwks.json` sem credencial devolve 200, e cada chave tem só `kty`, `use`, `alg`, `kid`, `n` e `e`, com os valores do contracts/token.md
- [ ] T087 [P] [US3] Escrever `tests/Solidaria.Identity.IntegrationTests/Tokens/ValidacaoPorConsumidorTests.cs`, que valida como um consumidor, só com o JWKS e o contrato: aceita o token do login e lê `sub` e `role`; recusa conteúdo alterado, outra chave, token expirado, outro emissor e outro destinatário; aceita um token antigo depois de reiniciar a API com a mesma configuração (SC-005) (depends on T083)
- [ ] T088 [P] [US3] Acrescentar a `tests/Solidaria.Identity.IntegrationTests/Seguranca/AutorizacaoPadraoTests.cs` que uma rota inexistente devolve 404 com token válido e 401 com token adulterado (depends on T083)

### Implementation for User Story 3

- [ ] T089 [P] [US3] Implementar `ObterChavesPublicas` em `src/Solidaria.Identity.Infrastructure/Seguranca/EmissorDeTokenJwt.cs`, a partir só dos parâmetros públicos da chave (depends on T084)
- [ ] T090 [P] [US3] Implementar `src/Solidaria.Identity.Application/Tokens/ObterChavesPublicasUseCase.cs` (depends on T085)
- [ ] T091 [US3] Criar `src/Solidaria.Identity.Api/Controllers/JwksController.cs` com `GET /.well-known/jwks.json` anônimo e registrar `ObterChavesPublicasUseCase` em `src/Solidaria.Identity.Api/Program.cs` (depends on T086, T087, T089, T090)
- [ ] T092 [US3] Configurar em `src/Solidaria.Identity.Api/Program.cs` a validação do `JwtBearer` com a `ChaveDeAssinatura`, só `RS256`, emissor, destinatário, expiração e `RoleClaimType` igual a `role` (depends on T088, T091)

**Checkpoint**: User Stories 1, 2 e 3 funcionam. O contrato do token está publicado para os consumidores

---

## Phase 6: User Story 4 - Gestor inicial disponível desde a primeira execução (Priority: P2)

**Goal**: com nome, email e senha na configuração, a ONG já tem um GestorONG capaz de entrar assim que o serviço sobe.

**Independent Test**: iniciar com a base vazia e fazer login como gestor. Reiniciar e conferir que nada mudou. Iniciar com cada configuração inválida e conferir que o serviço não sobe.

### Tests for User Story 4

- [ ] T093 [P] [US4] Escrever `tests/Solidaria.Identity.UnitTests/Gestores/GarantirGestorInicialUseCaseTests.cs` com dublês: cria o gestor sem CPF quando não existe; não grava nada quando já existe; falha sem gravar quando o email é de um Doador; se a gravação lançar `ConflitoException`, relê a conta e segue se for gestor ou falha se for Doador (depends on T062)
- [ ] T094 [P] [US4] Escrever `tests/Solidaria.Identity.IntegrationTests/Inicializacao/GestorInicialTests.cs`: login do gestor logo após a primeira subida; 10 reinícios sem criar nem alterar conta (SC-007); outro nome e outra senha na configuração não mudam o gestor, e a senha original continua valendo; duas instâncias subindo juntas criam um só gestor, e as duas respondem (depends on T083)
- [ ] T095 [P] [US4] Escrever `tests/Solidaria.Identity.IntegrationTests/Inicializacao/ConfiguracaoDoGestorTests.cs` com `ProcessoDaApi`: nome, email e senha, cada um ausente e inválido, impedem a subida e a mensagem cita a configuração sem o valor, também quando o gestor já existe no banco; email de um Doador impede a subida, cita `GestorInicial:Email` e deixa a conta intacta (depends on T062, T063)

### Implementation for User Story 4

- [ ] T096 [P] [US4] Implementar `src/Solidaria.Identity.Application/Gestores/GarantirGestorInicialUseCase.cs`, com a corrida entre instâncias tratada como no R3 do research.md e sem CPF, conforme `Usuario.Cpf` em data-model.md (depends on T093, T080)
- [ ] T097 [P] [US4] Criar em `src/Solidaria.Identity.Infrastructure/Configuracao/` as classes `GestorInicialOptions.cs` e `GestorInicialOptionsValidator.cs`, que valida cada campo com o `Validar` dos value objects e cita `GestorInicial:Nome`, `GestorInicial:Email` ou `GestorInicial:Senha`. Registrá-las com `ValidateOnStart` em `src/Solidaria.Identity.Infrastructure/DependencyInjection.cs` (depends on T095)
- [ ] T098 [US4] Chamar `GarantirGestorInicialUseCase` em `src/Solidaria.Identity.Infrastructure/Inicializacao/InicializacaoHostedService.cs`, depois de preparar o banco, e registrar o use case em `src/Solidaria.Identity.Api/Program.cs` (depends on T094, T096, T097)

**Checkpoint**: o gestor entra na plataforma sem passo manual, e uma configuração inválida impede a subida

---

## Phase 7: User Story 5 - Verificação da saúde do serviço (Priority: P3)

**Goal**: o ambiente consulta, sem credencial, se o serviço está no ar e se está pronto.

**Independent Test**: consultar as duas indicações com o serviço normal e depois com o banco de dados indisponível.

### Tests for User Story 5

- [ ] T099 [P] [US5] Escrever `tests/Solidaria.Identity.IntegrationTests/Health/HealthTests.cs`: `/health/live`, `/health/ready` e `/health` devolvem 200 sem credencial, e `/health` traz `status` e `checks` no formato do contracts/openapi.yaml
- [ ] T100 [P] [US5] Escrever `tests/Solidaria.Identity.IntegrationTests/Health/HealthComBancoParadoTests.cs`, com um container só deste teste e porta de host fixa, porque a porta aleatória muda ao religar: com o banco parado, `live` 200 e `ready` e `/health` 503; com ele religado, os três voltam a 200 sem reiniciar a API

### Implementation for User Story 5

- [ ] T101 [US5] Criar `src/Solidaria.Identity.Api/Health/BancoHealthCheck.cs`, que chama `CanConnectAsync` com limite de 3 segundos, e registrá-lo em `src/Solidaria.Identity.Api/Program.cs` com a tag `ready` (depends on T099, T100)
- [ ] T102 [US5] Mapear em `src/Solidaria.Identity.Api/Program.cs` os endpoints anônimos `/health/live`, sem nenhuma checagem, `/health/ready` e `/health` (depends on T101)
- [ ] T103 [US5] Criar `src/Solidaria.Identity.Api/Health/HealthResponseWriter.cs` com o JSON de `/health` e usá-lo em `src/Solidaria.Identity.Api/Program.cs`. A resposta não inclui exceção nem connection string (depends on T102)

**Checkpoint**: All user stories should now be independently functional

---

## Phase 8: Polish & Cross-Cutting Concerns

**Purpose**: documentação da API, inspeção de vazamentos, imagem, publicação e README

- [ ] T104 [P] Escrever `tests/Solidaria.Identity.IntegrationTests/Documentacao/DocumentacaoDaApiTests.cs`: `/openapi/v1.json` e `/swagger/index.html` respondem sem credencial; o documento tem o esquema `Bearer` e as rotas de cadastro, login e JWKS com os status do contracts/openapi.yaml, sem exigir token nelas (depends on T092)
- [ ] T105 Publicar o documento OpenAPI anônimo em `src/Solidaria.Identity.Api/Program.cs`, com o esquema Bearer em `src/Solidaria.Identity.Api/Documentacao/BearerSecurityTransformer.cs`, que não o aplica aos endpoints anônimos (depends on T104, T103)
- [ ] T106 Servir o Swagger UI em `/swagger` em `src/Solidaria.Identity.Api/Program.cs`, antes de `UseAuthorization`, para a fallback policy não o bloquear (depends on T105)
- [ ] T107 [P] Escrever `tests/Solidaria.Identity.IntegrationTests/Seguranca/InspecaoDeSaidasTests.cs` com `ProcessoDaApi`: depois de cadastros, conflitos, logins aceitos e recusados e JSON malformado, stdout, stderr, respostas e conteúdo dos tokens não têm senha, CPF, email nem chave privada, e o token não aparece nos logs. Corrigir no mesmo commit o vazamento que aparecer (SC-006) (depends on T098, T092)
- [ ] T108 [P] Escrever `tests/Solidaria.Identity.IntegrationTests/Seguranca/InspecaoDeTelemetriaTests.cs`: no mesmo roteiro, as tags dos spans do ASP.NET Core e do `Npgsql` e as das métricas não têm senha, token, CPF nem email. Corrigir no mesmo commit o vazamento que aparecer (FR-031) (depends on T098, T092)
- [ ] T109 Criar `Dockerfile` multi-stage (`sdk:10.0` e `aspnet:10.0-noble-chiseled`) com `ENTRYPOINT` que aceite o argumento `migrate`, e `.dockerignore`. O estágio de build copia também `global.json`, `Directory.Build.props` e `.editorconfig` (depends on T106)
- [ ] T110 Acrescentar o `docker build` ao job de `.github/workflows/ci.yml`, depois dos testes (depends on T109, T045)
- [ ] T111 Acrescentar a `.github/workflows/ci.yml` o login no GHCR com `GITHUB_TOKEN` (`packages: write`) e o push das tags do SHA e `latest`, só em push na `main` (depends on T110)
- [ ] T112 [P] Atualizar `README.md`: o que o serviço faz, como desenvolver (`dotnet tool restore`, `dotnet husky install`, user-secrets, build e testes), links para os contratos e o repositório ops para subir tudo (depends on T109)
- [ ] T113 Executar as seções 1 a 8 de `specs/001-identity-service/quickstart.md` com a imagem real, conferindo se o Npgsql funciona sem as bibliotecas de Kerberos (R13 do research.md). Corrigir o que divergir (depends on T107, T108, T109)

---

## Phase 9: Manual (feita por uma pessoa)

**Purpose**: o que depende da conta do dono do repositório no GitHub. Nenhum agente deve executar esta fase

- [ ] T114 Depois do merge na `main` e da primeira publicação por `.github/workflows/ci.yml`, conferir no GitHub se o pacote `ghcr.io/reinaldogez/fiap-solidaria-identity` ficou público e, se não ficou, mudar a visibilidade nas configurações do pacote, o que só a interface web permite (depends on T111)

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: sem dependências
- **Foundational (Phase 2)**: depende do Setup e bloqueia todas as histórias
- **User Stories (Phase 3 a 7)**: dependem da Foundational
- **Polish (Phase 8)**: depende de todas as histórias
- **Manual (Phase 9)**: depende do merge na `main`

### User Story Dependencies

- **User Story 1 (P1)**: só da Foundational
- **User Story 2 (P1)**: usa o domínio, o hash e o repositório da US1. Os testes gravam as contas direto no banco, sem passar pelo cadastro
- **User Story 3 (P1)**: valida tokens emitidos pela US2
- **User Story 4 (P2)**: usa o domínio da US1 e o login da US2
- **User Story 5 (P3)**: só da Foundational

```text
Setup → Foundational ─┬→ US1 → US2 ─┬→ US3 ─┐
                      │             └→ US4 ─┼→ Polish → Manual
                      └→ US5 ───────────────┘
```

### Within Each User Story

- Testes escritos e falhando antes da implementação
- Domínio, depois infraestrutura e use cases, depois endpoints
- Entre um checkpoint e outro há testes vermelhos de propósito. O hook não roda testes, mas o CI roda: faça push nos checkpoints

### Parallel Opportunities

- **Setup**: T002, T003 e T004
- **Foundational**: os esqueletos depois de T016 e os testes da base, de T027 a T033
- **Histórias**: todos os testes [P] de uma mesma história. A US5 pode andar junto com as outras, com cuidado em `Program.cs`
- Tarefas que alteram `Program.cs` ou `DependencyInjection.cs` ficam em sequência
- Em paralelo na mesma pasta de trabalho, os commits continuam um de cada vez, porque o hook compila a solução inteira

---

## Parallel Example: User Story 1

```bash
# Testes de unidade juntos:
Task: "T046 NomeCompletoTests.cs"
Task: "T047 EmailTests.cs"
Task: "T048 CpfTests.cs"
Task: "T049 SenhaTests.cs"

# Value objects juntos:
Task: "T058 NomeCompleto.cs"
Task: "T059 Email.cs"
Task: "T060 Cpf.cs"
Task: "T061 Senha.cs"
```

## Parallel Example: User Story 2

```bash
Task: "T070 ChaveDeAssinaturaTests.cs"
Task: "T071 EmissorDeTokenJwtTests.cs"
Task: "T072 AutenticarUsuarioUseCaseTests.cs"
Task: "T074 LoginTests.cs"
```

## Parallel Example: User Story 3

```bash
Task: "T085 ObterChavesPublicasUseCaseTests.cs"
Task: "T086 JwksTests.cs"
Task: "T087 ValidacaoPorConsumidorTests.cs"
```

## Parallel Example: User Story 4

```bash
Task: "T093 GarantirGestorInicialUseCaseTests.cs"
Task: "T094 GestorInicialTests.cs"
Task: "T095 ConfiguracaoDoGestorTests.cs"
```

## Parallel Example: User Story 5

```bash
Task: "T099 HealthTests.cs"
Task: "T100 HealthComBancoParadoTests.cs"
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

- **Um commit por tarefa**, com a caixa da tarefa marcada neste arquivo no mesmo commit. O commit só entra com o hook de pre-commit passando. Antes de commitar, rode `dotnet csharpier format .`.
- **Padrão de código**: `.editorconfig`, `.gitattributes`, `.csharpierignore` e `Directory.Build.props` já existem. Só T002 e T003 mexem neles. Se o build acusar uma regra, corrija o código, nunca a regra, e não use `#pragma` nem `NoWarn`.
- **Esqueletos**: todo método ou propriedade calculada lança `NotImplementedException`. Dependências entram por construtor primário e são guardadas em campo (`private readonly IUsuarioRepository _usuarios = usuarios;`). Um parâmetro sem uso quebra o build com CS9113, e o construtor clássico, com IDE0290.
- **Testes**: nomes no formato `Metodo_Cenario_ResultadoEsperado`, com `Assert` do xUnit. Passe `TestContext.Current.CancellationToken` às chamadas assíncronas, porque o xUnit1051 quebra o build. Antes de commitar um teste, execute-o e confira que ele falha pelo motivo esperado.
- **Dados de teste**: chaves RSA e senhas de banco são geradas na execução. Nenhum segredo entra no repositório.
- [P] tasks = different files, no dependencies
- [Story] label maps task to specific user story for traceability
- Stop at any checkpoint to validate story independently
