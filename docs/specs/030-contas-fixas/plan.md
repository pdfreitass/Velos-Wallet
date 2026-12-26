# Plan — Spec 030: Contas fixas

> **COMO** fazer o que está na [spec.md](spec.md). Decisões em [ADR 0033](../../adr/0033-conta-fixa-nao-e-lancamento.md).

## Banco (`0033_contas_fixas.sql`)
- `fixed_items`: o cadastro. Excluir a conta bancária exclui; excluir a categoria só a tira.
- `fixed_item_months`: uma linha por mês feito ou pulado. Mudar o tipo do lançamento desfaz a ligação (trigger).
- RLS e privilégios só para `authenticated`; os meses não têm UPDATE, porque a cota conta pelo `created_at`; até 100 contas fixas por pessoa, e 1.000 marcações em 24 horas.

## API (sessão do navegador; a chave de acesso recebe 403)

| Rota | O que faz |
|---|---|
| `GET /api/fixed-items` | O mês atual, os totais, as do mês passado em aberto e as que não valem agora |
| `POST /api/fixed-items`, `GET`, `PUT` e `DELETE /{id}` | Cadastro |
| `PUT /{id}/paused` | Pausar e retomar |
| `GET /{id}/months/{mês}/candidates` | Lançamentos que podem ser o do mês |
| `POST /{id}/months/{mês}/payment` | "Paguei" |
| `PUT /{id}/months/{mês}/transaction` | "Já lancei" |
| `PUT /{id}/months/{mês}/skipped` | Pular |
| `DELETE /{id}/months/{mês}` | Desfazer |

O mês é o atual ou o anterior em São Paulo.

## Escolhas
- **Bem parecido:** mesmo nome, valor até 25% diferente e data de 10 dias antes do vencimento até 10 dias antes do
  seguinte. Assim o pagamento de um mês não é oferecido para o outro. "Já lancei" mostra também os menos parecidos.
- **Um pedido por vez por pessoa** na lista e nos candidatos (até 5 na fila): comparar nomes gasta processador.
- **Retomar** recomeça no próximo vencimento: os meses em pausa não viram atraso.
- **Pausar** tira também o que estava em aberto, deste mês e do passado; a tela avisa antes.
- **Editar** muda também o valor e o dia da que ficou em aberto no mês passado: não se guarda um cadastro por mês.
- **O tipo não muda** depois de criada: os meses já ligados perderiam o sentido.
- O atalho da tela Assinaturas leva os dados pela navegação, e não pelo endereço.

## Testes
Domínio (datas, situações, comparação), Application (regras com store de mentira), integração (RLS, dois toques ao
mesmo tempo, exclusões, cotas), API (403 da chave) e telas em 375 e 320 px.
