using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Velos.Application.AccessKeys;
using Velos.Application.Accounts;
using Velos.Application.Auth;
using Velos.Application.Cards;
using Velos.Application.Categories;
using Velos.Application.Dashboard;
using Velos.Application.Goals;
using Velos.Application.Auth.Google;
using Velos.Application.Auth.PasswordReset;
using Velos.Application.Auth.SignIn;
using Velos.Application.Auth.SignOut;
using Velos.Application.Auth.SignUp;
using Velos.Application.Profiles;
using Velos.Application.Indicators;
using Velos.Application.Reminders;
using Velos.Application.Simulation;
using Velos.Application.Statements;
using Velos.Application.Transactions;

namespace Velos.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(AssemblyMarker).Assembly, includeInternalTypes: true);
        services.TryAddSingleton(TimeProvider.System);

        services.AddScoped<SignInHandler>();
        services.AddScoped<SignUpHandler>();
        services.AddScoped<SignOutHandler>();
        services.AddScoped<GetCurrentProfileHandler>();
        services.AddScoped<UpdateProfileHandler>();
        services.AddScoped<ExportMyDataHandler>();
        services.AddScoped<DeleteMyAccountHandler>();
        // Chaves de acesso pessoais (spec 022). A senha é reconferida pelo mesmo caminho do login.
        services.AddScoped<PasswordProof>();
        services.AddScoped<CreateAccessKeyHandler>();
        services.AddScoped<ListAccessKeysHandler>();
        services.AddScoped<RevokeAccessKeyHandler>();
        services.AddScoped<RequestPasswordResetHandler>();
        services.AddScoped<ConfirmPasswordResetHandler>();
        services.AddScoped<ChangePasswordHandler>();
        services.AddScoped<RequestSignUpConfirmationHandler>();
        services.AddScoped<ConfirmSignUpHandler>();
        services.AddScoped<StartGoogleSignInHandler>();
        services.AddScoped<CompleteGoogleSignInHandler>();

        services.AddScoped<ListAccountsHandler>();
        services.AddScoped<GetAccountHandler>();
        services.AddScoped<CreateAccountHandler>();
        services.AddScoped<UpdateAccountHandler>();
        services.AddScoped<GetAccountDeletionImpactHandler>();
        services.AddScoped<DeleteAccountHandler>();
        services.AddScoped<GetInvoiceHandler>();

        services.AddScoped<ListCategoriesHandler>();
        services.AddScoped<GetCategoryHandler>();
        services.AddScoped<CreateCategoryHandler>();
        services.AddScoped<UpdateCategoryHandler>();
        services.AddScoped<GetCategoryDeletionImpactHandler>();
        services.AddScoped<DeleteCategoryHandler>();

        services.AddScoped<ListTransactionsHandler>();
        services.AddScoped<GetTransactionHandler>();
        services.AddScoped<CreateTransactionHandler>();
        services.AddScoped<UpdateTransactionHandler>();
        services.AddScoped<DeleteTransactionHandler>();

        services.AddScoped<PreviewImportHandler>();
        services.AddScoped<ConfirmImportHandler>();

        services.AddScoped<GetDashboardHandler>();
        services.AddScoped<GetWeekSummaryHandler>();
        services.AddScoped<Subscriptions.GetSubscriptionRadarHandler>();
        services.AddScoped<ListNextInvoicesHandler>();

        services.AddScoped<GetSimulationBaseHandler>();

        services.AddScoped<Limits.GetMonthLimitsHandler>();
        services.AddScoped<Limits.SetCategoryLimitHandler>();
        services.AddScoped<Limits.RemoveCategoryLimitHandler>();

        services.AddScoped<FixedItems.GetFixedMonthHandler>();
        services.AddScoped<FixedItems.GetFixedItemHandler>();
        services.AddScoped<FixedItems.CreateFixedItemHandler>();
        services.AddScoped<FixedItems.UpdateFixedItemHandler>();
        services.AddScoped<FixedItems.PauseFixedItemHandler>();
        services.AddScoped<FixedItems.DeleteFixedItemHandler>();
        services.AddScoped<FixedItems.ListFixedItemCandidatesHandler>();
        services.AddScoped<FixedItems.ChangeFixedMonthHandler>();

        services.AddScoped<ListGoalsHandler>();
        services.AddScoped<GetGoalHandler>();
        services.AddScoped<CreateGoalHandler>();
        services.AddScoped<UpdateGoalHandler>();
        services.AddScoped<DeleteGoalHandler>();
        services.AddScoped<AddContributionHandler>();
        services.AddScoped<UpdateContributionHandler>();
        services.AddScoped<DeleteContributionHandler>();

        services.AddScoped<GetReminderSettingsHandler>();
        services.AddScoped<SaveReminderSettingsHandler>();
        services.AddScoped<SavePushDeviceHandler>();
        services.AddScoped<RemovePushDeviceHandler>();
        services.AddScoped<SendTestPushHandler>();
        services.AddScoped<DailyReminderJob>();

        // Spec 019.
        services.AddScoped<GetIndicatorsHandler>();

        return services;
    }
}
