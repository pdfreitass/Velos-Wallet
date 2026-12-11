-- Spec 018, revisão de 2026-12-11: duas proteções que faltavam na 0017. As duas existem porque a
-- pessoa também fala direto com o banco pela API do Supabase (PostgREST), sem passar pela nossa API.

-- ---------------------------------------------------------------- 1) last_sent_on é do agendador

-- Com insert/update livres na tabela, a pessoa podia pôr last_sent_on = null a cada minuto e receber
-- um push por minuto, fora do limite do "Enviar teste" (5 a cada 15 min). Agora só escreve as
-- preferências; last_sent_on só muda por claim_due_reminders (security definer).
revoke insert, update on public.reminder_settings from anon, authenticated;
grant insert (user_id, enabled, remind_at) on public.reminder_settings to authenticated;
grant update (enabled, remind_at) on public.reminder_settings to authenticated;

-- ---------------------------------------------------------------- 2) no máximo 10 aparelhos

-- Sem teto, a pessoa podia cadastrar milhares de endereços válidos mas falsos e travar o agendador,
-- que envia um a um. Ao gravar, fica o aparelho que acabou de entrar e os 9 mais recentes; os outros
-- saem (quem tem 10 aparelhos e ativa o 11.º perde o mais antigo, sem erro).
create or replace function public.save_push_subscription(p_endpoint text, p_p256dh text, p_auth text)
returns void
language plpgsql
security definer
set search_path = ''
as $$
declare
  v_user uuid := auth.uid();
begin
  if v_user is null then
    raise exception 'save_push_subscription: sem usuário' using errcode = '42501';
  end if;

  -- O mesmo navegador numa conta nova: o aparelho passa para ela (o endereço é único).
  insert into public.push_subscriptions (user_id, endpoint, p256dh, auth)
  values (v_user, p_endpoint, p_p256dh, p_auth)
  on conflict (endpoint) do update
    set user_id = excluded.user_id, p256dh = excluded.p256dh, auth = excluded.auth;

  delete from public.push_subscriptions
  where user_id = v_user
    and endpoint <> p_endpoint
    and id not in (
      select id from public.push_subscriptions
      where user_id = v_user and endpoint <> p_endpoint
      order by updated_at desc, id
      limit 9);
end;
$$;

revoke all on function public.save_push_subscription(text, text, text) from public, anon, authenticated;
grant execute on function public.save_push_subscription(text, text, text) to authenticated;
