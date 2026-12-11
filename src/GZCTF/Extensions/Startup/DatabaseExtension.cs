using Microsoft.EntityFrameworkCore;
using Npgsql;
using Serilog;

namespace GZCTF.Extensions.Startup;

internal static class DatabaseExtension
{
    extension(WebApplicationBuilder builder)
    {
        internal void ConfigureDatabase()
        {
            if (!builder.Configuration.GetSection("ConnectionStrings").GetSection("Database").Exists())
                ExitWithFatalMessage(
                    StaticLocalizer[nameof(Resources.Program.Database_NoConnectionString)]);

            var connectionString = DisableGssEncryptionUnlessConfigured(
                builder.Configuration.GetConnectionString("Database")!);

            builder.Services.AddDbContext<AppDbContext>(options =>
                {
                    // Single query by default: one statement is inherently consistent, so a
                    // concurrent write cannot make EF 11 throw DbQueryConcurrencyException.
                    // Where a query must split (multiple or large collections), call
                    // AsSplitQuery() explicitly and run it inside a repeatable-read
                    // transaction so all of its statements share one snapshot.
                    options.UseNpgsql(connectionString,
                        o => o.UseQuerySplittingBehavior(QuerySplittingBehavior.SingleQuery));

                    if (!builder.Environment.IsDevelopment())
                        return;

                    options.EnableSensitiveDataLogging();
                    options.EnableDetailedErrors();
                }
            );

            try
            {
                builder.Configuration.AddEntityConfiguration(options =>
                {
                    options.UseNpgsql(connectionString);
                });
            }
            catch (Exception e)
            {
                if (builder.Configuration.GetSection("ConnectionStrings").GetSection("Database").Exists())
                    Log.Logger.Error(StaticLocalizer[
                        nameof(Resources.Program.Database_CurrentConnectionString),
                        builder.Configuration.GetConnectionString("Database") ?? "null"]);
                ExitWithFatalMessage(
                    StaticLocalizer[nameof(Resources.Program.Database_ConnectionFailed), e.Message]);
            }
        }
    }

    internal static string DisableGssEncryptionUnlessConfigured(string connectionString)
    {
        var connectionBuilder = new NpgsqlConnectionStringBuilder(connectionString);

        // Npgsql prefers GSS encryption by default. On Alpine, the GSSAPI call path can
        // corrupt the native heap in krb5-libs (alpine/aports#18185,
        // dotnet/runtime#123782), so keep GSS opt-in instead of using the Npgsql default.
        if (!connectionBuilder.Keys.Any(key =>
                string.Equals(key, "GSS Encryption Mode", StringComparison.OrdinalIgnoreCase)))
            connectionBuilder.GssEncryptionMode = GssEncryptionMode.Disable;

        return connectionBuilder.ConnectionString;
    }
}
