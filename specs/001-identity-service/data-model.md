# Data Model: Serviço de Identidade

**Plano**: [plan.md](./plan.md) | **Spec**: [spec.md](./spec.md)

## Usuario

Única entidade persistida.

| Campo | Tipo no domínio | Regra |
| --- | --- | --- |
| `Id` | `Guid` | `Guid.CreateVersion7()`, gerado na criação |
| `Nome` | `NomeCompleto` | obrigatório |
| `Email` | `Email` | obrigatório, único entre todos os perfis |
| `Cpf` | `Cpf?` | obrigatório no `Doador`, ausente no `GestorONG`, único |
| `SenhaHash` | `string` | hash BCrypt |
| `Perfil` | `Perfil` | `Doador` ou `GestorONG` |

**Criação**: duas fábricas, no lugar de um único `Criar(...)`, para que a assinatura garanta a regra do CPF (FR-017).

- `Usuario.CriarDoador(nome, email, cpf, senhaHash)`
- `Usuario.CriarGestorOng(nome, email, senhaHash)`

Nenhuma recebe o perfil como parâmetro (FR-007).

**Estados**: não há transições. O usuário não é alterado nem excluído nesta feature.

**Materialização**: o EF Core usa o construtor privado de `Usuario`. Os value objects são refeitos nos conversores com
`Reconstituir(...)`, sem validar de novo.

## Value objects

Todos são imutáveis e têm `Validar(string?)`, que devolve o motivo da recusa ou `null`, e `Criar(string)`.

| Value object | Normalização | Regras |
| --- | --- | --- |
| `NomeCompleto` | remove espaços das pontas | 1 a 200 caracteres; sem caracteres de controle |
| `Email` | remove espaços das pontas; minúsculas (cultura invariante) | até 254 caracteres; uma `@`; parte local preenchida; domínio com ponto e sem partes vazias; sem espaços nem caracteres de controle |
| `Cpf` | só os 11 dígitos | entrada com 11 dígitos ou `000.000.000-00`; só dígitos ASCII; não pode ter todos iguais; dígitos verificadores corretos |
| `Senha` | nenhuma | mínimo de 8 caracteres; ao menos uma letra, um número e um caractere especial; máximo de 72 bytes em UTF-8 |

- Caractere especial é o que não é letra, número nem espaço. Letras acentuadas contam como letras.
- A proibição de caracteres de controle detalha a spec: o PostgreSQL recusa o caractere nulo em texto, o que viraria um
  erro 500.
- `Senha` existe só em memória, entre a entrada e o cálculo do hash. Nunca é persistida.
- `Email`, `Cpf` e `Senha` devolvem `***` em `ToString()`.

As regras valem para o cadastro e para a configuração do gestor. O login não aplica as regras de `Senha`: email
malformado ou senha fora das regras recebe a resposta de credencial inválida.

## Tabela `usuarios`

| Coluna | Tipo | Nulo | Restrição |
| --- | --- | --- | --- |
| `id` | `uuid` | não | chave primária |
| `nome` | `varchar(200)` | não | |
| `email` | `varchar(254)` | não | índice único `ix_usuarios_email` |
| `cpf` | `varchar(11)` | sim | índice único `ix_usuarios_cpf` |
| `senha_hash` | `varchar(60)` | não | |
| `perfil` | `varchar(20)` | não | gravado como texto |

- **Unicidade**: o EF Core cria índices únicos, o mecanismo do PostgreSQL por trás de uma constraint `UNIQUE`. A violação
  gera o mesmo erro (`23505`). Vários gestores podem ter `cpf` nulo.
- **`ck_usuarios_perfil_cpf`**: `(perfil = 'Doador' AND cpf IS NOT NULL) OR (perfil = 'GestorONG' AND cpf IS NULL)`.
  Garante FR-001 e FR-017 também no banco.

## Conceitos não persistidos

- **Token de acesso**: existe só na resposta do login. Contrato em [contracts/token.md](./contracts/token.md).
- **Chave de assinatura**: lida da configuração e mantida em memória. Só a parte pública sai do serviço.
