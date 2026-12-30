# Implementation Plan: Serviço de Identidade da Conexão Solidária

**Branch**: `spec/identity` | **Date**: 2026-12-30 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/001-identity-service/spec.md`

## Summary

Uma API ASP.NET Core que cadastra doadores, autentica usuários com email e senha e emite tokens JWT RS256, com as
chaves públicas em `/.well-known/jwks.json`. Ela tem um banco PostgreSQL próprio com uma tabela (`usuarios`) e não
usa mensageria.

Antes de abrir a porta HTTP, o serviço valida a configuração, garante que o banco está com as migrations aplicadas e
cria o gestor inicial. Se algum desses passos falhar, o processo termina com erro e a porta nunca abre. As migrations
podem ser aplicadas pelo próprio serviço na subida (opção ligada por configuração) ou pela mesma imagem executada com
o argumento `migrate`, para uso em um Job.

As decisões e os seus motivos estão em [research.md](./research.md).

## Technical Context

**Language/Version**: C# / .NET 10 (LTS), ASP.NET Core 10

**Primary Dependencies**: EF Core 10 + Npgsql, EFCore.NamingConventions, `Microsoft.AspNetCore.Authentication.JwtBearer`,
BCrypt.Net-Next, `Microsoft.AspNetCore.OpenApi` + Swagger UI, Serilog, OpenTelemetry (OTLP). A Infrastructure referencia
`Microsoft.Bcl.Cryptography` 10.0.16 direto, porque a versão que o `JwtBearer` traz tem uma vulnerabilidade conhecida.
Versões em [research.md](./research.md#r12-pacotes-e-versões)

**Storage**: PostgreSQL, banco exclusivo do serviço

**Testing**: xUnit 2 pelo VSTest, com `Assert`, NSubstitute e Testcontainers (PostgreSQL)

**Target Platform**: container Linux, porta 8080, em Kubernetes local (MVP) e depois na AWS, com a mesma imagem

**Project Type**: web service (uma API)

**Performance Goals**: a spec não define meta de vazão. O custo dominante é o BCrypt, no cadastro e no login

**Constraints**: nenhum dado pessoal ou segredo em log, métrica, trace ou resposta; respostas de conflito idênticas
entre si, e as de login recusado também; toda diferença entre ambientes vem da configuração

**Scale/Scope**: 3 endpoints de negócio (cadastro, login e JWKS), 3 de health, 1 tabela

Não há itens NEEDS CLARIFICATION.

## Constitution Check

*GATE: conferido antes da Fase 0 e de novo depois da Fase 1.*

| Regra | Como o plano atende | Resultado |
| --- | --- | --- |
| A-I. Dono dos dados | Banco próprio; nenhuma chamada a outro serviço | OK |
| A-II. Contratos | JWT/JWKS em [contracts/token.md](./contracts/token.md); health, OTLP, configuração e imagem em [contracts/execucao.md](./contracts/execucao.md) | OK |
| A-III. Segurança e LGPD | Fallback policy exige token; Problem Details, logs e traces sem dado pessoal; segredos só por configuração | OK |
| A-IV. Observabilidade | OpenTelemetry por OTLP, sem exporter de fornecedor e sem label de alta cardinalidade. Collector, Prometheus e Grafana ficam no ops | OK |
| A-V. Entrega contínua | `ci.yml` em push e pull request, com publicação no GHCR em push na `main`; README aponta para o ops | OK |
| A-VI. Simplicidade | Só o que a spec pede; nenhuma tecnologia nova; nada específico de nuvem | OK |
| B-I. Clean Architecture e DDD | Quatro projetos por camada; `Domain` sem pacotes; value objects; exceções de domínio traduzidas em um só lugar | OK |
| B-II. Use cases e CQRS | Um `UseCase` por operação; sem mediator nem AutoMapper; `IUnitOfWork` no `DbContext` | OK |
| B-III. Validação e fail-fast | Borda, domínio e índice único no banco; Options com `ValidateOnStart` | OK |
| B-IV. Testes | Unidade para domínio e use cases; integração com Testcontainers para persistência, constraints e subida | OK |
| B-V. Qualidade | `Directory.Build.props`, `.editorconfig`, CSharpier, Husky.Net, Dockerfile multi-stage não-root | OK |
| C-I. Emissor único | Chave PKCS#8 por configuração; ausente ou inválida impede a subida; sem refresh token | OK |
| C-II. Credenciais | Cadastro só cria `Doador`; BCrypt; índices únicos; CPF só com dígitos. O CPF mascarado não se aplica: nenhuma resposta devolve CPF (FR-011, FR-031) | OK |
| C-III. Superfície | Anônimos: cadastro, login, JWKS, health e documentação da API (OpenAPI e Swagger UI). O resto exige token | OK |

**Antes da Fase 0**: aprovado, sem desvios.

**Depois da Fase 1**: aprovado. O desenho não trouxe desvios.

## Desenho

### Subida do serviço

1. As Options são validadas (`ValidateOnStart`): banco, chave de assinatura, validade do token e dados do gestor.
2. Um `IHostedService` prepara o banco:
   - com `Banco:AplicarMigrationsNaSubida` ligado, aplica as migrations;
   - desligado, só confere. Se houver migration pendente, falha com uma mensagem que diz como aplicá-la.
3. O mesmo `IHostedService` executa `GarantirGestorInicialUseCase`.
4. O Kestrel abre a porta 8080.

Uma falha em qualquer passo encerra o processo com código diferente de zero, e o Kubernetes tenta de novo. Isso inclui
banco fora do ar na subida. Como a porta só abre no fim, nenhum cadastro é aceito antes de o gestor existir.

Com o argumento `migrate`, o processo aplica as migrations e termina. Ele só precisa da connection string.

### Operações

| Operação | Classe | Entrada |
| --- | --- | --- |
| Cadastrar doador | `CadastrarDoadorUseCase` | `POST /doadores` |
| Fazer login | `AutenticarUsuarioUseCase` | `POST /tokens` |
| Publicar chaves | `ObterChavesPublicasUseCase` | `GET /.well-known/jwks.json` |
| Garantir gestor inicial | `GarantirGestorInicialUseCase` | subida do serviço |

O contrato HTTP está em [contracts/openapi.yaml](./contracts/openapi.yaml), e o modelo e as regras de validação em
[data-model.md](./data-model.md).

### Pontos que exigem cuidado

- **Respostas idênticas**: o ASP.NET Core põe um `traceId` diferente em cada Problem Details. Ele precisa ser removido,
  ou FR-009 e FR-014 falham.
- **Senha acima de 72 bytes**: o BCrypt.Net corta em silêncio. O cadastro recusa, e o login responde credencial
  inválida sem chamar o BCrypt.
- **Dado pessoal em log**: `Email`, `Cpf` e `Senha` devolvem `***` em `ToString()`, e os DTOs de entrada são classes,
  não records. A connection string não usa `Include Error Detail`, e o EF Core não usa `EnableSensitiveDataLogging`.
- **Nomes das claims**: `MapInboundClaims = false`, para `sub` e `role` não serem renomeados.

### Dockerfile e pipeline

- **Dockerfile** multi-stage: `sdk:10.0` para compilar e `aspnet:10.0-noble-chiseled` para executar (sem shell,
  usuário não-root, porta 8080).
- **`.github/workflows/ci.yml`**, um job, em todo push e pull request: restaura, confere a formatação, compila, roda
  todos os testes e gera a imagem. Só em push na `main` faz login no GHCR e publica
  `ghcr.io/reinaldogez/fiap-solidaria-identity` com as tags do SHA do commit e `latest`.

### Estratégia de testes

- **Unidade** (sem banco nem rede): value objects, `Usuario`, os use cases com dublês, hash de senha e emissão do token.
- **Integração** (PostgreSQL em Testcontainers e a API em memória): contrato HTTP, índices únicos com cadastros
  simultâneos, subida nos dois modos de migration, duas instâncias ao mesmo tempo, reinícios, configurações inválidas,
  health com o banco parado e religado, e a inspeção de logs e respostas do SC-006.

## Project Structure

### Documentation (this feature)

```text
specs/001-identity-service/
├── spec.md
├── plan.md              # este arquivo
├── research.md          # Fase 0: decisões
├── data-model.md        # Fase 1: entidade, regras e tabela
├── quickstart.md        # Fase 1: roteiro de validação
├── contracts/
│   ├── openapi.yaml     # contrato HTTP
│   ├── token.md         # contrato do JWT para os consumidores
│   └── execucao.md      # contrato com o repositório ops
├── checklists/
│   └── requirements.md
└── tasks.md             # gerado pelo /speckit-tasks
```

### Source Code (repository root)

```text
.
├── .config/dotnet-tools.json        # csharpier, husky, dotnet-ef
├── .github/workflows/ci.yml
├── .husky/                          # hook de pre-commit
├── .dockerignore
├── .editorconfig
├── Directory.Build.props
├── Dockerfile
├── global.json
├── Solidaria.Identity.slnx
├── src/
│   ├── Solidaria.Identity.Domain/
│   │   ├── Usuarios/                # Usuario, Perfil, Email, Cpf, Senha, NomeCompleto, IUsuarioRepository
│   │   └── Excecoes/                # DomainException, ConflitoException, NaoAutenticadoException
│   ├── Solidaria.Identity.Application/
│   │   ├── Abstracoes/              # IUnitOfWork, IHashDeSenha, IEmissorDeToken
│   │   ├── Doadores/                # CadastrarDoadorUseCase e DTOs
│   │   ├── Tokens/                  # AutenticarUsuarioUseCase, ObterChavesPublicasUseCase e DTOs
│   │   └── Gestores/                # GarantirGestorInicialUseCase
│   ├── Solidaria.Identity.Infrastructure/
│   │   ├── Persistencia/            # IdentityDbContext, mapeamento, repositório, Migrations/
│   │   ├── Seguranca/               # BCrypt, chave de assinatura, emissão do JWT
│   │   ├── Configuracao/            # Options e validadores
│   │   └── Inicializacao/           # migrations e gestor inicial
│   └── Solidaria.Identity.Api/
│       ├── Controllers/             # DoadoresController, TokensController, JwksController
│       ├── Erros/                   # exceções de domínio para Problem Details
│       ├── Health/
│       ├── appsettings.json
│       └── Program.cs
└── tests/
    ├── Solidaria.Identity.UnitTests/
    └── Solidaria.Identity.IntegrationTests/
```

**Structure Decision**: os quatro projetos por camada da constitution (B-I) e dois de teste, separados porque só os de
integração precisam de Docker. O modo `migrate` fica no `Program.cs` da Api, sem projeto nem imagem extra.

## Complexity Tracking

Nenhum desvio a justificar.
