using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Velos.Application.Abstractions;
using Velos.Application.AccessKeys;
using Velos.Infrastructure.Persistence;
using Velos.Infrastructure.Indicators;
using Velos.Infrastructure.Push;
using Velos.Infrastructure.Supabase;

namespace Velos.Infrastructure;

public static class DependencyInjection
{
    /// <param name="connectionString">
    /// Conexão do role <c>velos_api</c> pelo pooler de sessão do Supabase. Vem do
    /// <c>dotnet user-secrets</c> (dev) ou de variável de ambiente (produção), nunca de arquivo versionado.
    /// </param>
    /// <param name="vapid">Chaves do Web Push (spec 018). Sem chave privada, os lembretes ficam indisponíveis.</param>
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, string connectionString, SupabaseSettings supabase, VapidKeys vapid)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        ArgumentNullException.ThrowIfNull(supabase);
        ArgumentNullException.ThrowIfNull(vapid);

        services.AddDbContext<VelosDbContext>(options => options.UseNpgsql(connectionString));
        services.AddScoped<UserDbSession>();
        services.AddScoped<ILoginLockout, LoginLockoutStore>();
        services.AddScoped<IProfileReader, ProfileReader>();
        services.AddScoped<IMyAccountStore, MyAccountStore>();
        services.AddScoped<IAccessKeyStore, AccessKeyStore>();
        services.AddScoped<IAccessKeyResolver, AccessKeyResolver>();
        services.AddScoped<IAccountStore, AccountStore>();
        services.AddScoped<ICategoryStore, CategoryStore>();
        services.AddScoped<ITransactionStore, TransactionStore>();
        services.AddScoped<IInvoiceStore, InvoiceStore>();
        services.AddScoped<IDashboardStore, DashboardStore>();
        services.AddScoped<ISubscriptionRadarStore, SubscriptionRadarStore>();
        services.AddScoped<IGoalStore, GoalStore>();
        services.AddScoped<ISimulationStore, SimulationStore>();
        services.AddScoped<ICategoryLimitStore, CategoryLimitStore>();
        services.AddScoped<IFixedItemStore, FixedItemStore>();
        services.AddScoped<IStatementImportStore, StatementImportStore>();
        services.AddScoped<IDatabaseHealth, DatabaseHealth>();
        services.AddScoped<IReminderStore, ReminderStore>();
        services.AddScoped<JobDbSession>();
        services.AddScoped<IReminderJobStore, ReminderJobStore>();

        // Web Push (ADR 0025): sem seguir redirecionamentos — o serviço de push não pode mandar o
        // pedido para outro endereço (RN9). Timeout curto: um serviço lento não trava o ciclo.
        services.AddSingleton(vapid);
        services.AddHttpClient<IPushSender, WebPushSender>(client => client.Timeout = TimeSpan.FromSeconds(10))
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            });

        // Indicadores do Banco Central (spec 019, ADR 0026): a memória vive o processo inteiro; o
        // cliente HTTP só fala com o BCB, sem seguir redirecionamentos e com timeout curto.
        services.AddSingleton<IndicatorsCache>();
        services.AddScoped<IIndicatorsProvider, BcbIndicatorsProvider>();
        services.AddHttpClient<BcbSgsClient>(client =>
            {
                client.BaseAddress = new Uri(BcbSgsClient.BaseAddress);
                client.Timeout = TimeSpan.FromSeconds(5);
                client.MaxResponseContentBufferSize = 256 * 1024;
            })
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            });

        services.AddHttpClient<IIdentityProvider, SupabaseAuthClient>(client =>
        {
            client.BaseAddress = supabase.AuthBaseAddress;
            client.Timeout = TimeSpan.FromSeconds(10);
            client.DefaultRequestHeaders.Add("apikey", supabase.PublishableKey);
            // Pede o formato de erro atual do GoTrue (código em "code").
            client.DefaultRequestHeaders.Add("X-Supabase-Api-Version", "2024-01-01");
        });

        return services;
    }
}
