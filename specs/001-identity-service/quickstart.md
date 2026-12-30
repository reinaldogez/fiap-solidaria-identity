# Quickstart: validação do serviço de identidade

Roteiro para conferir o serviço de ponta a ponta com a imagem real. Os comandos são para bash (no Windows, Git Bash).

**Pré-requisitos**: Docker em execução, .NET SDK 10, `openssl` e `curl`.

Contratos: [HTTP](./contracts/openapi.yaml), [token](./contracts/token.md) e [execução](./contracts/execucao.md).

## 1. Testes automatizados

```bash
dotnet tool restore
dotnet build
dotnet test
```

**Esperado**: build sem warnings e todos os testes passando. Os de integração sobem o próprio PostgreSQL.

## 2. Preparar o ambiente

Tudo é gerado na hora e fica só no terminal. Use o mesmo terminal até o fim.

```bash
docker build -t identity:local .
docker network create identity-net

export PGPASSWORD="$(openssl rand -hex 16)"
export POSTGRES_PASSWORD="$PGPASSWORD"
docker run -d --name identity-db --network identity-net \
  -e POSTGRES_PASSWORD -e POSTGRES_DB=identity postgres:17-alpine
until docker exec identity-db pg_isready -q -h localhost -U postgres; do sleep 1; done

export Banco__ConnectionString="Host=identity-db;Database=identity;Username=postgres;Password=$PGPASSWORD"
export Jwt__ChavePrivadaPem="$(openssl genpkey -algorithm RSA -pkeyopt rsa_keygen_bits:2048 2>/dev/null)"
export GestorInicial__Nome="Gestor Inicial"
export GestorInicial__Email="gestor@exemplo.com"
export GestorInicial__Senha="Aa1!$(openssl rand -hex 12)"

ENVS="-e Banco__ConnectionString -e Jwt__ChavePrivadaPem -e GestorInicial__Nome -e GestorInicial__Email -e GestorInicial__Senha"
```

## 3. Migrations e gestor inicial

**Banco sem migrations**: a API não sobe.

```bash
docker run --rm --network identity-net $ENVS identity:local; echo "código: $?"
```

**Esperado**: código diferente de 0 e mensagem sobre migrations pendentes.

**Como no Job**: o modo `migrate` só recebe a connection string.

```bash
docker run --rm --network identity-net -e Banco__ConnectionString identity:local migrate; echo "código: $?"
docker run -d --name identity-api --network identity-net -p 8080:8080 $ENVS identity:local
sleep 5
curl -i http://localhost:8080/health/ready
```

**Esperado**: código 0 e, depois, `200`.

**Na subida**: para validar a outra opção, execute a limpeza (seção 8), repita a seção 2 e suba a API sem o `migrate`,
acrescentando `-e Banco__AplicarMigrationsNaSubida=true`. O resultado deve ser o mesmo.

## 4. Cadastro

```bash
cadastrar() { curl -s -w '\n%{http_code}\n' -H 'Content-Type: application/json' -d "$1" http://localhost:8080/doadores; }

cadastrar '{"nome":"Maria","email":"maria@exemplo.com","cpf":"123.456.789-09","senha":"Senha@123","role":"GestorONG"}'
cadastrar '{"nome":"Maria","email":"MARIA@exemplo.com","cpf":"529.982.247-25","senha":"Senha@123"}'
cadastrar '{"nome":"Maria","email":"outra@exemplo.com","cpf":"12345678909","senha":"Senha@123"}'
cadastrar '{"nome":" ","email":"x","cpf":"111.111.111-11","senha":"curta"}'
```

**Esperado**, na ordem:

1. `201`, só com `id`.
2. `409` (email repetido).
3. `409` (CPF repetido), com corpo idêntico ao anterior.
4. `400`, com os quatro campos em `errors` e sem os valores enviados.

## 5. Login e token

```bash
entrar() { curl -s -w '\n%{http_code}\n' -H 'Content-Type: application/json' -d "{\"email\":\"$1\",\"senha\":\"$2\"}" http://localhost:8080/tokens; }

entrar MARIA@exemplo.com 'Senha@123'
entrar gestor@exemplo.com "$GestorInicial__Senha"
entrar maria@exemplo.com 'Errada@123'
entrar ninguem@exemplo.com 'Senha@123'
curl -s http://localhost:8080/.well-known/jwks.json
curl -s -o /dev/null -w '%{http_code}\n' http://localhost:8080/rota-qualquer
```

**Esperado**:

- Os dois primeiros devolvem `200`, com `tipo` igual a `Bearer` e `expiraEmSegundos` igual a `3600`. O conteúdo do token
  segue o [contrato](./contracts/token.md): `role` é `Doador` no primeiro, apesar do campo extra no cadastro, e
  `GestorONG` no segundo.
- Os dois seguintes devolvem `401` com corpo idêntico.
- O JWKS traz uma chave com o mesmo `kid` do token e só `n` e `e` como componentes.
- A rota desconhecida devolve `401`.

O Swagger UI fica em `http://localhost:8080/swagger`.

## 6. Saúde e reinício

```bash
saude() { for r in live ready; do curl -s -o /dev/null -w "$r: %{http_code}\n" "http://localhost:8080/health/$r"; done; }

docker stop identity-db;     saude
docker start identity-db;    sleep 5; saude
docker restart identity-api; sleep 5; entrar gestor@exemplo.com "$GestorInicial__Senha"
```

**Esperado**: com o banco parado, `live: 200` e `ready: 503`. Com ele de volta, os dois `200`, sem reiniciar a API. Depois
do reinício da API, o login do gestor continua funcionando.

## 7. Configuração inválida e logs

```bash
docker run --rm --network identity-net $ENVS -e GestorInicial__Senha=fraca identity:local; echo "código: $?"
docker run --rm --network identity-net $ENVS -e Jwt__ChavePrivadaPem=invalida identity:local; echo "código: $?"
docker run --rm --network identity-net $ENVS -e GestorInicial__Email=maria@exemplo.com identity:local; echo "código: $?"

docker logs identity-api 2>&1 | grep -ciE '@exemplo\.com|12345678909|123\.456\.789|Senha@123|PRIVATE KEY'
```

**Esperado**: os três terminam com código diferente de 0. As mensagens citam `GestorInicial:Senha`, `Jwt:ChavePrivadaPem`
e o email do gestor já usado por um Doador, sem mostrar os valores. O último comando mostra `0`.

## 8. Limpeza

```bash
docker rm -f identity-api identity-db
docker network rm identity-net
```

## 9. Pipeline

- Em um pull request, o workflow compila, testa e gera a imagem, sem publicar.
- Depois do merge na `main`, a imagem aparece no GHCR com as tags do SHA e `latest`.
