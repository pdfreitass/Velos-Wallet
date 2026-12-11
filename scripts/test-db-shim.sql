-- Banco local de teste (spec 021, achado VW-41): imita o mínimo do Supabase para aplicar as
-- migrations num Postgres puro e rodar os testes de integração sem tocar em produção.
-- Usado só pelo scripts/test-db.ps1. Nada aqui vai para o Supabase.
--
-- O que imita: os papéis anon/authenticated/service_role, auth.users (com o cascade das tabelas
-- de sessão), auth.uid()/auth.jwt()/auth.role() lendo request.jwt.claims como o PostgREST, o
-- storage.buckets da 0006 e os privilégios padrão do Supabase no schema public (que a 0021 desfaz).
create role anon nologin noinherit;
create role authenticated nologin noinherit;
create role service_role nologin noinherit bypassrls;
create schema auth;
create table auth.users (
  id uuid primary key default gen_random_uuid(),
  email text,
  raw_user_meta_data jsonb not null default '{}'::jsonb,
  banned_until timestamptz,
  created_at timestamptz not null default now()
);
create table auth.sessions (id uuid primary key default gen_random_uuid(),
  user_id uuid not null references auth.users (id) on delete cascade);
create table auth.refresh_tokens (id bigserial primary key, user_id varchar(255),
  session_id uuid references auth.sessions (id) on delete cascade);
-- Como em produção: user_id sem FK (o PKCE do Google; a 0024 apaga à mão).
create table auth.flow_state (id uuid primary key default gen_random_uuid(), user_id uuid);
create function auth.uid() returns uuid language sql stable as $$
  select nullif(current_setting('request.jwt.claims', true)::jsonb ->> 'sub', '')::uuid $$;
create function auth.jwt() returns jsonb language sql stable as $$
  select coalesce(nullif(current_setting('request.jwt.claims', true), ''), '{}')::jsonb $$;
create function auth.role() returns text language sql stable as $$
  select nullif(current_setting('request.jwt.claims', true)::jsonb ->> 'role', '') $$;
grant usage on schema auth to anon, authenticated, service_role;
grant execute on all functions in schema auth to anon, authenticated, service_role;
create schema storage;
create table storage.buckets (id text primary key, name text not null, public boolean, file_size_limit bigint, allowed_mime_types text[]);
create table storage.objects (id uuid primary key default gen_random_uuid(), bucket_id text);
alter table storage.objects enable row level security;
grant usage on schema public to anon, authenticated, service_role;
-- Os privilégios padrão do Supabase (é isto que a 0021 desfaz).
alter default privileges for role postgres in schema public grant all on tables to anon, authenticated, service_role;
alter default privileges for role postgres in schema public grant all on functions to anon, authenticated, service_role;
alter default privileges for role postgres in schema public grant all on sequences to anon, authenticated, service_role;
