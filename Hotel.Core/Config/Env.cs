namespace Hotel.Core.Config;

public static class Env
{
    private static bool _loaded;

    private static void EnsureLoaded()
    {
        if (_loaded) return;
        DotNetEnv.Env.TraversePath().Load(); // finds .env in parent folders
        _loaded = true;
    }

    public static string Get(string key, string? fallback = null)
    {
        EnsureLoaded();
        return Environment.GetEnvironmentVariable(key)
               ?? fallback
               ?? throw new Exception($"Missing variable '{key}' in .env");
    }

    public static int GetInt(string key, int? fallback = null)
    {
        return int.Parse(Get(key, fallback?.ToString()));
    }
}