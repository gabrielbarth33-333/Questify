# Fase 7 — Design de atividades de grupo

## Status

Design aprovado para a primeira entrega. A implementação ainda depende de um
plano detalhado aprovado e não está incluída neste documento.

As atividades de grupo reutilizarão o modelo de `Activity` existente. As
atividades pessoais permanecem compatíveis e as Fases 5 (conquistas) e 8
(ranking) continuam adiadas para uma implementação futura.

## Objetivo

Permitir que o líder crie atividades para um grupo e que cada integrante ativo
as visualize e conclua individualmente, recebendo seu próprio XP, progresso,
streak e histórico.

Uma conclusão de um integrante nunca conclui a atividade para os demais. Um
integrante que entrar depois poderá visualizar e concluir atividades de grupo
que ainda estejam ativas, sem receber conclusões ou XP retroativos.

## Decisões aprovadas

### Modelo de atividade

`Activity` terá um vínculo opcional com `Group`:

- atividade pessoal: `GroupId = null`, `OwnerUserId` identifica o usuário e
  `CreatedByUserId` é o mesmo usuário;
- atividade de grupo: `GroupId` identifica o grupo, `OwnerUserId` não será
  usado como proprietário individual e `CreatedByUserId` identifica o líder
  que criou a atividade.

O vínculo será persistido em `activities.group_id`, com índice para consultas
por grupo. A atividade será armazenada uma única vez; não haverá cópia por
integrante.

O agregado continuará encapsulando título, descrição, categoria, peso,
dificuldade, recorrência, XP, status e timestamps. A fábrica e o rascunho
serão ajustados para aceitar os dois contextos sem enfraquecer as invariantes
atuais.

### Autorização e visibilidade

- somente o líder do grupo pode criar, editar e arquivar atividades;
- qualquer integrante ativo pode listar e concluir atividades ativas;
- usuário que não é integrante recebe `404 not_found`, sem revelar a
  existência do grupo ou da atividade;
- grupos arquivados e atividades arquivadas não ficam disponíveis nas
  operações normais;
- remoção ou saída de um integrante revoga imediatamente a visibilidade e a
  capacidade de conclusão;
- o líder continua sujeito às regras de integrante ativo para visualizar e
  concluir.

### Limites e concorrência

Será aplicado `MaxActiveActivitiesPerGroup`, com o valor definido pela
configuração de domínio da fase. Criação e arquivamento usarão o mesmo padrão
de lock, contagem e revalidação adotado na Fase 6 para limites de grupos e
integrantes.

A unicidade de conclusão continuará protegida por
`(activity_id, user_id, occurrence_date)`. Conflitos concorrentes serão
classificados como `occurrence_already_completed`, sem duplicar XP ou
progresso.

## API proposta

As rotas de gestão de atividades de grupo serão aninhadas ao grupo:

- `POST /api/v1/groups/{groupId}/activities` — líder cria;
- `GET /api/v1/groups/{groupId}/activities` — integrante ativo lista;
- `PUT /api/v1/groups/{groupId}/activities/{activityId}` — líder edita;
- `DELETE /api/v1/groups/{groupId}/activities/{activityId}` — líder arquiva;
- `GET /api/v1/groups/{groupId}/activities/{activityId}/completions` —
  integrante autorizado consulta conclusões individualizadas.

A rota existente de conclusão continuará sendo usada:

- `POST /api/v1/activities/{activityId}/completions` — usuário conclui uma
  ocorrência de atividade pessoal ou de grupo, desde que tenha visibilidade
  válida.

`GET /api/v1/users/me/agenda` passará a incluir atividades pessoais e
atividades de grupos ativos do usuário. A resposta identificará o escopo do
item (`Personal` ou `Group`) e manterá o `groupId` quando aplicável.

Os endpoints pessoais existentes não mudarão de rota nem de semântica.

## Fluxos transacionais

### Criar atividade de grupo

1. Autenticar o usuário.
2. Carregar o grupo ativo e revalidar a liderança sob lock.
3. Validar o payload sem aceitar XP calculado pelo cliente.
4. Verificar `MaxActiveActivitiesPerGroup`.
5. Executar a avaliação da IA.
6. Calcular o XP a partir dos valores aceitos e da recorrência.
7. Persistir atividade e avaliação na mesma transação.
8. Publicar eventos somente após o commit, conforme o padrão existente.

Se a avaliação da IA falhar, nada será criado e a API retornará
`503 ai_evaluation_unavailable`.

### Editar atividade de grupo

1. Autenticar e revalidar que o usuário é líder do grupo ativo.
2. Bloquear e recarregar a atividade.
3. Rejeitar atividade arquivada.
4. Aplicar a mesma lógica de hash e reavaliação da atividade pessoal.
5. Quando somente a recorrência mudar, recalcular XP sem chamar a IA.
6. Quando a recorrência mudar, calcular `StartDate` a partir do dia seguinte
   no fuso do grupo.
7. Preservar conclusões anteriores e seus snapshots de XP.

### Concluir atividade de grupo

1. Autenticar o usuário.
2. Carregar atividade ativa e grupo ativo.
3. Revalidar que o usuário é integrante ativo.
4. Resolver a data local e a ocorrência usando o fuso do integrante.
5. Registrar uma conclusão independente para o par usuário/ocorrência.
6. Aplicar teto diário, XP, nível e streak do próprio usuário.
7. Publicar eventos após o commit.

### Listar conclusões

O líder e os integrantes ativos poderão consultar as conclusões da atividade
de grupo. A projeção identificará o integrante em cada item, sem expor
informações de usuários fora da autorização do grupo. Após saída ou remoção, o
ex-integrante não terá mais acesso à atividade ou à consulta.

## Fusos horários

- conclusão e cálculo de “hoje”: fuso do integrante que conclui;
- alteração da recorrência e cálculo de “amanhã”: fuso do grupo;
- agenda: fuso do usuário autenticado para determinar o dia e o status de
  cada ocorrência;
- persistência de timestamps: UTC, seguindo as convenções existentes.

## Erros HTTP

Serão reutilizados os códigos existentes:

| HTTP | Código | Situação |
|---|---|---|
| 403 | `forbidden` | integrante sem permissão para gerir atividade |
| 404 | `not_found` | grupo, atividade ou associação não visível |
| 409 | `occurrence_already_completed` | conclusão duplicada |
| 409 | `activity_archived` | conclusão de atividade arquivada |
| 422 | `activity_archived` | edição de atividade arquivada |
| 422 | `activity_limit_reached` | limite de atividades ativas do grupo |
| 422 | `occurrence_not_available` | ocorrência fora da janela válida |
| 503 | `ai_evaluation_unavailable` | avaliação indisponível |

O formato de `ProblemDetails`, autenticação, rate limit e tratamento global de
exceções seguirá o contrato da API existente.

## Arquitetura

### Domain

Estender `Activity`, `ActivityDraft` e a configuração de domínio para
representar os dois escopos sem referências a HTTP, EF Core ou autenticação.
As regras de recorrência, XP e arquivamento continuam centralizadas no domínio.

### Application

Adicionar casos de uso específicos para o escopo de grupo:

- criar atividade de grupo;
- listar atividades do grupo;
- obter/consultar conclusões da atividade;
- editar atividade de grupo;
- arquivar atividade de grupo.

O caso de uso de conclusão existente será estendido por colaboradores pequenos
para resolver visibilidade de atividade pessoal ou de grupo e manter o fluxo
transacional comum. A autorização de liderança e participação ficará na
Application, usando interfaces pequenas de grupos e atividades.

### Infrastructure

Adicionar `group_id` e suas constraints/configurações EF, índice de consulta
por grupo, migração e métodos de repositório para:

- atividades ativas visíveis ao integrante;
- atividades do grupo para gestão pelo líder;
- bloqueio/releitura de atividade e grupo;
- conclusões projetadas por integrante.

As consultas de leitura usarão `AsNoTracking()` e não duplicarão atividades por
integrante.

### API

Controllers somente validarão entrada HTTP, chamarão casos de uso e mapearão
respostas. Não conterão regras de autorização, recorrência, XP ou persistência.
Os contratos de grupo reutilizarão o formato das atividades pessoais, com
campos adicionais somente quando necessários para identificar o escopo.

## Testes e critérios de aceite

### Unitários

- criação e atualização de atividade pessoal e de grupo;
- invariantes de identidade e escopo;
- autorização de líder, integrante ativo e usuário externo;
- limite de atividades ativas por grupo;
- regra de recorrência com fuso do grupo na edição;
- resolução da ocorrência com fuso do integrante;
- XP, teto diário, nível e streak independentes;
- preservação do `xp_awarded` em conclusões anteriores.

### Integração

- líder cria, edita e arquiva atividade de grupo;
- integrante comum tentando gerir recebe 403;
- não integrante recebe 404;
- todos os integrantes ativos visualizam a atividade;
- dois integrantes concluem a mesma ocorrência e recebem progresso próprio;
- repetição da conclusão pelo mesmo integrante retorna 409;
- conclusão concorrente não duplica XP;
- entrada tardia permite somente atividade ativa sem histórico retroativo;
- saída/remoção revoga acesso;
- agenda combina atividades pessoais e de grupo;
- consulta de conclusões identifica cada integrante;
- IA é chamada apenas quando os insumos relevantes mudam;
- mudança de recorrência usa fuso do grupo e conclusão usa fuso do integrante.

As suítes das Fases 0–6 deverão permanecer verdes. A validação integral da
solution `.slnx` continua condicionada à disponibilidade de SDK/MSBuild que
reconheça esse formato.

## Fora do escopo

- conquistas e handlers de recompensa da Fase 5;
- ranking da Fase 8;
- grupos públicos, múltiplos administradores e transferência de liderança;
- conclusão compartilhada entre integrantes;
- cópia materializada de atividade por integrante;
- alterações não relacionadas às atividades de grupo.
