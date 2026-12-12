using AutoMapper;
using ElectronNET.API;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Sav.Common;
using Sav.Common.Interfaces;
using Sav.Common.Mapping;
using Sav.Common.Services;
using Sav.Infrastructure;
using Sav.WebApp.Services;
using Serilog;

namespace Sav.WebApp
{
    public class Startup
    {
        public async Task ConfigureAsync(string[] args)
        {
            Log.Logger = new LoggerConfiguration()
                .WriteTo.File(Path.Combine(AppContext.BaseDirectory, "logs", "log-.log"),
                    rollingInterval: RollingInterval.Day,
                    outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level}] {SourceContext} {MemberName}() | {Message} {Exception}{NewLine}")
                .CreateLogger();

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

            var mode = HybridSupport.IsElectronActive
                ? AppMode.Desktop
                : builder.Configuration.GetValue<AppMode>("AppMode", AppMode.Desktop);

            ConfigureServices(builder.Services, mode);

            var app = builder.Build();

            Log.Information("App mode: {AppMode}", mode);
            if (mode == AppMode.Desktop)
            {
                using var scope = app.Services.CreateScope();
                var currentUser = scope.ServiceProvider.GetRequiredService<ICurrentUserService>();
                Log.Information("Current user: {SteamID}", currentUser.SteamId ?? "(not configured)");
            }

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

            if (HybridSupport.IsElectronActive)
                await Electron.WindowManager.CreateWindowAsync();

            app.WaitForShutdown();
        }

        private void ConfigureServices(IServiceCollection services, AppMode mode)
        {
            services.AddSavCoreServices();
            // Keep the Electron override and the selected service lifetimes consistent for this host.
            services.AddSingleton(typeof(AppMode), mode);

            if (mode == AppMode.Desktop)
            {
                services.AddDesktopState();
            }
            else
            {
                services.AddHttpContextAccessor();
                services.AddSingleton<ISettingsService>(_ => new JsonSettingsService(GetSettingsFilePath()));
                services.AddScoped<ICurrentUserService, RequestCurrentUserService>();
            }

            services.AddHostedService<AchievementsSyncBackgroundService>();
            services.AddHostedService<AutoUpdateBackgroundService>();

            services.AddAutoMapper(AppDomain.CurrentDomain.GetAssemblies());

            services.AddLogging(configure =>
            {
                configure.AddSerilog(dispose: true);
                configure.AddDebug();
                configure.AddConsole();
            });

            using (var context = new SteamContext())
            {
                context.Database.Migrate();
            }

            var config = new MapperConfiguration(cfg => { cfg.AddProfile<MappingProfile>(); }).CreateMapper();
            config.ConfigurationProvider.AssertConfigurationIsValid();
        }

        private static string GetSettingsFilePath()
        {
            return JsonSettingsService.GetDefaultPath();
        }
    }
}
