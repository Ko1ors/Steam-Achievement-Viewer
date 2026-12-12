using AutoMapper;
using ElectronNET.API;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Sav.Common.Interfaces;
using Sav.Common.Mapping;
using Sav.Common.Repositories;
using Sav.Common.Services;
using Sav.Infrastructure;
using Sav.Infrastructure.Entities;
using Sav.WebApp.Services;
using Serilog;
using System.Xml;

namespace Sav.WebApp
{
    public class Startup
    {
        public async Task ConfigureAsync(string[] args)
        {
            // v1 wrote relative to the working directory; the app directory is the only writable
            // location a packaged (portable) build is guaranteed to have.
            Log.Logger = new LoggerConfiguration()
                .WriteTo.File(Path.Combine(AppContext.BaseDirectory, "logs", "log-.log"),
                    rollingInterval: RollingInterval.Day,
                    outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level}] {SourceContext} {MemberName}() | {Message} {Exception}{NewLine}")
                .CreateLogger();

            // Configure the HTTP request pipeline.
            var builder = WebApplication.CreateBuilder(args);
            builder.Services.AddCors(o => o.AddPolicy("DefaultPolicy", builder =>
            {
                builder.SetIsOriginAllowed(origin => true)
                       .AllowAnyMethod()
                       .AllowAnyHeader()
                       .AllowCredentials();
            }));

            builder.WebHost.UseElectron(args);

            builder.Services.AddElectron();

            builder.Services.AddControllers();

            ConfigureServices(builder.Services);

            var app = builder.Build();

            var currentUser = app.Services.GetRequiredService<ICurrentUserService>();
            Log.Information("Current user: {SteamID}", currentUser.SteamId ?? "(not configured)");

            if (app.Environment.IsDevelopment())
            {
                app.UseCors("DefaultPolicy");
            }

            app.UseHttpsRedirection();
            app.UseStaticFiles();
            app.UseAuthorization();
            app.MapControllerRoute(
                name: "default",
                pattern: "/api/{controller=Home}/{action=Index}/{id?}");

            app.MapWhen(context => !context.Request.Path.StartsWithSegments("/api"), builder =>
            {
                builder.UseSpa(spa =>
                {
                    spa.Options.DefaultPageStaticFileOptions = new StaticFileOptions
                    {
                        FileProvider = new PhysicalFileProvider(
                            Path.Combine(Directory.GetCurrentDirectory(), "wwwroot")),
                        RequestPath = ""
                    };
                });
            });

            await app.StartAsync();

            // Open the Electron-Window here
            if (HybridSupport.IsElectronActive)
                await Electron.WindowManager.CreateWindowAsync();

            app.WaitForShutdown();
        }

        private static string GetSettingsFilePath()
        {
            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return Path.Combine(localAppData, "SteamAchievementViewer", "settings.json");
        }

        private void ConfigureServices(IServiceCollection services)
        {
            //Factories
            services.AddScoped(typeof(IServiceFactory<>), typeof(ServiceFactory<>));

            // Services
            services.AddTransient<IClientService<XmlDocument>, XmlClientService>();
            services.AddSingleton<ISteamApiClientService, SteamApiClientService>();
            services.AddSingleton<IGameCoverService, GameCoverService>();
            // Scoped: SteamService owns repositories with long-lived DbContexts, so a singleton
            // instance would be shared across concurrent request threads.
            services.AddScoped<ISteamService, SteamService>();
            services.AddTransient<IGameAchievementsService, GameAchievementsService>();
            services.AddSingleton(typeof(IQueueService<>), typeof(QueueService<>));
            services.AddSingleton<IQueueService<UserGameEntity>>(_ =>
                new QueueService<UserGameEntity>(userGame => $"{userGame.UserId}:{userGame.AppID}"));
            services.AddSingleton<IAchievementsSyncTrackerService, AchievementsSyncTrackerService>();
            services.AddTransient<IAchievementsWorkerService, AchievementsWorkerService>();
            services.AddHostedService<AchievementsSyncBackgroundService>();
            services.AddHostedService<AutoUpdateBackgroundService>();
            services.AddSingleton<ISettingsService>(_ => new JsonSettingsService(GetSettingsFilePath()));
            services.AddSingleton<ICurrentUserService, CurrentUserService>();

            // Repositories
            services.AddSingleton(typeof(IListRepository<>), typeof(ListRepository<>));
            services.AddTransient(typeof(IEntityRepository<>), typeof(EntityRepository<>));
            services.AddTransient<IUserEntityRepository, UserEntityRepository>();
            services.AddTransient<IGameEntityRepository, GameEntityRepository>();

            // Mapping
            services.AddAutoMapper(AppDomain.CurrentDomain.GetAssemblies());

            // Logging
            services.AddLogging(configure =>
            {
                configure.AddSerilog(dispose: true);
                configure.AddDebug();
                configure.AddConsole();
            });

            // Database
            using (var context = new SteamContext())
            {
                context.Database.Migrate();
            }

            var config = new MapperConfiguration(cfg => { cfg.AddProfile<MappingProfile>(); }).CreateMapper();
            config.ConfigurationProvider.AssertConfigurationIsValid();

        }
    }
}
