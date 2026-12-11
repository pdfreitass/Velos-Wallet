<#
  Testes de integração num Postgres LOCAL e descartável (spec 021, achado VW-41).

  Antes, os testes de banco rodavam no Supabase de produção (connection string do user-secrets).
  Agora:
    1. sobe um container postgres:17 só em 127.0.0.1 (nunca exposto na rede);
    2. aplica scripts/test-db-shim.sql (o mínimo do Supabase) e todas as migrations, em ordem;
    3. cria duas contas de teste e define uma senha aleatória para o velos_api;
    4. roda `dotnet test` com a connection string apontando para ele;
    5. apaga o container no fim (a menos que passe -Keep).

  Nada aqui toca em produção. As senhas são aleatórias e morrem com o container.
  Pré-requisito: Docker rodando.

  Uso, na raiz do repositório (Windows PowerShell 5.1 ou pwsh 7):
      powershell -ExecutionPolicy Bypass -File scripts/test-db.ps1        # só os testes de integração
      powershell -ExecutionPolicy Bypass -File scripts/test-db.ps1 -All   # a API inteira
      powershell -ExecutionPolicy Bypass -File scripts/test-db.ps1 -Keep  # deixa o banco de pé
#>
param(
    [switch]$All,
    [switch]$Keep,
    [int]$Port = 54329,
    [string]$Container = 'velos-test-db'
)

# Comandos nativos (docker, dotnet) são conferidos por $LASTEXITCODE; 'Stop' faria o stderr
# do docker virar exceção no Windows PowerShell 5.1.
$ErrorActionPreference = 'Continue'
# As migrations têm acentos (inclusive nos nomes das categorias padrão): o pipe para o psql vai em UTF-8.
$OutputEncoding = New-Object System.Text.UTF8Encoding $false
$root = Split-Path -Parent $PSScriptRoot

function New-RandomSecret {
    $bytes = New-Object byte[] 24
    [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
    return ([Convert]::ToBase64String($bytes) -replace '[+/=]', '')
}

function Invoke-Psql([string]$Sql, [string]$Label) {
    $output = $Sql | docker exec -i $Container psql -U postgres -d postgres -v ON_ERROR_STOP=1 -q -X 2>&1
    if ($LASTEXITCODE -ne 0) {
        throw "Falhou em ${Label}:`n$($output | Out-String)"
    }
}

$superPassword = New-RandomSecret
$apiPassword = New-RandomSecret
$testUser = [guid]::NewGuid().ToString()
$freshUser = [guid]::NewGuid().ToString()
$freshSession = [guid]::NewGuid().ToString()
$testSession = [guid]::NewGuid().ToString()
$bannedUser = [guid]::NewGuid().ToString()

docker rm -f $Container 2>$null | Out-Null
docker run -d --name $Container -e "POSTGRES_PASSWORD=$superPassword" -p "127.0.0.1:${Port}:5432" postgres:17-alpine | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'Não consegui subir o container (o Docker está rodando?).' }

try {
    # pg_isready responde antes do fim da inicialização; a segunda checagem garante o servidor final.
    $ready = $false
    for ($i = 0; $i -lt 60 -and -not $ready; $i++) {
        Start-Sleep -Seconds 1
        docker exec $Container psql -U postgres -tAc 'select 1' 2>$null | Out-Null
        $ready = $LASTEXITCODE -eq 0
    }
    if (-not $ready) { throw 'O Postgres de teste não respondeu em 60 s.' }
    Start-Sleep -Seconds 2

    Invoke-Psql (Get-Content -Raw (Join-Path $PSScriptRoot 'test-db-shim.sql')) 'test-db-shim.sql'
    $migrations = Get-ChildItem (Join-Path $root 'supabase/migrations') -Filter '*.sql' | Sort-Object Name
    foreach ($migration in $migrations) {
        Invoke-Psql (Get-Content -Raw $migration.FullName) $migration.Name
    }
    Write-Host "Banco de teste pronto: shim + $($migrations.Count) migrations."

    Invoke-Psql @"
alter role velos_api password '$apiPassword';
insert into auth.users (id, email, raw_user_meta_data)
values ('$testUser', 'teste@example.com', '{"full_name":"Conta de teste"}'),
       ('$freshUser', 'nova@example.com', '{}');
-- Spec 014: encerrar a conta exige uma sessão viva do usuário; o flow_state (sem FK) também sai.
insert into auth.sessions (id, user_id) values ('$freshSession', '$freshUser');
insert into auth.flow_state (user_id) values ('$freshUser');
-- Spec 022: gerar chave de acesso também exige a sessão viva de quem pede.
insert into auth.sessions (id, user_id) values ('$testSession', '$testUser');
-- Spec 022: chaves que a API não consegue criar e o resolve tem de recusar. Uma vencida ontem
-- (a limpeza só leva depois de 30 dias) e a de uma conta banida no Auth.
insert into auth.users (id, email, banned_until) values ('$bannedUser', 'banida@example.com', now() + interval '1 day');
insert into public.personal_access_tokens (user_id, name, token_hash, last_four, created_at, expires_at)
values ('$testUser', 'Vencida', sha256('velos-teste-chave-vencida'::bytea), 'venc', now() - interval '31 days', now() - interval '1 day'),
       ('$bannedUser', 'Banida', sha256('velos-teste-chave-banida'::bytea), 'bani', now(), now() + interval '30 days');
"@ 'contas de teste'

    $env:ConnectionStrings__Velos = "Host=127.0.0.1;Port=$Port;Database=postgres;Username=velos_api;Password=$apiPassword;SSL Mode=Disable"
    $env:Tests__UserId = $testUser
    $env:Tests__FreshUserId = $freshUser
    $env:Tests__FreshSessionId = $freshSession
    $env:Tests__TestSessionId = $testSession

    $target = if ($All) { Join-Path $root 'api' } else { Join-Path $root 'api/tests/Velos.Infrastructure.IntegrationTests' }
    dotnet test $target --nologo
    if ($LASTEXITCODE -ne 0) { throw 'Há testes falhando.' }
}
finally {
    Remove-Item Env:ConnectionStrings__Velos, Env:Tests__UserId, Env:Tests__FreshUserId, Env:Tests__FreshSessionId, Env:Tests__TestSessionId -ErrorAction SilentlyContinue
    if ($Keep) {
        Write-Host "Banco mantido em 127.0.0.1:$Port (container $Container). Apague com: docker rm -f $Container"
    }
    else {
        docker rm -f $Container | Out-Null
    }
}
