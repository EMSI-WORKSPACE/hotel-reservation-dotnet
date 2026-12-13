using Hotel.Core.Data;
using Hotel.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Core.Services;

public class ImageChambreService(IDbContextFactory<HotelDbContext> factory)
    : Service<ImageChambre>(factory), IImageChambreService
{
    public async Task<List<ImageChambre>> GetByTypeAsync(int typeId)
    {
        await using var db = await Factory.CreateDbContextAsync();
        return await db.Images.AsNoTracking()
            .Where(i => i.TypeChambreId == typeId)
            .OrderByDescending(i => i.EstPrincipale).ThenBy(i => i.Id)
            .ToListAsync();
    }

    public async Task<ImageChambre> AddImageAsync(int typeId, string sourceFilePath)
    {
        // 1. Check the file
        if (string.IsNullOrWhiteSpace(sourceFilePath) || !File.Exists(sourceFilePath))
            throw new ArgumentException("The selected file does not exist.");
        var ext = Path.GetExtension(sourceFilePath).ToLowerInvariant();
        if (!ImageStorage.AllowedExtensions.Contains(ext))
            throw new ArgumentException(
                $"Unsupported file type \"{ext}\". Allowed: {string.Join(", ", ImageStorage.AllowedExtensions)}.");
        if (new FileInfo(sourceFilePath).Length > ImageStorage.MaxFileBytes)
            throw new ArgumentException(
                $"The image is too large (max {ImageStorage.MaxFileBytes / (1024 * 1024)} MB).");

        var root = ImageStorage.GetRootFolder(); // clear error if IMAGES_DIR is wrong

        await using var db = await Factory.CreateDbContextAsync();
        if (!await db.TypesChambre.AnyAsync(t => t.Id == typeId))
            throw new InvalidOperationException("This room type no longer exists.");

        // 2. Copy the file, then save the row (remove the copy if the database fails)
        var fileName = $"{Guid.NewGuid():N}{ext}";
        var target = Path.Combine(root, fileName);
        File.Copy(sourceFilePath, target);
        try
        {
            var image = new ImageChambre
            {
                TypeChambreId = typeId,
                Chemin = $"{ImageStorage.RelativeFolder}/{fileName}",
                EstPrincipale = !await db.Images.AnyAsync(i => i.TypeChambreId == typeId)
            };
            db.Images.Add(image);
            await db.SaveChangesAsync();
            return image;
        }
        catch
        {
            TryDeleteFile(target);
            throw;
        }
    }

    public async Task SetPrincipaleAsync(int imageId)
    {
        await using var db = await Factory.CreateDbContextAsync();
        var image = await db.Images.FindAsync(imageId)
                    ?? throw new InvalidOperationException("This image no longer exists.");

        // Few images per type: load them and switch the flag in one SaveChanges (one transaction)
        var all = await db.Images.Where(i => i.TypeChambreId == image.TypeChambreId).ToListAsync();
        foreach (var i in all) i.EstPrincipale = i.Id == imageId;
        await db.SaveChangesAsync();
    }

    public async Task DeleteImageAsync(int imageId)
    {
        await using var db = await Factory.CreateDbContextAsync();
        var image = await db.Images.FindAsync(imageId);
        if (image is null) return;

        db.Images.Remove(image);
        if (image.EstPrincipale)
        {
            var next = await db.Images
                .Where(i => i.TypeChambreId == image.TypeChambreId && i.Id != imageId)
                .OrderBy(i => i.Id).FirstOrDefaultAsync();
            if (next is not null) next.EstPrincipale = true;
        }

        await db.SaveChangesAsync();

        // The database is the source of truth: a file that cannot be deleted is only left on disk
        var path = ImageStorage.TryGetFullPath(image.Chemin);
        if (path is not null) TryDeleteFile(path);
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path)) File.Delete(path);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}