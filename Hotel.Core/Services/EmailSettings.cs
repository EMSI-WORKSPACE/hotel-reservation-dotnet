using Hotel.Core.Config;

namespace Hotel.Core.Services;

public class EmailSettings
{
    public string Host { get; init; } = "";
    public int Port { get; init; }
    public string User { get; init; } = "";
    public string Password { get; init; } = "";
    public string From { get; init; } = "";
    public string FromName { get; init; } = "Hotel Reservation";
    
    public static EmailSettings FromEnv()
    {
       
        return new EmailSettings
        {
            Host = Env.Get("SMTP_HOST"),
            Port = int.Parse(Env.Get("SMTP_PORT")),
            User = Env.Get("SMTP_USER"),
            Password = Env.Get("SMTP_PASSWORD"),
            From = Env.Get("SMTP_FROM"),
            FromName = Environment.GetEnvironmentVariable("SMTP_FROM_NAME") ?? "Hotel Reservation"
        };
    }
}