using Hotel.Core.Config;

namespace Hotel.Core.Data;

public static class DbConfig
{
    public static string ConnectionString() =>
        $"Host={Env.Get("DB_HOST")};Port={Env.Get("DB_PORT", "5432")};" +
        $"Database={Env.Get("DB_NAME")};Username={Env.Get("DB_USER")};" +
        $"Password={Env.Get("DB_PASSWORD")}";
}