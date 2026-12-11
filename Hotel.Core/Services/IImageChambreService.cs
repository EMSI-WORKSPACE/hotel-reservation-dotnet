using Hotel.Core.Models;

namespace Hotel.Core.Services;

// Images belong to a TypeChambre (ImageChambre.TypeChambreId). Exactly one EstPrincipale per type
// as soon as the type has at least one image.
public interface IImageChambreService : IService<ImageChambre>
{
    // Main image first, then oldest first.
    Task<List<ImageChambre>> GetByTypeAsync(int typeId);

    // Copies the file into IMAGES_DIR as <guid>.ext and stores Chemin = "uploads/rooms/<guid>.ext".
    // The first image of a type becomes the main one.
    // Throws ArgumentException (bad file) or InvalidOperationException (IMAGES_DIR not configured).
    Task<ImageChambre> AddImageAsync(int typeId, string sourceFilePath);

    Task SetPrincipaleAsync(int imageId);

    // Deletes the row and the file. If it was the main image, another image becomes the main one.
    Task DeleteImageAsync(int imageId);
}
