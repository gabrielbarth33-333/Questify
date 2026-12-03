# Fase 6 — Grupos, integrantes e convites

## Status

Implementação funcional concluída na Task 9, com validação unitária, de
integração e da API aprovada. A validação da solution completa ficou bloqueada
neste ambiente porque o SDK/MSBuild disponível não suporta `.slnx`; a solution
completa não foi declarada como validada. As Fases 5 (conquistas) e 8 (ranking)
permanecem adiadas para uma implementação futura.

## Objetivo

Adicionar grupos privados com líder único, integrantes e convites, preservando
o isolamento entre usuários, a autorização por recurso e a consistência das
operações transacionais.

## Escopo

Incluído:

- criação, consulta, atualização e arquivamento de grupos;
- listagem, remoção e saída de integrantes;
- convites enviados pelo líder;
- listagem e cancelamento de convites enviados;
- listagem, aceite e recusa de convites recebidos;
- limites de membros por grupo e grupos por usuário;
- expiração calculada de convites;
- evento `GroupMemberJoined`, publicado somente após o commit.

Fora do escopo desta fase:

- handlers de recompensa ou conquista;
- ranking;
- grupos públicos, links de convite e múltiplos administradores;
- transferência de liderança;
- atividades de grupo, que serão implementadas na Fase 7.

## Decisões de domínio

### Grupo

`Group` possui nome, descrição opcional, `time_zone_id` com um ID IANA ou
Windows reconhecido pelo runtime, validado e convertido pela aplicação,
timestamps e `ArchivedAt`. A validação/conversão de fuso existente é mantida.
O contrato de usuário permanece mais restritivo: na entrada pública, o
`time_zone_id` de usuário aceita somente IDs IANA reconhecidos pelo runtime.
Grupos aceitam IDs IANA ou Windows reconhecidos pelo runtime/conversão
existente. Grupo arquivado fica inacessível às operações normais e não aceita
novos convites ou integrantes.

O criador é persistido como integrante com papel `Leader` na mesma transação
da criação do grupo. Cada grupo possui exatamente um líder enquanto estiver
ativo, garantido por índice único parcial no banco.

### Integrantes

`GroupMember` usa a chave composta `(GroupId, UserId)`, papel `Leader|Member` e
`JoinedAt`. A remoção apaga a associação, mas não altera XP, conclusões ou
históricos do usuário.

O líder não pode sair nem ser removido. Integrantes comuns podem sair.
Após saída ou remoção, a reentrada é permitida mediante novo convite.

### Convites

`GroupInvitation` referencia grupo, usuário convidado, autor, status, criação,
expiração e resposta. O alvo é localizado por `usernameOrEmail`.

O convite nasce `Pending`, expira sete dias após a criação e pode terminar
como `Accepted`, `Declined` ou `Cancelled`. A expiração é calculada na leitura
e na tentativa de resposta; não haverá job nesta fase.

Um índice único parcial impede mais de um convite `Pending` para o mesmo par
grupo/usuário. Convites já respondidos não impedem um novo convite posterior.

## Arquitetura

### Domain

Criar:

- `Group`;
- `GroupMember`;
- `GroupInvitation`;
- `GroupRole`;
- `InvitationStatus`;
- evento `GroupMemberJoined`.

As entidades encapsulam transições válidas e não dependem de EF Core, HTTP,
JWT ou infraestrutura.

### Application

Casos de uso separados por capacidade:

- `CreateGroupUseCase`;
- `GetGroupUseCase`;
- `ListGroupsUseCase`;
- `UpdateGroupUseCase`;
- `ArchiveGroupUseCase`;
- `ListGroupMembersUseCase`;
- `RemoveGroupMemberUseCase`;
- `LeaveGroupUseCase`;
- `SendGroupInvitationUseCase`;
- `ListSentInvitationsUseCase`;
- `CancelGroupInvitationUseCase`;
- `ListReceivedInvitationsUseCase`;
- `AcceptGroupInvitationUseCase`;
- `DeclineGroupInvitationUseCase`.

Os casos de uso dependem de interfaces pequenas para grupos, integrantes,
convites, usuários, relógio e unidade de trabalho. A regra de autorização
permanece na Application, usando consultas de propriedade e participação.

### Infrastructure

Adicionar configurações EF, `DbSet`s, migration, repositórios de escrita e
queries de leitura projetadas com `AsNoTracking()`. Constraints e índices
devem refletir as invariantes de unicidade e as chaves estrangeiras do modelo.

### API

As rotas serão expostas sob `/api/v1/groups` e seguirão o padrão de contratos
e respostas já usado pelos controllers existentes:

- `POST /groups`;
- `GET /groups`, `GET /groups/{id}`;
- `PUT /groups/{id}`;
- `POST /groups/{id}/archive`;
- `GET /groups/{id}/members`;
- `DELETE /groups/{id}/members/{userId}`;
- `POST /groups/{id}/leave`;
- `POST /groups/{id}/invitations`;
- `GET /groups/{id}/invitations`;
- `POST /groups/{id}/invitations/{invitationId}/cancel`;
- `GET /users/me/invitations`;
- `POST /users/me/invitations/{invitationId}/accept`;
- `POST /users/me/invitations/{invitationId}/decline`.

Controllers somente validam entrada HTTP, chamam casos de uso e mapeiam
respostas. Não conterão regras de autorização ou persistência.

## Fluxos transacionais

### Criar grupo

1. Autenticar usuário.
2. Validar nome, descrição, fuso e limite de grupos do usuário.
3. Criar grupo e membro líder.
4. Persistir ambos na mesma transação.
5. Publicar `GroupMemberJoined` após o commit, seguindo o dispatcher
   pós-commit adotado na Fase 4.

### Enviar convite

1. Verificar que o solicitante é líder de grupo ativo.
2. Localizar o usuário por username ou e-mail sem expor dados a terceiros.
3. Rejeitar alvo já integrante, convite pendente duplicado ou grupo cheio.
4. Criar convite com expiração calculada pelo relógio injetado.

### Aceitar convite

1. Localizar convite visível apenas ao convidado.
2. Verificar status pendente e expiração.
3. Verificar limites de grupos do usuário e membros do grupo.
4. Criar associação `Member` e marcar convite como `Accepted` na mesma
   transação.
5. Publicar `GroupMemberJoined` após o commit, seguindo o dispatcher
   pós-commit adotado na Fase 4.

### Remover ou sair

1. Verificar grupo ativo e autorização.
2. Impedir remoção/saída do líder.
3. Apagar a associação do integrante comum em transação.
4. Preservar conclusões, XP e progresso do usuário.

## Erros HTTP

Usar os códigos existentes e os seguintes códigos específicos:

| HTTP | Código | Situação |
|---|---|---|
| 403 | `forbidden` | Integrante sem permissão de líder |
| 404 | `not_found` | Grupo, convite ou usuário não visível |
| 409 | `already_member` | Alvo já pertence ao grupo |
| 409 | `invitation_already_pending` | Convite pendente duplicado |
| 422 | `group_full` | Limite de membros atingido |
| 422 | `group_limit_reached` | Limite de grupos do usuário atingido |
| 422 | `leader_cannot_leave` | Líder tentou sair |
| 422 | `cannot_remove_leader` | Líder foi alvo de remoção |
| 422 | `invitation_not_pending` | Convite já respondido ou cancelado |
| 422 | `invitation_expired` | Convite expirado |

Operações sobre grupos arquivados devem responder como recurso não visível,
conforme o padrão de isolamento já adotado.

## Testes e aceite

### Domínio e Application

- invariantes de criação e papel de líder;
- transições de status de convite;
- expiração de sete dias;
- reentrada após saída ou remoção;
- limites de grupos e membros;
- autorização de líder, integrante, não integrante e usuário externo;
- proteção do líder contra saída e remoção.

### Integração

- criação atômica de grupo e líder;
- constraints de líder único, convite pendente único e chaves estrangeiras;
- fluxos completos de convite, aceite, recusa e cancelamento;
- convite expirado e convite já respondido;
- concorrência de convites e aceite;
- arquivamento e desaparecimento das listagens;
- preservação de XP e conclusões após remoção;
- isolamento de todos os endpoints entre usuários.

Os testes devem usar `FakeTimeProvider` quando verificarem expiração, manter
fixtures determinísticas e executar as suítes das Fases 0–4 como regressão.

## Desvios aprovados durante a implementação

- `group_members` não mantém exclusão lógica: a migração final remove
  `removed_at` e remoção/saída apagam a associação.
- Aceite concorrente bloqueia o grupo antes de reler o convite pendente,
  preservando uma única associação.
- Respostas de criação de associação e alterações sem representação adicional
  usam `204 No Content`, conforme os controllers implementados.

## Evolução futura

O evento `GroupMemberJoined` e os limites de domínio foram implementados sem
acoplar o fluxo a uma fase futura. Ranking, conquistas, atividades de grupo e
múltiplos administradores não devem ser antecipados.
