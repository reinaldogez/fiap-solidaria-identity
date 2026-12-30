# Conexão Solidária Constitution — fiap-solidaria-identity

Constitution do repositório `fiap-solidaria-identity`. Contém a base comum aos repositórios `fiap-solidaria-*`
(parte A), os padrões de código .NET (parte B), as regras do Identity (parte C) e a Governança. A cópia-mestra
completa, com as partes dos outros repos, fica em `fiap-solidaria-ops/docs/constitution.md`.

Contexto: MVP da plataforma "Conexão Solidária" para o Hackathon da Pós Tech FIAP (turma 11NETT, Grupo 36),
com entrega em 29/01/2027. O enunciado do hackathon é a fonte dos requisitos. As decisões de arquitetura ficam em
`fiap-solidaria-ops/docs/decisoes-mapa-servicos.md`, e a justificativa dos bancos em
`fiap-solidaria-ops/docs/justificativa-bancos-de-dados.md`.

As palavras DEVE, NÃO DEVE e PODE têm o sentido normativo de MUST, MUST NOT e MAY.

---

## A. Base comum (identity, campaigns e ops)

### A-I. Cada serviço é dono dos seus dados

- O sistema tem dois serviços: **Identity** (doadores, credenciais, roles, emissão de JWT) e **Campaigns**
  (campanhas, doações, Valor Total Arrecadado, painel público). O Campaigns roda em dois processos, a API e o
  Worker, que compartilham o banco do serviço. O **ops** não tem serviço: ele sobe a infraestrutura e os
  serviços.
- Cada serviço DEVE ter o seu próprio banco PostgreSQL. Um serviço NÃO DEVE ler nem escrever no banco de outro
  (database per service).
- O Redis pertence ao Campaigns e serve só de cache do Painel de Transparência. Ele NÃO DEVE ser a fonte da
  verdade de nenhum dado.
- A comunicação entre serviços é assíncrona, por eventos no RabbitMQ. A única chamada síncrona entre serviços
  é a busca das chaves públicas do JWT (JWKS) no Identity.
- Um serviço NÃO DEVE chamar outro por HTTP para validar regra de negócio. Se precisar de um dado que não é
  seu, a fronteira está errada e a decisão volta para a etapa de arquitetura.

**Por quê:** o enunciado exige microsserviços com comunicação assíncrona, e a separação do dado é o que torna
os serviços independentes de verdade.

### A-II. Contratos entre repositórios

O que um repo promete aos outros é fixo e só muda por emenda desta parte:

- **JWT:** assinado com RS256 pelo Identity, que publica as chaves públicas no JWKS. O contrato do token
  (claims e seus nomes, issuer, audience, expiração e a forma de validar) é definido na spec do identity, e os
  consumidores seguem o que ela publicar. Por isso o identity roda o Spec Kit antes do campaigns.
- **Validação do JWT:** todo serviço que recebe token DEVE validar assinatura (pelo JWKS), issuer, audience e
  expiração. O gateway (KrakenD) roteia, mas a segurança não depende dele.
- **Health das APIs:** `/health/live` (liveness, sem dependências), `/health/ready` (readiness) e `/health`
  (agregado, informativo).
- **Health do Worker:** arquivo de heartbeat verificado por probe `exec`. O Worker não abre porta HTTP.
- **Telemetria:** todo processo exporta traces e métricas por OTLP para o endereço da variável
  `OTEL_EXPORTER_OTLP_ENDPOINT`, e logs estruturados no stdout.
- **Configuração:** todo processo lê configuração de `appsettings.json` sobrescrito por variáveis de ambiente.
  O ops fornece os valores por ConfigMap (não sensíveis) e Secret (sensíveis).
- **Imagens:** cada processo é publicado em `ghcr.io/reinaldogez/<repo>[-<processo>]` com as tags do SHA do
  commit e `latest`.

**Por quê:** esses são os pontos em que um repo quebra o outro sem perceber. Fixá-los aqui permite que cada
repo rode o seu Spec Kit sem conhecer o código dos outros.

### A-III. Segurança, segredos e LGPD

- Autorização negada por padrão: todo endpoint exige autenticação, exceto os explicitamente anônimos.
- Senhas, hashes e tokens NÃO DEVEM aparecer em log, resposta, evento, métrica ou trace.
- CPF e email são dados pessoais. Eles NÃO DEVEM ser logados nem ir para evento, métrica ou trace. Endpoints
  públicos NÃO DEVEM devolver nenhum dado de doador.
- Segredos (chave privada RS256, senhas de banco, RabbitMQ e Redis) NÃO DEVEM estar em nenhum repositório. Eles
  são gerados por script do ops ou vêm de user-secrets em desenvolvimento.

**Por quê:** aplica o módulo de LGPD da Fase 5. Um segredo commitado em repo público é vazamento, mesmo em
projeto acadêmico.

### A-IV. Observabilidade desde o primeiro dia

- O fluxo é OpenTelemetry (OTLP) → OpenTelemetry Collector → Prometheus → Grafana. Nenhum serviço depende de
  exporter específico de fornecedor.
- Labels de métrica DEVEM ter baixa cardinalidade: nada de ids, emails ou valores.
- O Grafana DEVE ter pelo menos um dashboard com métricas reais da aplicação (requisições HTTP, CPU/memória dos
  pods e métricas de doação).

**Por quê:** o enunciado pede health/métricas e um dashboard com dados reais. O desenho com Collector é o
mesmo dos repos `fcg-*`.

### A-V. Entrega contínua

- Todo repo tem pipeline no GitHub Actions disparado em push e pull request. Nos repos de serviço, o pipeline
  compila, testa, gera a imagem Docker e, em push na `main`, publica no GHCR.
- Trabalho em branch própria, integrado à `main` por pull request com o CI verde.
- Cada repo tem um README. O do ops tem o passo a passo completo para subir tudo localmente, e os dos serviços
  apontam para ele.

**Por quê:** o enunciado exige CI com build e imagem a cada push na branch principal, e README com instruções
claras para a correção.

### A-VI. Simplicidade e escopo do MVP

- Implementar o que o enunciado pede e o que está em `decisoes-mapa-servicos.md`, e nada além disso.
- Fora do escopo do MVP: refresh token, GraphQL, Event Sourcing, front-end, multi-tenant, pagamento real,
  nuvem pública.
- Toda tecnologia ou dependência nova que não esteja nesta constitution DEVE ser justificada no `plan.md` e
  registrada nas decisões antes de entrar no repo.
- Entre duas soluções que atendem o requisito, vence a mais simples de explicar no vídeo de 15 minutos.

**Por quê:** o prazo é fixo e a avaliação olha a arquitetura aplicada. Complexidade sem requisito vira risco
de entrega e não vira nota.

---

## B. Padrões de código .NET (identity e campaigns)

### B-I. Clean Architecture com DDD

- Projetos por camada, com nomes `Solidaria.<Servico>.<Camada>`: `Domain`, `Application`, `Infrastructure`
  e `Api`, além dos projetos específicos de cada serviço (parte C).
- Regra de dependência: `Domain` não depende de nada; `Application` depende só de `Domain`;
  `Infrastructure` implementa as interfaces de `Domain` e `Application`; os hosts (`Api`) fazem só composição
  (DI, configuração, endpoints) e NÃO DEVEM conter regra de negócio.
- `Domain` NÃO DEVE referenciar EF Core, MassTransit, ASP.NET Core nem qualquer pacote de infraestrutura.
- Entidades protegem as próprias invariantes: setters privados, criação por fábrica estática `Criar(...)`
  que valida as regras, e `Reconstituir(...)` (sem validação) só para materialização pelo EF Core.
- Conceitos com regra própria são value objects imutáveis.
- Violação de regra de negócio lança exceção de domínio: `DomainException` (400), `NaoEncontradoException`
  (404), `ConflitoException` (409), `NaoAutenticadoException` (401) e `AcessoNegadoException` (403). Um
  middleware único da Api traduz essas exceções para Problem Details (`application/problem+json`).
- Linguagem ubíqua em português, igual ao enunciado. Sufixos técnicos em inglês: `UseCase`, `Repository`,
  `Controller`, `Event`, `Consumer`.

**Por quê:** é a estrutura do módulo de Clean Architecture da Fase 5 e a mesma dos repos `fcg-*`.

### B-II. Casos de uso explícitos e CQRS simples

- Cada operação da aplicação é uma classe `<Acao>UseCase` com um método `ExecutarAsync(...)`, registrada na DI
  e chamada diretamente pelo controller ou pelo consumer.
- Use cases de escrita alteram estado por repositório e confirmam com `IUnitOfWork` (implementado pelo
  `DbContext`). Use cases de leitura NÃO DEVEM alterar estado e PODEM ler projeções diretas com
  `AsNoTracking`.
- NÃO DEVE ser usada biblioteca de mediator (MediatR ou equivalente), nem AutoMapper. O mapeamento é manual
  (`XxxResponse.De(entidade)`). Comportamentos transversais, se surgirem, são decorators.
- DTOs de entrada e saída vivem em `Application`. Entidades de domínio NÃO DEVEM sair pela API.

**Por quê:** CQRS, Repository e Unit of Work são os padrões das Fases 3 e 5. Use cases explícitos deixam o fluxo
rastreável sem depender de bibliotecas que passaram a ter licença comercial.

### B-III. Validação em camadas e fail-fast

- A entrada é validada na borda (formato, obrigatoriedade, tamanho) antes de chegar ao use case.
- As regras de negócio vivem no domínio, nunca no controller.
- Unicidade é garantida por constraint no banco, além da checagem na aplicação. A violação da constraint vira
  `ConflitoException`.
- Toda configuração usa Options com `ValidateOnStart`. Configuração inválida DEVE derrubar o processo no
  startup, e não na primeira requisição.

**Por quê:** é o conteúdo da aula de Estratégias de Validação. A constraint fecha a condição de corrida que a
checagem só na aplicação deixa aberta.

### B-IV. Testes automatizados

- Testes de unidade (xUnit) DEVEM cobrir as invariantes do domínio e os use cases, sem banco, broker nem rede,
  e rodar no CI a cada push.
- Testes de integração com Testcontainers DEVEM cobrir persistência, constraints e mensageria do serviço.
- Asserções com o `Assert` do xUnit ou FluentAssertions fixado em 7.x (a 8 mudou para licença comercial).
  Dublês com Moq ou NSubstitute.
- Nome dos testes no formato `Metodo_Cenario_ResultadoEsperado`. Todo bug corrigido ganha um teste que o
  reproduz.

**Por quê:** os testes de unidade no domínio rodando no CI são bônus do enunciado.

### B-V. Qualidade de código e convenções

- .NET 10 com `Nullable` habilitado, `TreatWarningsAsErrors` e `EnforceCodeStyleInBuild` no
  `Directory.Build.props`. Estilo no `.editorconfig`, formatação com CSharpier, hook de pre-commit
  (Husky.Net) com `csharpier check`, `dotnet format style --verify-no-changes` e `dotnet build`.
- Ids `Guid` (`Guid.CreateVersion7()`), datas `DateTimeOffset` em UTC. Nomes no banco em snake_case
  (`EFCore.NamingConventions`). Migrations versionadas em `Infrastructure`.
- APIs REST com controllers, rotas em português no plural e OpenAPI com Swagger UI, incluindo o esquema
  Bearer, porque a demonstração do vídeo usa Swagger ou Postman.
- Logs estruturados com Serilog no console. Telemetria com OpenTelemetry, conforme A-II.
- Dockerfile multi-stage (SDK para build, runtime mínimo para execução), rodando como usuário não-root.
- Uma tarefa só está pronta com build sem warnings, testes passando e README atualizado quando muda o
  comportamento externo.

**Por quê:** repete o padrão de qualidade dos repos `fcg-*`.

### Stack .NET de referência

| Preocupação | Escolha |
| --- | --- |
| Runtime | .NET 10, ASP.NET Core |
| Persistência | PostgreSQL, EF Core + Npgsql, EFCore.NamingConventions |
| Autenticação | `Microsoft.AspNetCore.Authentication.JwtBearer` |
| Observabilidade | Serilog, OpenTelemetry (OTLP) |
| API | Controllers, `Microsoft.AspNetCore.OpenApi` + Swagger UI, Problem Details |
| Testes | xUnit, Testcontainers, FluentAssertions 7.x ou `Assert`, Moq ou NSubstitute |
| Qualidade | `.editorconfig`, CSharpier, Husky.Net |

---

## C. Identity

### C-I. Emissor único de identidade

- Só o Identity tem a chave privada RS256 (PEM PKCS#8, recebida por configuração). Ele assina os tokens e
  publica a chave pública no JWKS, conforme A-II.
- Chave ausente ou inválida DEVE impedir o startup.
- O MVP não tem refresh token. Um token expirado exige novo login.

### C-II. Credenciais e dados pessoais

- O cadastro de doador é anônimo e só cria usuários com a role `Doador`. A criação de `GestorONG` segue o
  mecanismo definido na spec do identity, nunca pelo cadastro público.
- Senha guardada só como hash BCrypt. Login com credencial inválida devolve a mesma resposta para email
  inexistente e senha errada.
- Email e CPF são únicos, garantidos por constraint `UNIQUE` (ver B-III).
- O CPF é validado (formato e dígitos verificadores), guardado só com dígitos e devolvido mascarado
  (`***.456.789-**`).

### C-III. Superfície da API

- Endpoints anônimos: cadastro de doador, login, JWKS, health e documentação da API (OpenAPI e Swagger UI).
  Todo o resto exige token.

**Por quê:** RS256 com JWKS é o padrão do `fcg-identity`, e o Identity é o único repo que guarda credenciais
e dados pessoais.

---

## Governança

- Esta constitution prevalece sobre qualquer outra convenção do repositório `fiap-solidaria-identity`.
- As partes A e B só mudam na cópia-mestra do ops, por pull request, e são replicadas na mesma versão em todos
  os repos a que se aplicam.
- A parte C pode ser alterada neste repo, inclusive pelo `/speckit-constitution`. A mudança é copiada de volta
  para a cópia-mestra no mesmo pull request ou no seguinte.
- Se o `/speckit-constitution` alterar a parte A ou B neste repo, a alteração DEVE ser revertida ou levada para
  a cópia-mestra antes do merge.
- Todo `plan.md` DEVE ter a seção "Constitution Check", conferindo as partes A, B e C. Desvio só com
  justificativa registrada na tabela de complexidade do plano.
- A versão segue SemVer e é única para a cópia-mestra. MAJOR quando um princípio é removido ou redefinido;
  MINOR quando um princípio ou regra é acrescentado; PATCH para esclarecimento de texto.

**Version**: 2.1.0 | **Ratified**: 2026-12-05 | **Last Amended**: 2026-12-30
