# Spec 018 — Lembrete diário por notificação (Web Push)

> **O QUE** fazer e **como saber que está pronto.** O como vai no [plan.md](plan.md).

- **Etapa do roadmap:** pós-MVP. Primeira parte da ideia [I1](../../IDEIAS.md#i1--assistente-proativo-lembretes-e-resumos)
  e da fundação [D-A](../../IDEIAS.md#d-a--notificações-push).
- **Status:** Aprovada (2026-12-11, "Aprovo tudo. Só faz e bora.")
- **Data:** 2026-12-11

## Problema

O Velos só sabe o que a pessoa lança nele. Lançar custa três toques, mas o app nunca lembra de o fazer:
um app de finanças morre por esquecimento, não por dificuldade. Hoje, um dia sem lançamentos é um dia
perdido, e a pessoa só percebe no fim do mês.

## Histórias de usuário

- Como pessoa que usa o Velos no iPhone, quero **um lembrete no fim do dia, todos os dias**, para não
  esquecer de anotar os gastos.
- Como pessoa que já lançou algo hoje, quero que o lembrete **reconheça isso** ("hoje você fez 3
  lançamentos, faltou algum?") em vez de repetir a mesma frase.
- Como pessoa que abre a notificação, quero cair **direto na tela de lançar**.
- Como pessoa que não quer mais lembretes, quero **desligar num toque**, e escolher a hora.

## Escopo

### Dentro
- Página **Lembretes** (`/lembretes`), com acesso pelo sino no topo (celular) e pelo menu lateral (desktop):
  - ativar as notificações **neste aparelho** (pede a permissão do navegador a partir de um toque);
  - ligar e desligar o lembrete diário (vale para todos os aparelhos);
  - escolher a hora, entre 08:00 e 21:30, de meia em meia hora (padrão 21:00, horário de Brasília);
  - **enviar uma notificação de teste** para conferir;
  - desativar neste aparelho.
- O **lembrete diário**, de domingo a domingo, na hora escolhida, enviado pelo servidor com o app fechado.
- Texto variado e **sem valores**; ao tocar, abre "Nova transação" (ou "Transações", no domingo).
- No iPhone, instruções para instalar o app na tela de início quando ele está aberto no Safari.

### Fora (explicitamente)
- Alertas de orçamento (dependem do X1), lembretes de meta e de fatura, resumo mensal: usam esta
  fundação depois.
- Mensagens sobre investimentos: o Velos não tem investimentos, só poupança e metas.
- Detectar gastos não lançados (sem Open Finance, o app não sabe o que não foi digitado).
- Fuso horário por pessoa: o app inteiro usa o horário de Brasília (America/Sao_Paulo).
- Notificações por email ou SMS.

## Regras de negócio

- **RN1 — Um lembrete por dia, no máximo.** O servidor marca o dia como enviado **antes** de enviar
  (pelo menos uma vez **não**: no máximo uma vez). Se o servidor cair entre marcar e enviar, perde-se o
  lembrete daquele dia; nunca chegam dois.
- **RN2 — Horário silencioso.** Nada é enviado entre 22:00 e 08:00. Se o servidor estiver fora do ar na
  hora marcada e voltar depois das 22:00, o lembrete do dia não sai.
- **RN3 — Hora escolhida:** de 08:00 a 21:30, de 30 em 30 minutos. Padrão: 21:00.
- **RN4 — Sem valores na notificação.** Ela aparece na tela de bloqueio: nunca leva saldo, gasto nem
  nome de conta. O número de lançamentos do dia é permitido (não é dinheiro).
- **RN5 — "Lançamentos de hoje"** são os criados hoje (horário de Brasília), não os com data de hoje:
  anotar à noite um gasto de ontem também conta como "anotou". Uma compra parcelada conta uma vez.
- **RN6 — Domingo** o texto convida a rever a semana e o toque abre "Transações".
- **RN7 — Um aparelho pertence a uma conta.** Se outra pessoa entra no mesmo navegador e ativa os
  lembretes, o aparelho passa para a conta dela. **Sair** cancela a inscrição deste aparelho: ele deixa
  de receber os lembretes da conta, e quem entrar depois ativa de novo. No máximo 10 aparelhos por
  pessoa; ativar o 11.º tira o mais antigo.
- **RN8 — Aparelho que desistiu sai sozinho.** Se o serviço de push responde que a inscrição expirou
  (404 ou 410), o servidor apaga esse aparelho.
- **RN9 — Só serviços de push conhecidos.** O servidor só envia para endereços `https` dos serviços do
  Google (FCM), da Mozilla, da Apple e da Microsoft. Qualquer outro endereço é recusado ao salvar.
- **RN10 — Teste limitado:** no máximo 5 notificações de teste a cada 15 minutos por pessoa.

## Telas e estados

- **Lembretes — navegador sem suporte:** "Este navegador não recebe notificações." No iPhone fora da tela
  de início: "No iPhone, os lembretes só funcionam com o Velos instalado: toque em Compartilhar e depois
  em Adicionar à Tela de Início. Depois abra o Velos pelo ícone."
- **Permissão negada:** explica como reativar nos ajustes do aparelho; o botão de ativar some.
- **Desativado neste aparelho:** botão "Ativar neste aparelho".
- **Ativado neste aparelho:** "Este aparelho recebe os lembretes", com "Enviar teste" e "Desativar neste aparelho".
- **Preferências:** interruptor "Lembrete diário" e a hora; salvar mostra "Preferências salvas".
- **Servidor sem chaves de push** (ambiente de dev): "Lembretes indisponíveis neste servidor."
- **Notificação:** título "Velos Wallet"; texto conforme RN4–RN6.

## Critérios de aceite

- [ ] **CA1** — Com o lembrete ligado às 21:00 e nada lançado hoje, às 21:00 chega "Já anotou os gastos
  de hoje?" (ou outra frase da mesma família), e tocar abre `/transacoes/nova`.
- [ ] **CA2** — Com 3 lançamentos criados hoje, o texto diz "3 lançamentos" e pergunta se faltou algum.
- [ ] **CA3** — Um segundo ciclo do agendador no mesmo dia não envia nada (RN1).
- [ ] **CA4** — Às 22:00 ou depois, nada é enviado, mesmo sem o lembrete do dia ter saído (RN2).
- [ ] **CA5** — Lembrete desligado: nada chega; ligado de novo: volta a chegar no dia seguinte (ou no
  mesmo dia, se a hora ainda não passou).
- [ ] **CA6** — "Enviar teste" faz chegar uma notificação em segundos no iPhone com o app instalado.
- [ ] **CA7** — Um endereço de push fora da lista (ex.: `https://exemplo.com/x`, `http://…`, um IP) é
  recusado com erro de campo, e nada é gravado (RN9).
- [ ] **CA8** — Um aparelho que responde 410 é apagado e não recebe mais tentativas (RN8).
- [ ] **CA-seg** — Uma pessoa não lê nem apaga os aparelhos nem as preferências de outra (RLS); as
  funções do agendador não podem ser chamadas pelo navegador (nem `anon` nem `authenticated`).
- [ ] **CA-priv** — Nenhuma notificação contém valor em dinheiro (teste sobre todas as frases).
- [ ] **CA-a11y** — A página funciona em 375 px e nos dois temas; o interruptor e os botões têm nome
  acessível e pelo menos 44 px de área de toque; o estado não é passado só por cor.
- [ ] **CA-build** — `dotnet build api`, `dotnet test api`, e `typecheck`, `lint`, testes e `build` do `web` passam.

## Perguntas em aberto

- [x] **1.** Fuso por pessoa? Não nesta versão: horário de Brasília, como o resto do app.
- [x] **2.** Biblioteca `WebPush` (NuGet) ou implementação própria? Própria, com as classes de criptografia
  do .NET, testada contra o exemplo do RFC 8291 ([ADR 0025](../../adr/0025-agendador-na-api-e-web-push-sem-biblioteca.md)).
- [ ] **3.** Lembrete só quando não houve lançamento no dia (opção "não me lembre se já lancei")? Proposta:
  depois, se o diário incomodar.
