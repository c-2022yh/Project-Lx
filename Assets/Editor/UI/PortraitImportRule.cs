using UnityEditor;
using UnityEngine;

/// <summary>
/// Resources/Story/Portraits/ 에 넣는 대화창 초상화를 알맞게 들여온다.
/// 스프라이트, 아래 가운데 기준점, 밉맵 끔, 고화질 압축, 최대 2048.
/// 그림만 넣으면 따로 설정할 것 없이 대화 데이터의 "반신 초상화" 칸에 바로 쓸 수 있다.
/// </summary>
public class PortraitImportRule : AssetPostprocessor
{
    private const string Folder = "Assets/Resources/Story/Portraits/";

    private void OnPreprocessTexture()
    {
        if (!assetPath.Replace('\\', '/').StartsWith(Folder)) return;

        var imp = (TextureImporter)assetImporter;
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        imp.alphaIsTransparency = true;
        imp.mipmapEnabled = false;
        imp.wrapMode = TextureWrapMode.Clamp;
        imp.filterMode = FilterMode.Bilinear;
        imp.maxTextureSize = 2048;
        imp.textureCompression = TextureImporterCompression.CompressedHQ;

        var settings = new TextureImporterSettings();
        imp.ReadTextureSettings(settings);
        settings.spriteAlignment = (int)SpriteAlignment.BottomCenter;
        settings.spriteMeshType = SpriteMeshType.FullRect;
        imp.SetTextureSettings(settings);
    }
}
