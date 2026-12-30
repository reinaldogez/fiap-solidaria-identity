# Research: Serviço de Identidade

**Data**: 2026-12-30 | **Plano**: [plan.md](./plan.md)

A constitution já define a stack, então este documento registra só as escolhas que ela deixa em aberto.

Os itens marcados com **(testado)** foram conferidos em um protótipo descartável com .NET 10 e, quando dependem do
banco, com PostgreSQL 17.

## R1. Aplicação das migrations

**Decisão**: a mesma imagem atende às duas formas.

- `Banco__AplicarMigrationsNaSubida=true`: o serviço aplica as migrations antes de abrir a porta. O padrão é `false`.
- Argumento `migrate`: o processo aplica as migrations e termina com código 0. Só exige a connection string.

**Motivo**: o ops escolhe sem mudança de código nem segunda imagem. Com várias instâncias subindo juntas, o EF Core 10
com Npgsql trava a tabela de histórico durante a migração, então uma aplica e as outras esperam **(testado)**.

**Alternativas**: migration bundle ou script SQL, que exigem outro artefato no pipeline; projeto separado para migrar,
que exige outra imagem.

## R2. Banco sem migrations quando a opção está desligada

**Decisão**: a subida consulta as migrations pendentes. Se houver alguma, o processo falha com uma mensagem que indica
o comando `migrate` e a opção de configuração. O mesmo vale para banco fora do ar na subida.

**Motivo**: garante que o gestor só é criado depois das migrations. O Kubernetes já reinicia o container que falha,
então não é preciso escrever laço de espera. Consequência: se o serviço subir antes do Job ou do banco, o pod reinicia
algumas vezes até eles ficarem prontos.

**Alternativas**: esperar em laço dentro do processo, que duplica o que o Kubernetes faz; abrir a porta e inicializar em
segundo plano, que permitiria um cadastro com o email do gestor antes de ele existir e contraria "não inicia" (FR-019).

## R3. Momento da criação do gestor

**Decisão**: um `IHostedService` prepara o banco e chama `GarantirGestorInicialUseCase`. O Job só aplica migrations; o
gestor é sempre criado pelo serviço.

**Motivo**: o host valida as Options, executa os hosted services e só depois abre a porta **(testado)**. Assim, uma
chave inválida impede a subida antes de qualquer escrita no banco.

**Corrida entre instâncias**: as duas podem tentar inserir. O índice único deixa passar uma. A outra recebe
`ConflitoException`, relê a conta pelo email e segue se for `GestorONG` ou falha se for `Doador`.

**Alternativa**: gravar o gestor em uma migration (seed do EF Core), que fixaria a senha em arquivo versionado.

## R4. Validação com todos os campos de uma vez

**Decisão**: cada value object tem `Validar(string?)`, que devolve o motivo da recusa ou `null`, e `Criar(string)`, que
lança `DomainException`. O DTO de entrada usa `[Required]` e implementa `IValidatableObject`, chamando `Validar`. O
validador das Options do gestor chama o mesmo método (FR-018).

**Motivo**: a regra fica só no domínio, e a borda informa todos os campos com problema (FR-008).

**Detalhes (testado)**:

- `MvcOptions.ValidateComplexTypesIfChildValidationFails = true`: sem isso, um campo ausente esconde os outros erros.
- `SystemTextJsonValidationMetadataProvider`: usa os nomes do JSON nos erros.
- `AllowInputFormatterExceptionMessages = false`: evita que a mensagem de JSON malformado repita parte do conteúdo.
- Campos desconhecidos, como `role`, são ignorados pelo `System.Text.Json` por padrão.

**Alternativa**: FluentValidation, que não está na constitution.

## R5. Erros em Problem Details

**Decisão**: um único `IExceptionHandler` traduz as exceções de domínio. O `traceId` é removido em
`CustomizeProblemDetails`.

**Motivo**: o `traceId` muda a cada requisição e tornaria as respostas diferentes (FR-009, FR-014, SC-004). Sem ele, o
corpo é idêntico **(testado)**. O identificador continua nos logs. Erros inesperados devolvem 500 genérico.

São criadas só as exceções usadas: `DomainException`, `ConflitoException` e `NaoAutenticadoException`.

## R6. Unicidade de email e CPF

**Decisão**: uma consulta única verifica email ou CPF antes de inserir. Índices únicos no banco fecham a corrida. O
`SaveChangesAsync` traduz a violação de unicidade do PostgreSQL (`23505`) para a mesma `ConflitoException`, com o mesmo
texto.

**Motivo**: email e CPF são gravados já normalizados, então um índice único simples basta. O Npgsql omite por padrão os
valores da mensagem de erro da constraint. `Include Error Detail` desfaz essa proteção e não deve ser usado.

**Alternativa**: extensão `citext` para o email, desnecessária com o valor normalizado.

## R7. Senha

**Decisão**: BCrypt.Net-Next com o fator de custo padrão da biblioteca (11). `Verificar` devolve falso para senha acima
de 72 bytes em UTF-8.

**Motivo**: a biblioteca aceita senhas maiores e ignora o excedente **(testado)**: uma senha de 72 bytes seguida de
qualquer texto seria aceita no login. O cadastro recusa pelo value object `Senha` (FR-006).

## R8. Token e JWKS

**Decisão**: emissão com `JsonWebTokenHandler`. `iss` e `aud` são constantes no código. `kid` é o thumbprint da chave
pública (RFC 7638). O JWKS publica uma chave. A chave privada deve ter pelo menos 2048 bits.

**Motivo**: `iss` e `aud` são literais do contrato e não variam por ambiente. O thumbprint depende só da chave, então
continua igual depois de reiniciar e entre instâncias **(testado)**. A biblioteca é a mesma usada pelo `JwtBearer`.

**Consequência**: trocar a chave invalida os tokens já emitidos. A rotação com duas chaves não foi pedida.

## R9. Autorização sem endpoint protegido

**Decisão**: configurar `JwtBearer` com a própria chave pública e a fallback policy que exige usuário autenticado. Os
endpoints anônimos são marcados um a um.

**Motivo**: hoje todos os endpoints de negócio são anônimos, mas A-III pede negação por padrão. Um endpoint novo já
nasce protegido. Efeito visível: rota inexistente sem token devolve 401, e com token devolve 404 **(testado)**.

## R10. Rotas

**Decisão**: `POST /doadores` e `POST /tokens`, sem prefixo.

**Motivo**: a constitution pede rotas em português no plural. O login cria um token, e `tokens` é usado em português. Um
prefixo público, se existir, é decisão do gateway.

**Alternativas**: `/auth/login`, fora do padrão; `/sessoes`, porque o serviço não mantém sessão.

## R11. Observabilidade e health

**Decisão**:

- Logs em JSON no stdout com Serilog. Os logs de requisição do ASP.NET Core ficam em `Warning`, e o Serilog registra uma
  linha por requisição, sem corpo nem query string.
- Traces e métricas do ASP.NET Core e do runtime por OTLP, e traces do Npgsql pela fonte `Npgsql`, sem pacote extra. O
  exporter só é ligado quando `OTEL_EXPORTER_OTLP_ENDPOINT` existe.
- Health com os health checks do ASP.NET Core. A checagem do banco é uma classe pequena que chama `CanConnectAsync`, com
  limite de 3 segundos.

**Motivo**: atende A-II com o mínimo. Sem o endereço OTLP, desenvolvimento e testes não tentam conectar em nada.

## R12. Pacotes e versões

O .NET 11 já foi lançado, mas a constitution fixa o .NET 10. Os pacotes do ecossistema .NET ficam na linha 10.x. Versões
disponíveis no NuGet em 2026-12-30:

| Pacote | Versão | Projeto |
| --- | --- | --- |
| `Npgsql.EntityFrameworkCore.PostgreSQL` | 10.0.4 | Infrastructure |
| `Microsoft.EntityFrameworkCore.Relational` | 10.0.16 | Infrastructure |
| `EFCore.NamingConventions` | 10.0.1 | Infrastructure |
| `Microsoft.EntityFrameworkCore.Design` e ferramenta `dotnet-ef` | 10.0.16 | Api (só desenvolvimento) |
| `BCrypt.Net-Next` | 4.2.1 | Infrastructure |
| `Microsoft.IdentityModel.JsonWebTokens` | 8.19.2, a que o `JwtBearer` 10.0.16 traz | Infrastructure |
| `Microsoft.Bcl.Cryptography` | 10.0.16 | Infrastructure |
| `Microsoft.AspNetCore.Authentication.JwtBearer` | 10.0.16 | Api |
| `Microsoft.AspNetCore.OpenApi` | 10.0.16 | Api |
| `Swashbuckle.AspNetCore.SwaggerUI` | 10.3.1 | Api |
| `Serilog.AspNetCore` | 10.0.0 | Api |
| `OpenTelemetry.Extensions.Hosting`, `.Exporter.OpenTelemetryProtocol`, `.Instrumentation.AspNetCore`, `.Instrumentation.Runtime` | 1.22.0 | Api |
| `xunit` | 2.9.3 | testes |
| `xunit.runner.visualstudio` | 4.0.2 | testes |
| `Microsoft.NET.Test.Sdk` | 18.13.0 | testes |
| `NSubstitute` | 6.2.0 | UnitTests |
| `Testcontainers.PostgreSql` | 4.17.0 | IntegrationTests |
| `Microsoft.AspNetCore.Mvc.Testing` | 10.0.16 | IntegrationTests |
| Ferramentas `csharpier` e `husky` | 1.4.3 e 0.9.2 | repositório |

**xUnit 2 pelo VSTest (testado)**: é o padrão dos outros projetos, e a ferramenta que executa as tarefas roda
`dotnet test <csproj>` e lê a saída do VSTest. O `xunit.v3` 4 não serve, porque só roda pelo Microsoft.Testing.Platform.
Por isso, o `global.json` não define `test.runner`. O `xunit.runner.visualstudio` 4.0.2 também executa testes do xUnit 2.

**`Microsoft.Bcl.Cryptography` (testado)**: é dependência transitiva do `JwtBearer`, na versão 10.0.2, que tem a
vulnerabilidade [GHSA-jhxf-6qff-p2jg](https://github.com/advisories/GHSA-jhxf-6qff-p2jg). O aviso NU1903 vira erro com
`TreatWarningsAsErrors`. A referência direta à 10.0.16, a primeira versão corrigida, resolve.

**`Microsoft.EntityFrameworkCore.Relational` (testado)**: o provider do Npgsql traz o EF Core 10.0.15, e o `Design` leva só
a Api para a 10.0.16. Sem a referência direta, a DLL da Api copiada para a saída dos testes não carrega e o processo
termina com `FileNotFoundException`. A versão deve ser sempre a mesma do `Design`.

**Infrastructure**: usa o `FrameworkReference` de `Microsoft.AspNetCore.App` para ter Options e `IHostedService` sem
pacotes extras.

**Nenhuma tecnologia nova**: a tabela só escolhe os pacotes que materializam o que a constitution cita. Ela não nomeia
`Microsoft.AspNetCore.Mvc.Testing`, que faz parte do ASP.NET Core e sobe a API em memória nos testes de integração.

## R13. Imagem

**Decisão**: `aspnet:10.0-noble-chiseled`, com `InvariantGlobalization` ligado no projeto.

**Motivo**: é a variante mínima oficial. Já roda como usuário não-root e escuta na 8080. Ela não traz ICU, e ligar o modo
invariante no projeto faz o desenvolvimento se comportar como o container.

**Consequência**: não há shell na imagem, então probes `exec` e `kubectl exec` com shell não funcionam. As probes usam
HTTP.

**A conferir na implementação**: a imagem não traz as bibliotecas de Kerberos, que o Npgsql pode tentar carregar. O
[quickstart](./quickstart.md) exercita a imagem real contra o banco para revelar isso.

## R14. Pipeline

**Decisão**: um job no `ubuntu-latest` com `docker build` e `docker push` direto, e só duas actions, `actions/checkout`
(v7) e `actions/setup-dotnet` (v6). A publicação usa o `GITHUB_TOKEN` com `packages: write`.

**Motivo**: a imagem publicada é a mesma gerada depois dos testes, sem recompilar. O runner já tem Docker, usado também
pelo Testcontainers. Nenhum segredo precisa ser cadastrado.

**Passo manual, uma vez**: conferir se o pacote ficou público no GHCR depois da primeira publicação. Se ficar privado, o
cluster precisa de credencial para baixar a imagem.

## R15. Versão do PostgreSQL

**Decisão**: PostgreSQL 17, a mesma versão do repositório ops. Os testes e o quickstart usam `postgres:17-alpine`.

**Motivo**: os testes rodam contra a mesma versão principal que o serviço encontra no cluster.
