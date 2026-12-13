using Hotel.Core.Config;

namespace Hotel.Core.Services;

// Where room images live on disk.
// IMAGES_DIR (.env) = absolute path of Hotel.Client/wwwroot/uploads/rooms (one value per developer).
// ImageChambre.Chemin = "uploads/rooms/<guid>.ext", relative to wwwroot, so the website can use "~/" + Chemin.
public static class ImageStorage
{
    public const string RelativeFolder = "uploads/rooms";
    public const long MaxFileBytes = 5 * 1024 * 1024;
    public static readonly string[] AllowedExtensions = [".jpg", ".jpeg", ".png", ".webp"];

    // Throws InvalidOperationException with a clear message if IMAGES_DIR is missing or wrong.
    public static string GetRootFolder()
    {
        var dir = Env.Get("IMAGES_DIR", "").Trim();
        if (dir.Length == 0)
            throw new InvalidOperationException(
                "IMAGES_DIR is not set in .env. Set it to the absolute path of Hotel.Client/wwwroot/uploads/rooms.");
        if (!Path.IsPathRooted(dir))
            throw new InvalidOperationException($"IMAGES_DIR must be an absolute path (current value: \"{dir}\").");
        if (!Directory.Exists(dir))
            throw new InvalidOperationException(
                $"The images folder does not exist: \"{dir}\". Create it or fix IMAGES_DIR in .env.");
        return dir;
    }

    // Absolute path of a stored image (null if the folder is not configured).
    public static string? TryGetFullPath(string chemin)
    {
        try
        {
            return Path.Combine(GetRootFolder(), Path.GetFileName(chemin));
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }
}