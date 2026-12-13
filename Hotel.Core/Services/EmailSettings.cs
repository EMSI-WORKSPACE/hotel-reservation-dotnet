using Hotel.Core.Config;

namespace Hotel.Core.Services;

public sealed class EmailSettings
{
    public string Host { get; init; } = "smtp.gmail.com";
    public int Port { get; init; } = 587;
    public string User { get; init; } = "";
    public string Password { get; init; } = "";
    public string From { get; init; } = "";
    public string FromName { get; init; } = "Hotel Reservation";

    public static EmailSettings FromEnv()
    {
        var portText = Env.Get("SMTP_PORT");
        return new EmailSettings
        {
            Host = ValueOrDefault(Env.Get("SMTP_HOST"), "smtp.gmail.com"),
            Port = int.TryParse(portText, out var port) ? port : 587,
            User = Env.Get("SMTP_USER"),
            Password = Env.Get("SMTP_PASSWORD"),
            From = ValueOrDefault(Env.Get("SMTP_FROM"), Env.Get("SMTP_USER")),
            FromName = ValueOrDefault(Environment.GetEnvironmentVariable("SMTP_FROM_NAME"), "Hotel Reservation")
        };
    }

    private static string ValueOrDefault(string? value, string fallback) =>
        string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
}
