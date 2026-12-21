using Microsoft.EntityFrameworkCore;
using Sso.Api.Data;

public partial class Program
{
    private static async Task InitializeAsync(WebApplication app, IConfiguration configuration)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var journalMode = await SqlitePragmas.EnableWalAsync(db);
        Console.WriteLine($"[sso][sqlite] journal_mode={journalMode}");
        await MigrationRunner.ApplyAsync(
            db.Database.GetDbConnection(),
            Path.Combine(AppContext.BaseDirectory, "Migrations"));
    }
}
