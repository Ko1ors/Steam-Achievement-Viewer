using Microsoft.Extensions.DependencyInjection;
using Sav.Common.Interfaces;
using Sav.Common.Repositories;
using Sav.Infrastructure.Entities;
using System.Xml;

namespace Sav.Common.Services
{
    public static class ServiceCollectionExtensions
    {
        public static IServiceCollection AddSavCoreServices(this IServiceCollection services)
        {
            services.AddScoped(typeof(IServiceFactory<>), typeof(ServiceFactory<>));
            services.AddTransient<IClientService<XmlDocument>, XmlClientService>();
            services.AddSingleton<ISteamApiClientService, SteamApiClientService>();
            // SteamService owns repositories with DbContexts that must not be shared across requests.
            services.AddScoped<ISteamService, SteamService>();
            services.AddSingleton<IGameCoverService, GameCoverService>();
            services.AddTransient<IGameAchievementsService, GameAchievementsService>();
            services.AddSingleton(typeof(IQueueService<>), typeof(QueueService<>));
            services.AddSingleton<IQueueService<UserGameEntity>>(_ =>
                new QueueService<UserGameEntity>(userGame => $"{userGame.UserId}:{userGame.AppID}"));
            services.AddSingleton<IAchievementsSyncTrackerService, AchievementsSyncTrackerService>();
            services.AddTransient<IAchievementsWorkerService, AchievementsWorkerService>();

            services.AddSingleton(typeof(IListRepository<>), typeof(ListRepository<>));
            services.AddTransient(typeof(IEntityRepository<>), typeof(EntityRepository<>));
            services.AddTransient<IUserEntityRepository, UserEntityRepository>();
            services.AddTransient<IGameEntityRepository, GameEntityRepository>();

            return services;
        }

        public static IServiceCollection AddDesktopState(this IServiceCollection services, string? settingsFilePath = null)
        {
            services.AddSingleton<ISettingsService>(_ =>
                new JsonSettingsService(settingsFilePath ?? JsonSettingsService.GetDefaultPath()));
            services.AddSingleton<ICurrentUserService, DesktopCurrentUserService>();
            return services;
        }
    }
}
