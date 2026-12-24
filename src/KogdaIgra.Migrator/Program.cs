using JoinRpg.Common.WebInfrastructure;
using JoinRpg.Common.WebInfrastructure.DataProtection;
using JoinRpg.Common.WebInfrastructure.EfCoreMigration;
using KogdaIgra.Dal.Auth;
using Microsoft.Extensions.Hosting;

Host.CreateDefaultBuilder(args)
    // Без appsettings.json логирование не настроится, а искать его в текущем каталоге ненадёжно.
    .UseContentRoot(AppContext.BaseDirectory)
    .UseJoinSerilog("KogdaIgra.Migrator")
    .ConfigureServices((context, services) =>
    {
        services.AddMigrationsLauncher();
        services.RegisterMigrator<KogdaIgraAuthDbContext>(
            context.Configuration,
            context.HostingEnvironment,
            KogdaIgraAuthDbContext.ConnectionStringName,
            KogdaIgraAuthDbContext.Configure);
        services.RegisterMigrator<DataProtectionDbContext>(
            context.Configuration, context.HostingEnvironment, "DataProtection");
    })
    .Build()
    .Run();
