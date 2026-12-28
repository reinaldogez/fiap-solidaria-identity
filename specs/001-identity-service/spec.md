# Feature Specification: Serviço de Identidade da Conexão Solidária

**Feature Branch**: `spec/identity`

**Created**: 2026-12-28

**Status**: Draft

**Input**: User description: "Serviço de identidade da Conexão Solidária, a plataforma de doações da ONG Esperança Solidária. Ele cadastra doadores, autentica usuários e emite o token que os outros serviços usam para saber quem é a pessoa e o que ela pode fazer." (os requisitos detalhados da descrição estão em Requirements)

As palavras DEVE, NÃO DEVE e PODE têm o sentido normativo definido na constitution.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Cadastro de doador (Priority: P1)

Uma pessoa que quer doar informa nome completo, email, CPF e senha, sem precisar de login, e passa a ter uma conta de Doador.

**Why this priority**: sem doador cadastrado não há quem doe. É a porta de entrada da plataforma.

**Independent Test**: enviar um cadastro válido e conferir que a conta foi criada com o perfil Doador e que a resposta traz só o identificador. Depois enviar cadastros inválidos e repetidos e conferir as recusas.

**Acceptance Scenarios**:

1. **Given** email e CPF ainda não cadastrados, **When** a pessoa envia os quatro campos válidos, **Then** a conta é criada com o perfil Doador e a resposta contém só o identificador do doador.
2. **Given** um CPF válido, **When** ele é enviado com pontuação (`123.456.789-09`) ou sem (`12345678909`), **Then** o cadastro é aceito e as duas formas contam como o mesmo CPF.
3. **Given** que falta um campo obrigatório ou que email, CPF ou senha não atendem às regras, **When** a pessoa envia o cadastro, **Then** ele é recusado com a indicação de quais campos corrigir, e nenhuma conta é criada.
4. **Given** uma conta com o email `maria@exemplo.com`, **When** alguém se cadastra com `Maria@Exemplo.com` e outro CPF, **Then** o cadastro é recusado por conflito.
5. **Given** uma conta existente, **When** alguém repete só o email, só o CPF ou os dois, **Then** as três recusas são idênticas e não dizem qual dado se repetiu.
6. **Given** um cadastro válido que inclui também um campo pedindo o perfil GestorONG, **When** ele é enviado, **Then** a conta criada é de Doador.

---

### User Story 2 - Login e emissão do token (Priority: P1)

Um Doador ou GestorONG informa email e senha e recebe um token de acesso para usar nos outros serviços da plataforma.

**Why this priority**: o token é o que dá acesso às operações protegidas da plataforma.

**Independent Test**: com uma conta existente, fazer login e conferir o token, o tipo e a validade devolvidos. Depois comparar as respostas para email inexistente e senha errada.

**Acceptance Scenarios**:

1. **Given** uma conta de Doador, **When** a pessoa informa email e senha corretos, **Then** recebe o token de acesso com o perfil `Doador`, o tipo e a validade em segundos.
2. **Given** a conta do GestorONG, **When** ele informa email e senha corretos, **Then** recebe um token com o perfil `GestorONG`.
3. **Given** uma conta cadastrada com `maria@exemplo.com`, **When** a pessoa faz login com `MARIA@exemplo.com` e a senha correta, **Then** o login é aceito.
4. **Given** um email que não existe e, em outra tentativa, um email existente com senha errada, **When** o login é feito nos dois casos, **Then** as respostas são iguais em status e conteúdo.
5. **Given** a validade padrão, **When** o login é aceito, **Then** a validade informada é de 3600 segundos.

---

### User Story 3 - Outros serviços confiam no token (Priority: P1)

Um serviço da plataforma recebe um token e verifica sozinho, com as chaves públicas do serviço de identidade, se ele é autêntico, quem é a pessoa e qual é o seu perfil.

**Why this priority**: é o contrato entre os repositórios. Se ele falhar ou mudar, os outros serviços param de autorizar usuários.

**Independent Test**: obter as chaves no endereço público, sem credencial, e validar com elas um token emitido no login, conferindo cada campo do contrato. Repetir com tokens adulterados e expirados.

**Acceptance Scenarios**:

1. **Given** um token recém-emitido, **When** um consumidor o valida só com as chaves públicas e o contrato, **Then** assinatura, emissor, destinatário e validade conferem, e ele obtém o identificador e o perfil do usuário.
2. **Given** um token com conteúdo alterado, assinado por outra chave ou expirado, **When** um consumidor o valida, **Then** a validação falha.
3. **Given** qualquer token emitido, **When** o seu conteúdo é lido, **Then** não há nome, email, CPF nem outro dado pessoal.
4. **Given** uma chamada sem credencial, **When** ela acessa `/.well-known/jwks.json`, **Then** recebe as chaves públicas e nenhum componente da chave privada.
5. **Given** um token ainda válido, **When** o serviço de identidade reinicia com a mesma configuração, **Then** o token continua sendo aceito pelos consumidores.

---

### User Story 4 - Gestor inicial disponível desde a primeira execução (Priority: P2)

Quem opera a plataforma informa nome, email e senha do gestor na configuração, e a ONG já tem um GestorONG capaz de entrar assim que o serviço sobe.

**Why this priority**: sem gestor ninguém administra campanhas, mas cadastro, login de doadores e validação do token funcionam e podem ser demonstrados antes disso.

**Independent Test**: iniciar o serviço com a base vazia e fazer login como gestor. Reiniciar e conferir que nada mudou. Iniciar com cada configuração inválida e conferir que o serviço não sobe.

**Acceptance Scenarios**:

1. **Given** uma base sem o gestor e uma configuração válida, **When** o serviço inicia, **Then** existe um GestorONG com os dados configurados, sem CPF, e ele consegue fazer login.
2. **Given** um gestor já criado, **When** o serviço reinicia, **Then** continua existindo um só gestor com aquele email, com os mesmos dados.
3. **Given** um gestor já criado, **When** o serviço reinicia com outro nome ou outra senha na configuração e o mesmo email, **Then** o gestor não é alterado e a senha original continua valendo.
4. **Given** nome, email ou senha do gestor ausente ou inválido, **When** o serviço é iniciado, **Then** ele não sobe e informa qual configuração corrigir, sem mostrar a senha.
5. **Given** que o email configurado pertence a um Doador, **When** o serviço é iniciado, **Then** ele não sobe, e a conta continua com o perfil Doador e sem nenhuma alteração.

---

### User Story 5 - Verificação da saúde do serviço (Priority: P3)

O ambiente que executa a plataforma consulta, sem credencial, se o serviço está no ar e se está pronto para receber requisições.

**Why this priority**: é necessária para operar e demonstrar a plataforma, mas não entrega função direta a doadores e gestores.

**Independent Test**: consultar as duas indicações com o serviço normal e depois com o banco de dados indisponível.

**Acceptance Scenarios**:

1. **Given** o serviço em funcionamento normal, **When** a saúde é consultada sem credencial, **Then** ele informa que está no ar e pronto.
2. **Given** o serviço em execução e o seu banco de dados indisponível, **When** a saúde é consultada, **Then** ele informa que está no ar, mas não está pronto.
3. **Given** que o banco de dados voltou, **When** a saúde é consultada de novo, **Then** ele informa que está pronto, sem precisar ser reiniciado.

### Edge Cases

- **Cadastros simultâneos com o mesmo email ou CPF**: só um é aceito. Os outros recebem a recusa por conflito.
- **CPF com todos os dígitos iguais** (`111.111.111-11`): recusado, embora passe no cálculo dos dígitos verificadores.
- **CPF com letras, quantidade errada de dígitos ou pontuação fora do padrão**: recusado como inválido.
- **Dados inválidos e repetidos no mesmo cadastro**: prevalece a recusa por dados inválidos. O conflito só é verificado quando todos os campos são válidos.
- **Nome só com espaços**: tratado como ausente.
- **Senha longa demais**: recusada com indicação do limite, nunca cortada em silêncio.
- **Login sem email ou sem senha**: recusado por campo ausente, sem consultar contas.
- **Login com email malformado ou senha fora das regras de cadastro**: recebe a mesma resposta de credencial inválida.
- **Duas instâncias iniciando ao mesmo tempo com a base vazia**: só um gestor é criado, e as duas ficam em operação.
- **Gestor já existe, mas a sua configuração foi removida**: o serviço não inicia, porque a configuração é sempre obrigatória.
- **Doador tenta se cadastrar com o email do gestor**: recusado por conflito, com a mesma resposta dos demais conflitos.
- **Chave de assinatura ausente ou inválida**: o serviço não inicia.

## Requirements *(mandatory)*

### Functional Requirements

**Perfis**

- **FR-001**: O sistema DEVE ter exatamente dois perfis, `Doador` e `GestorONG`, e cada usuário DEVE ter exatamente um deles.

**Cadastro de doador**

- **FR-002**: O sistema DEVE permitir o cadastro de doador sem autenticação, exigindo nome completo, email, CPF e senha.
- **FR-003**: O email DEVE ter formato válido e ser único entre todos os usuários, dos dois perfis, sem diferenciar maiúsculas de minúsculas.
- **FR-004**: O CPF DEVE ser aceito como 11 dígitos ou no formato `000.000.000-00`, ter dígitos verificadores válidos e ser único, sem importar a forma em que foi digitado.
- **FR-005**: A senha DEVE ter no mínimo 8 caracteres, com pelo menos uma letra, um número e um caractere especial.
- **FR-006**: O sistema DEVE recusar senha acima do tamanho máximo suportado e NÃO DEVE cortá-la.
- **FR-007**: O cadastro público DEVE sempre criar um `Doador`. Nenhuma informação enviada nele PODE resultar em outro perfil.
- **FR-008**: Cadastro com campo ausente ou inválido DEVE ser recusado, com a indicação dos campos com problema e do motivo, sem repetir os valores enviados.
- **FR-009**: Cadastro com email ou CPF já existente DEVE ser recusado por conflito, com a mesma resposta em todos os casos, sem dizer qual dado se repetiu.
- **FR-010**: A unicidade de email e CPF DEVE valer também para cadastros simultâneos.
- **FR-011**: Cadastro aceito DEVE devolver só o identificador do doador, sem dados pessoais.

**Login**

- **FR-012**: O sistema DEVE autenticar usuários dos dois perfis com email e senha, sem diferenciar maiúsculas de minúsculas no email.
- **FR-013**: Login aceito DEVE devolver o token de acesso, o tipo do token e a validade em segundos. A validade informada DEVE ser a mesma do token.
- **FR-014**: Email inexistente e senha errada DEVEM receber a mesma resposta, igual em status e conteúdo.

**Gestor inicial**

- **FR-015**: Ao iniciar, o sistema DEVE criar um `GestorONG` com nome, email e senha vindos da configuração, se ainda não existir um gestor com aquele email.
- **FR-016**: Reiniciar o sistema NÃO DEVE duplicar nem alterar o gestor existente, mesmo que o nome ou a senha configurados tenham mudado.
- **FR-017**: O `GestorONG` NÃO DEVE ter CPF. O `Doador` DEVE sempre ter.
- **FR-018**: Nome, email e senha do gestor DEVEM seguir as mesmas regras de validação do cadastro.
- **FR-019**: Se o email configurado pertencer a um `Doador`, o sistema NÃO DEVE iniciar nem alterar essa conta.

**Configuração**

- **FR-020**: Configuração obrigatória ausente ou inválida (dados do gestor ou chave de assinatura) DEVE impedir o sistema de iniciar, com mensagem que identifique o item a corrigir sem mostrar o seu valor.
- **FR-021**: A validade do token DEVE ser configurável e assumir 60 minutos quando não for informada. Valor informado que não seja positivo DEVE impedir o sistema de iniciar.

**Contrato do token**

Os outros serviços dependem deste contrato. Os nomes e valores abaixo são literais e NÃO DEVEM mudar sem acordo com os consumidores.

| Item | Valor |
| --- | --- |
| Formato e assinatura | JWT assinado com RS256 |
| `sub` | Identificador do usuário |
| `jti` | Identificador do token, diferente em cada emissão |
| `role` | `GestorONG` ou `Doador` |
| `iss` | `fiap-solidaria-identity` |
| `aud` | `fiap-solidaria` |
| `exp` | Instante de expiração, 60 minutos após a emissão por padrão |
| Chaves públicas | JWKS em `/.well-known/jwks.json` |

- **FR-022**: Todo token emitido DEVE seguir a tabela acima, com os nomes e valores exatamente como estão.
- **FR-023**: O token NÃO DEVE conter nome, email, CPF nem outro dado pessoal.
- **FR-024**: O sistema DEVE publicar as chaves públicas no formato JWKS em `/.well-known/jwks.json`, sem autenticação.
- **FR-025**: Cada token DEVE indicar qual das chaves publicadas o assinou, pelo identificador de chave (`kid`).
- **FR-026**: A chave privada NÃO DEVE ser exposta em resposta, log ou qualquer outra saída do sistema.
- **FR-027**: Quem consome o token DEVE validar assinatura, emissor, destinatário e validade. O contrato publicado DEVE bastar para isso, sem outra consulta ao serviço de identidade.

**Saúde do serviço**

- **FR-028**: O sistema DEVE informar, sem autenticação, se está no ar (`/health/live`) e se está pronto para receber requisições (`/health/ready`), além de uma visão agregada (`/health`), conforme o contrato da constitution.
- **FR-029**: O sistema DEVE se declarar não pronto enquanto o seu banco de dados estiver indisponível, sem deixar de se declarar no ar.

**Proteção de dados**

- **FR-030**: A senha DEVE ser guardada só em forma irreversível.
- **FR-031**: Senha, token, email e CPF NÃO DEVEM aparecer em logs, métricas ou traces. Nenhuma resposta DEVE conter dado pessoal de doador.

### Key Entities

- **Usuário**: pessoa com acesso à plataforma. Tem identificador, nome completo, email (único), senha protegida, perfil e, só no caso do Doador, CPF (único).
- **Perfil**: `Doador` ou `GestorONG`. Definido na criação do usuário, não muda no escopo desta feature.
- **Token de acesso**: prova temporária de quem é o usuário e qual é o seu perfil. Pertence a um usuário e vale até expirar.
- **Chave de assinatura**: par usado para assinar e verificar tokens. A parte pública é publicada; a privada fica só no serviço de identidade.

### Fora do Escopo

- Refresh token, logout e revogação de token.
- Recuperação ou troca de senha e confirmação de email.
- Edição ou exclusão de cadastro e consulta de perfil.
- Cadastro de outros gestores.
- Documento de discovery OIDC.
- Campanhas e doações.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Uma pessoa sem conta consegue se cadastrar e entrar na plataforma em menos de 2 minutos, sem intervenção de ninguém da ONG.
- **SC-002**: 100% das contas criadas pelo cadastro público têm o perfil Doador, inclusive quando o pedido tenta outro perfil.
- **SC-003**: Em cadastros simultâneos com o mesmo email ou CPF, exatamente uma conta é criada em 100% das repetições do teste.
- **SC-004**: As respostas de conflito (email, CPF ou ambos) são indistinguíveis entre si, e as de login recusado (email inexistente ou senha errada) também, em 100% dos casos testados.
- **SC-005**: Um serviço consumidor valida corretamente 100% dos tokens de teste, aceitando os legítimos e recusando os adulterados, expirados ou de outro emissor, usando só o contrato e as chaves públicas.
- **SC-006**: Uma inspeção de todas as respostas, tokens e logs gerados nos testes encontra zero ocorrência de senha, CPF, email ou chave privada.
- **SC-007**: Após a primeira inicialização com configuração válida, o gestor entra na plataforma sem nenhum passo manual, e 10 reinícios seguidos não criam nem alteram conta alguma.
- **SC-008**: 100% das configurações inválidas testadas impedem o início do serviço, e a mensagem permite identificar o item a corrigir.

## Assumptions

**Escolhas feitas onde a descrição não define**

- O gestor é reconhecido pelo email configurado. Se esse email for trocado, o próximo início cria outro gestor, e o anterior continua existindo com acesso.
- Informação extra no cadastro, como um campo de perfil, é ignorada, e não motivo de recusa.
- Caractere especial é qualquer caractere que não seja letra, número nem espaço. Letras acentuadas contam como letras.
- O tamanho máximo da senha é de 72 bytes em UTF-8, limite do BCrypt, que é a proteção de senha definida na constitution.
- Nome completo só precisa estar preenchido, sem exigir sobrenome, com até 200 caracteres. Email tem até 254 caracteres. Espaços nas pontas dos dois são descartados.
- O tipo do token devolvido no login é `Bearer`.
- Além dos campos do contrato, o token PODE trazer os campos padrão de tempo `iat` e `nbf`. Nenhum outro é incluído.

**Limitações aceitas**

- Sem revogação, um token vale até expirar.
- A recusa por conflito permite a quem tenha um CPF válido e ainda não cadastrado descobrir que um email já existe. É consequência de ter email único com resposta imediata, sem confirmação de email.
- A igualdade das respostas de login cobre status e conteúdo, não o tempo de resposta.
- Limite de tentativas de login e bloqueio de conta não foram pedidos e não fazem parte desta feature.

**Dependências**

- O serviço tem o seu próprio banco de dados, e nenhum outro serviço o acessa.
- A chave de assinatura e os dados do gestor são fornecidos pelo ambiente de execução (repositório `fiap-solidaria-ops`) e nunca ficam no repositório.
