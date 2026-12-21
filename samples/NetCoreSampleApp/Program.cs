/*
 * This sample shows how the Db class can be configured with DI in a standard .Net Core
 * application that is based on the generic host.
 * 
 * The IDb service is added as a scoped service. The connection string is read from an 
 * appSettings.json file and the DbProviderFactory instance is passed in directly.
 * 
 */

using System;
using System.Data.SQLite;
using System.IO;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Net.Code.ADONet;
using NetCoreSampleApp;

#pragma warning disable

var host = new HostBuilder()
    .ConfigureAppConfiguration((c, conf) =>
    {
        conf
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appSettings.json")
            .AddInMemoryCollection();
    })
    .ConfigureServices((context, services) =>
    {
        services
            .AddScoped<IDb, Db>(
                serviceProvider => new Db(
                    context.Configuration.GetSection("Db").Get<DbSettings>().ConnectionString,
                    SQLiteFactory.Instance)
                )
            .AddTransient<SomeService>()
            .AddTransient<SomeDependency>()
            .AddHostedService<MyHostedService>();
    }).Build();

host.Run();
