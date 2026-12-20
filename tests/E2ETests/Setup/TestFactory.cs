using Common;
using E2ETests.Setup;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Serilog;
using Xunit;

[assembly: AssemblyFixture(typeof(TestFactory))]

namespace E2ETests.Setup;

public sealed class TestFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public Uri? BaseAddress { get; private set; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.UseEnvironment(Environments.Development);
        builder.ConfigureAppConfiguration(static (_, builder) =>
        {
            var settings = new Dictionary<string, string?>
            {
                { "AppLogging:ConsoleEnabled", EnvVarUtils.EnableTestAppLogging.ToString() }
            };
            builder.AddInMemoryCollection(settings);
        });
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        builder.UseSerilog(static (ctx, sp, config) =>
        {
            config.MinimumLevel.Error();

            if (EnvVarUtils.EnableTestAppLogging)
            {
                config.WriteTo.Console();
            }
        },
            preserveStaticLogger: true,
            writeToProviders: false
            );

        return base.CreateHost(builder);
    }

    public ValueTask InitializeAsync()
    {
        UseKestrel(static options =>
        {
            options.Listen(System.Net.IPAddress.Loopback, 0);
        });

        var address = Services
            .GetRequiredService<IServer>()
            .Features
            .Get<IServerAddressesFeature>()
            ?.Addresses
            ?.First();

        ArgumentNullException.ThrowIfNull(address);

        BaseAddress = new Uri(address);
        return ValueTask.CompletedTask;
    }
}
