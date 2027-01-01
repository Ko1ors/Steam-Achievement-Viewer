using AutoMapper;
using ElectronNET.API;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Data.Sqlite;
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
            var mode = HybridSupport.IsElectronActive
                ? AppMode.Desktop
                : builder.Configuration.GetValue<AppMode>("AppMode", AppMode.Web);

            Log.Logger = new LoggerConfiguration()
                .WriteTo.File(Path.Combine(AppContext.BaseDirectory, "logs", "log-.log"),
                    rollingInterval: RollingInterval.Day,
                    outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level}] {SourceContext} {MemberName}() | {Message} {Exception}{NewLine}")
                .CreateLogger();

            ConfigureServices(builder.Services, mode, builder.Configuration[mode == AppMode.Desktop ? "Desktop:DataDirectory" : "Data:Directory"]);

            var app = builder.Build();

            using (var scope = app.Services.CreateScope())
                scope.ServiceProvider.GetRequiredService<SteamContext>().Database.Migrate();

            Log.Information("App mode: {AppMode}", mode);
            Log.Information("Build: {Version} (commit {Commit})", BuildInfo.Display, BuildInfo.Commit);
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

            if (mode == AppMode.Web)
            {
                app.UseForwardedHeaders(new ForwardedHeadersOptions
                {
                    ForwardedHeaders = ForwardedHeaders.XForwardedProto
                });
                app.MapGet("/api/health", async (SteamContext context, ISettingsService settings, IVersionService version) =>
                {
                    if (string.IsNullOrWhiteSpace(settings.Get().SteamApiKey) ||
                        !await context.Database.CanConnectAsync())
                        return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);

                    return Results.Ok(new
                    {
                        status = "ready",
                        version = version.Version,
                        commit = version.Commit,
                        display = version.Display
                    });
                });
                // Unauthenticated on purpose: identifies exactly what is deployed.
                app.MapGet("/api/version", (IVersionService version) =>
                    Results.Ok(new
                    {
                        version = version.Version,
                        commit = version.Commit,
                        shortCommit = version.ShortCommit,
                        display = version.Display,
                        commitUrl = version.CommitUrl
                    }));
            }

            app.UseHttpsRedirection();
            app.UseStaticFiles();
            app.UseAuthentication();
            app.UseAuthorization();
            app.MapSteamSignIn();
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

        private void ConfigureServices(IServiceCollection services, AppMode mode, string? databaseDirectory)
        {
            services.AddSavCoreServices();
            services.AddSingleton<IVersionService, VersionService>();
            services.AddControllers();
            services.AddSteamSignIn();
            // Keep the Electron override and the selected service lifetimes consistent for this host.
            services.AddSingleton(typeof(AppMode), mode);
            services.AddSingleton<LibraryRefreshService>();
            services.AddHostedService<AchievementsSyncBackgroundService>();

            if (mode == AppMode.Desktop && databaseDirectory == null)
                services.AddTransient<SteamContext>();
            else
            {
                var directory = Directory.CreateDirectory(databaseDirectory ?? AppContext.BaseDirectory);
                var connection = new SqliteConnectionStringBuilder
                {
                    DataSource = Path.Combine(directory.FullName, "sav.db")
                }.ToString();
                services.AddDbContext<SteamContext>(options => options.UseLazyLoadingProxies().UseSqlite(connection),
                    contextLifetime: ServiceLifetime.Transient);
            }

            if (mode == AppMode.Desktop)
            {
                services.AddDesktopState(databaseDirectory == null ? null : Path.Combine(databaseDirectory, "settings.json"));
                services.AddHostedService<AutoUpdateBackgroundService>();
            }
            else
            {
                services.AddHttpContextAccessor();
                services.AddSingleton<ISettingsService, WebSettingsService>();
                services.AddScoped<ICurrentUserService, RequestCurrentUserService>();
            }

            services.AddAutoMapper(AppDomain.CurrentDomain.GetAssemblies());

            services.AddLogging(configure =>
            {
                configure.AddSerilog(dispose: true);
                configure.AddDebug();
                configure.AddConsole();
            });

            var config = new MapperConfiguration(cfg => { cfg.AddProfile<MappingProfile>(); }).CreateMapper();
            config.ConfigurationProvider.AssertConfigurationIsValid();
        }
    }
}
