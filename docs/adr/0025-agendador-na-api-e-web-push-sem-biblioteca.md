# ADR 0025 — Agendador dentro da API e Web Push sem biblioteca

- **Status:** Aceita
- **Data:** 2026-12-11
- **Etapa:** Depois do MVP ([spec 018](../specs/018-lembretes-push/spec.md))

## Contexto

Até aqui a API só respondia a pedidos: nunca agia sozinha. O lembrete diário precisa de um processo que
acorde à hora certa, descubra quem deve receber e envie uma notificação para o aparelho, com o app fechado.
No iPhone isso só é possível com Web Push num PWA instalado (iOS 16.4+).

Três perguntas: **onde corre o agendador**, **como não enviar duas vezes**, **como enviar o push**.

## Decisão

1. **O agendador é um `BackgroundService` dentro do processo da API**, na mesma VPS, com um
   `PeriodicTimer` de 1 minuto. Não há segundo contentor nem serviço externo.
2. **O banco decide e marca numa só instrução.** `claim_due_reminders` faz `update … set last_sent_on =
   hoje … returning` só para quem ainda não recebeu hoje, com `for update skip locked`. Dois ciclos (ou duas
   réplicas) nunca pegam a mesma pessoa. É **no máximo uma vez**: se o processo morrer depois de marcar e
   antes de enviar, perde-se o lembrete daquele dia, mas nunca chegam dois. No alerta de gasto (spec 024),
   que sai uma vez por mês e silencia o aviso das 15h, perde-se o alerta **do mês** e o aviso das 15h
   daquele dia.
3. **O agendador fala com o banco com um papel próprio, `velos_jobs`.** O `velos_api` continua sem
   privilégios próprios (0007) e só ganha os do `velos_jobs` dentro da transação do ciclo. O `velos_jobs`
   só executa quatro funções `security definer` de interface estreita; não lê tabela nenhuma diretamente.
   O navegador (`anon`/`authenticated`) não executa essas funções.
4. **Web Push implementado na própria API, sem biblioteca.** A cifra (RFC 8291, `aes128gcm`) e o VAPID
   (RFC 8292, JWT ES256) usam `ECDiffieHellman`, `ECDsa`, `HMACSHA256` e `AesGcm` do .NET. A cifra é
   testada byte a byte contra o exemplo do Apêndice A do RFC 8291.
5. **O servidor só envia para serviços de push conhecidos** (Apple, Google, Mozilla, Microsoft), por
   `https`, sem seguir redirecionamentos. O endereço vem do navegador: sem a lista, a API faria pedidos
   para onde o usuário mandasse (SSRF), inclusive para a rede interna da VPS.

## Alternativas consideradas

- **Pacote NuGet `WebPush`:** resolve a cifra e o VAPID, mas traz dependências de criptografia de terceiros
  para algo que o .NET já faz em ~150 linhas testáveis contra o RFC. Rejeitada para não acrescentar
  dependência nem superfície de atualização.
- **GitHub Actions com cron:** já existe (monitor e backup), mas o cron do Actions atrasa até dezenas de
  minutos e precisaria de credenciais da base e da chave VAPID no GitHub. Rejeitada.
- **`pg_cron` + Edge Function do Supabase:** mais uma peça em outro sítio, com a chave VAPID fora da VPS.
  Rejeitada.
- **Fila com "pelo menos uma vez":** garantiria o envio após uma queda, ao custo de lembretes duplicados.
  Para um lembrete, duplicado incomoda mais do que um dia perdido.

## Consequências

- A API passa a ter trabalho em segundo plano: um erro num ciclo é registado e o próximo tenta de novo.
- Quem já foi marcado não é tentado de novo no mesmo dia: um aparelho que falha (503, tempo esgotado)
  fica sem lembrete nesse dia. Por isso o ciclo tenta **todos** os aparelhos mesmo quando um lança
  erro, e só depois os regista juntos.
- `last_sent_on` só muda pelo agendador: a pessoa tem `insert`/`update` só em `enabled` e `remind_at`
  (0018), senão limpava o dia e recebia um push por minuto pelo PostgREST.
- No máximo 10 aparelhos por pessoa, cortados no banco (0018): o agendador envia um a um, e sem teto
  uma conta podia travá-lo com milhares de endereços falsos.
- Reiniciar a API entre as 21:00 e as 22:00 não perde lembretes: o ciclo seguinte apanha quem falta.
- A chave privada VAPID vive só no `.env` da VPS (`Push__PrivateKey`). Trocá-la obriga cada aparelho a
  ativar de novo.
- Novos tipos de aviso (meta, fatura, resumo) reaproveitam o envio e o padrão "marcar e devolver" no banco.
- Todo push sai com o mesmo tamanho (`WebPushEncryption.PaddedLength = 512`, RFC 8188 §2): o serviço de
  push não distingue um aviso do outro pelo tamanho. Isso não esconde o horário (abaixo).
- **Risco aceito (Pedro, 2026-12-11, spec 024): o horário revela o alerta de gasto a quem desligou o aviso
  das 15h.** O serviço de push (Apple, Google, Mozilla, Microsoft) não lê o texto, mas vê quando cada push
  chega. Com o aviso das 15h ligado (o padrão), o alerta sai no lugar dele, no mesmo horário: não dá para
  distinguir. Com o aviso das 15h desligado e o alerta ligado, um push entre 15h e 18h só pode ser o alerta,
  e o serviço fica sabendo, sem decifrar, que os gastos daquela pessoa passaram da média no mês. Ficou assim
  porque só afeta quem desligou o aviso das 15h e só o serviço de push, que já recebe todos os avisos. A
  alternativa recusada: só mandar o alerta com o aviso das 15h ligado (o interruptor dele dependeria do outro).
  Cada aviso novo (metas, resumos) deve responder à mesma pergunta: num dia em que ele sai, haveria um push
  naquele horário de qualquer forma?
- **Risco aceito (Pedro, 2026-12-26, spec 029): o horário revela o aviso de limite.** Entre 18h e 20h não
  há outro aviso fixo, salvo para quem pôs o lembrete diário nessa janela: um push ali só pode ser o de limite.
  O serviço de push fica sabendo que a pessoa chegou perto ou passou de um limite, sem a categoria nem o valor.
