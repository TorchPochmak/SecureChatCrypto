using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace SecureChat.Database;

public class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<SecureChatDbContext>
{
    public SecureChatDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<SecureChatDbContext>();
        optionsBuilder.UseNpgsql("Host=localhost;Port=5432;Database=securechatdb;Username=admin;Password=password");

        return new SecureChatDbContext(optionsBuilder.Options);
    }
}