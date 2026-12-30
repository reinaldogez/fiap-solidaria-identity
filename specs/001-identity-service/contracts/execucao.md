# Contrato de execução

Para o repositório `fiap-solidaria-ops`: o que a imagem do Identity oferece e o que precisa receber.

## Imagem

- `ghcr.io/reinaldogez/fiap-solidaria-identity`, com as tags do SHA completo do commit e `latest`.
- HTTP na porta **8080**. O TLS fica fora do container.
- Roda como usuário não-root (UID 1654) e não tem shell.

## Modos

| Argumentos do container | Comportamento |
| --- | --- |
| nenhum | Sobe a API |
| `migrate` | Aplica as migrations e termina: código 0 em caso de sucesso, diferente de zero em caso de falha |

No Kubernetes, use `args: ["migrate"]` e não altere `command`.

## Configuração

Variáveis de ambiente, que sobrescrevem o `appsettings.json`:

| Variável | Obrigatória | Padrão | Origem no ops | Descrição |
| --- | --- | --- | --- | --- |
| `Banco__ConnectionString` | sim | | Secret | Connection string do PostgreSQL. Não use `Include Error Detail` |
| `Banco__AplicarMigrationsNaSubida` | não | `false` | ConfigMap | `true` faz a API aplicar as migrations antes de abrir a porta |
| `Jwt__ChavePrivadaPem` | sim | | Secret | Chave RSA em PEM PKCS#8, com quebras de linha reais e no mínimo 2048 bits |
| `Jwt__ExpiracaoMinutos` | não | `60` | ConfigMap | Validade do token, inteiro positivo |
| `GestorInicial__Nome` | sim | | ConfigMap ou Secret | Nome do gestor |
| `GestorInicial__Email` | sim | | Secret | Email do gestor (dado pessoal) |
| `GestorInicial__Senha` | sim | | Secret | Senha do gestor, com as mesmas regras do cadastro |
| `OTEL_EXPORTER_OTLP_ENDPOINT` | não | | ConfigMap | Endereço do Collector. Sem ela, a telemetria não é exportada |

- O modo `migrate` só usa `Banco__ConnectionString`.
- Todas as instâncias devem receber a mesma chave privada.

## Migrations: duas opções

| | Na subida | Por Job |
| --- | --- | --- |
| Configuração | `Banco__AplicarMigrationsNaSubida=true` | padrão (`false`) e um Job com `args: ["migrate"]` |
| Várias instâncias | uma aplica, as outras esperam | só o Job aplica |
| Permissão no banco | a API precisa poder alterar o esquema | só o Job precisa |

Nas duas opções, é a API que cria o gestor inicial, depois de confirmar que não há migration pendente.

## Comportamento na subida

O container termina com código diferente de zero, sem abrir a porta, quando:

- falta uma configuração obrigatória ou ela é inválida;
- o banco está fora do ar;
- há migration pendente e a opção de aplicá-la está desligada;
- o email do gestor pertence a um Doador.

A mensagem no log identifica a causa sem mostrar segredos. Se a API subir antes do banco ou do Job, os reinícios são
esperados, e ela se recupera sozinha. Como a porta só abre no fim, a liveness probe precisa tolerar o tempo da subida
(por exemplo, com `startupProbe`).

## Health

| Endpoint | Uso | Banco fora do ar |
| --- | --- | --- |
| `/health/live` | liveness | 200 |
| `/health/ready` | readiness | 503 |
| `/health` | informativo, em JSON | 503 |

Todos são anônimos e devolvem 200 em funcionamento normal. A checagem do banco tem limite de 3 segundos, então o
`timeoutSeconds` da readiness deve ser maior que isso. O padrão do Kubernetes é 1 segundo.

## Telemetria

- Logs em JSON no stdout.
- Traces e métricas por OTLP, com `service.name` igual a `fiap-solidaria-identity`.
