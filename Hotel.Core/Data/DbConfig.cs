using Hotel.Core.Config;

namespace Hotel.Core.Data;

public static class DbConfig
{
    public static string ConnectionString()
    {
        
        return $"server={Env.Get("DB_HOST")};port={Env.Get("DB_PORT")};database={Env.Get("DB_NAME")};" +
               $"user={Env.Get("DB_USER")};password={Env.Get("DB_PASSWORD")}";
    }
}