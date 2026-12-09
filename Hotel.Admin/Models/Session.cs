using Hotel.Core.Models;

namespace Hotel.Admin;

public static class Session
{
    public static Employe? CurrentUser { get; set; }
}