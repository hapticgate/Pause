using UnityEditor;
using UnityEngine;

// Import settings for the LIMIT BREAK effect sheets (PixelLab VFX, Art/Resources/LimitBreakFx: the purchase's electric burst
// and confetti, the in-run swirl ring). Crisp pixel art grids that LimitBreakFxArt cuts into frames once at runtime
// (Sprite.Create on the cells, no pixel reads): point-filtered, clamped, no mips, not readable, NPOT kept.
public class LimitBreakFxArtImporter : AssetPostprocessor
{
    public const string Folder = "Assets/Art/Resources/LimitBreakFx/";

    void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith(Folder)) return;
        var importer = (TextureImporter)assetImporter;
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = 100f;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.filterMode = FilterMode.Point;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.isReadable = false;
        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteMeshType = SpriteMeshType.FullRect;
        importer.SetTextureSettings(settings);
    }
}
