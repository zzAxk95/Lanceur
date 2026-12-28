using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Lanceur;

/// <summary>Icône que l'Explorateur affiche pour un fichier, un dossier ou une application.</summary>
public static class ShellIcon
{
    private const int PixelSize = 64;

    /// <summary>Null si Windows ne fournit pas d'icône : l'interface montre alors le symbole du type de résultat.</summary>
    public static ImageSource? Load(string shellPath)
    {
        Guid interfaceId = typeof(Native.IShellItemImageFactory).GUID;
        if (Native.SHCreateItemFromParsingName(shellPath, 0, ref interfaceId, out var factory) != 0) return null;
        if (factory.GetImage(new Native.Size(PixelSize, PixelSize), Native.SIIGBF_ICONONLY, out nint bitmap) != 0) return null;

        try
        {
            var image = Imaging.CreateBitmapSourceFromHBitmap(bitmap, 0, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            image.Freeze(); // Indispensable pour passer du thread de recherche à l'interface.
            return image;
        }
        finally
        {
            Native.DeleteObject(bitmap);
        }
    }
}
