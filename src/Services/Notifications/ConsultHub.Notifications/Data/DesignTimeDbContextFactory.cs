using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace ConsultHub.Notifications.Data;

/// <summary>Creates the selected provider's DbContext for EF Core migration commands.</summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<NotificationsDbContext>
{
    public NotificationsDbContext CreateDbContext(string[] args)
    {
        var provider = ReadArgument(args, "--provider")
            ?? Environment.GetEnvironmentVariable("CONSULTHUB_DB_PROVIDER")
            ?? "SqlServer";

        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile("appsettings.Development.json", optional: true)
            .AddJsonFile("appsettings.Local.json", optional: true)
            .AddJsonFile(Path.Combine(Directory.GetCurrentDirectory(), "appsettings.Local.json"), optional: true)
            .AddEnvironmentVariables()
            .Build();

        var connectionString = configuration.GetConnectionString(provider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase) ? "NotificationsSqlServer" : "NotificationsPostgreSql");
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException("ConnectionStrings:NotificationsSqlServer or ConnectionStrings:NotificationsPostgreSql is missing. Set it in appsettings or environment variables.");

        var options = new DbContextOptionsBuilder<NotificationsDbContext>();
        if (provider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase))
            options.UseSqlServer(connectionString, sql => sql.MigrationsHistoryTable("__EFMigrationsHistory_Notifications"));
        else if (provider.Equals("PostgreSql", StringComparison.OrdinalIgnoreCase))
            options.UseNpgsql(connectionString, pg => pg.MigrationsHistoryTable("__EFMigrationsHistory_Notifications"));
        else
            throw new InvalidOperationException($"Unknown provider '{provider}'. Use SqlServer or PostgreSql.");

        return new NotificationsDbContext(options.Options);
    }

    private static string? ReadArgument(string[] args, string name)
    {
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i].Equals(name, StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                return args[i + 1];
            if (args[i].StartsWith(name + "=", StringComparison.OrdinalIgnoreCase))
                return args[i][(name.Length + 1)..];
        }
        return null;
    }
}
