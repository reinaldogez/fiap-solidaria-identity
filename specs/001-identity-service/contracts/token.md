# Contrato do token

Para quem consome o token do `fiap-solidaria-identity`: o Campaigns e o gateway. Este documento e o JWKS bastam para
validar um token, sem outra consulta ao Identity.

Os nomes e valores são literais. Mudança só com acordo dos consumidores.

## Formato

JWT assinado com RS256, enviado no header `Authorization: Bearer <token>`.

**Cabeçalho**

| Campo | Valor |
| --- | --- |
| `alg` | `RS256` |
| `typ` | `JWT` |
| `kid` | identificador da chave publicada que assinou o token |

**Conteúdo**

| Claim | Tipo | Valor |
| --- | --- | --- |
| `sub` | texto | identificador do usuário (UUID) |
| `jti` | texto | identificador do token, diferente em cada emissão |
| `role` | texto, um só valor | `GestorONG` ou `Doador` |
| `iss` | texto | `fiap-solidaria-identity` |
| `aud` | texto | `fiap-solidaria` |
| `exp` | número (segundos Unix) | expiração, 60 minutos após a emissão por padrão |
| `iat`, `nbf` | número (segundos Unix) | instante da emissão |

Não há outras claims. O token não traz nome, email, CPF nem outro dado pessoal.

## Chaves públicas

`GET /.well-known/jwks.json`, sem autenticação:

```json
{
  "keys": [
    { "kty": "RSA", "use": "sig", "alg": "RS256", "kid": "<kid>", "n": "<módulo>", "e": "AQAB" }
  ]
}
```

- `kid` depende só da chave. Reiniciar o serviço com a mesma configuração não muda nada.
- O consumidor deve escolher a chave pelo `kid` e aceitar uma lista com mais de uma.

## O que o consumidor deve validar

1. Assinatura, com a chave do `kid`, aceitando só `RS256`.
2. `iss` igual a `fiap-solidaria-identity`.
3. `aud` igual a `fiap-solidaria`.
4. `exp`. Recomenda-se tolerância de relógio de até 60 segundos.

Depois disso, `sub` identifica a pessoa e `role` define o que ela pode fazer.

Não há revogação: um token vale até expirar.

## Observações para consumidores .NET

- Use `MapInboundClaims = false` e `RoleClaimType = "role"`. Sem isso, o ASP.NET Core renomeia as claims.
- O padrão de `ClockSkew` é de 5 minutos, acima do recomendado.
- O Campaigns valida o token com as chaves buscadas direto no endereço do JWKS, sem configurar `Authority`. O Identity
  **não** publica o documento de discovery OIDC, de que o `Authority` depende.
