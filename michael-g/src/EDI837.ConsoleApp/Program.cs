using dotenv.net.Configuration;
using EDI837.ConsoleApp;
using EDI837.ConsoleApp.Services;
using EDI837.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using var cts = new CancellationTokenSource();

var host = Host.CreateDefaultBuilder(args)
    .ConfigureAppConfiguration(configuration => configuration.AddDotNetEnv())
    .ConfigureServices(
        (context, services) =>
        {
            var config = context.Configuration;
            services.AddConsoleAppDependencies()
                .AddServicesDependencies(config)
                .AddHostedService<AppHostedService>();
        }
    );

var app = host.Build();

await app.RunAsync(cts.Token);
