using AIBrowser.Shared.Constants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace AIBrowser.Infrastructure.Persistence;

public class AIBrowserDbContextFactory : IDesignTimeDbContextFactory<AIBrowserDbContext>
{
    public AIBrowserDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<AIBrowserDbContext>();
        Directory.CreateDirectory(AppConstants.AppDataFolder);
        optionsBuilder.UseSqlite($"Data Source={AppConstants.DatabasePath}");
        return new AIBrowserDbContext(optionsBuilder.Options);
    }
}
