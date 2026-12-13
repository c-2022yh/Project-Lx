using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Assets/Sprites/Story/Temp/ 임시 그림(나중에 미드저니 그림으로 같은 이름 교체)을 스프라이트로 들여온다.
/// 그림마다 크기(PPU)와 기준점이 정해져 있어서, 같은 이름으로 바꿔 끼우면 맵에 그대로 맞는다.
/// </summary>
public class StoryArtImportRule : AssetPostprocessor
{
    public const string Folder = "Assets/Sprites/Story/Temp/";

    private struct Rule
    {
        public float ppu;
        public SpriteAlignment pivot;
        public bool tiled;
        public Rule(float ppu, SpriteAlignment pivot, bool tiled = false) { this.ppu = ppu; this.pivot = pivot; this.tiled = tiled; }
    }

    // 이름 → (PPU, 기준점, 반복 그림 여부). 없는 이름은 PPU 200 · 아래 가운데.
    private static readonly Dictionary<string, Rule> Rules = new Dictionary<string, Rule>
    {
        { "BG_Cave_Far",      new Rule(50, SpriteAlignment.Center, true) },
        { "BG_Cave_Mid",      new Rule(50, SpriteAlignment.Center, true) },
        { "BG_Forest_Far",    new Rule(50, SpriteAlignment.Center, true) },
        { "BG_Forest_Mid",    new Rule(50, SpriteAlignment.Center, true) },
        { "BG_Mine_Far",      new Rule(50, SpriteAlignment.Center, true) },
        { "BG_Seocheon_Far",  new Rule(50, SpriteAlignment.Center, true) },
        { "BG_Rest_Far",      new Rule(50, SpriteAlignment.Center, true) },
        { "BG_Shrine_Far",    new Rule(50, SpriteAlignment.Center, true) },
        // 맵10 수문 물레터 · 이무기 아레나, 다음 맵들
        { "BG_Waterway_Far",  new Rule(50, SpriteAlignment.Center, true) },
        { "BG_LotusPond_Far", new Rule(50, SpriteAlignment.Center, true) },
        { "BG_Feast_Far",     new Rule(50, SpriteAlignment.Center, true) },
        { "BG_Wedding_Far",   new Rule(50, SpriteAlignment.Center, true) },
        { "BG_Storehouse_Far", new Rule(50, SpriteAlignment.Center, true) },
        { "BG_Ferry_Far",     new Rule(50, SpriteAlignment.Center, true) },
        { "Landmark_Dangsan", new Rule(36, SpriteAlignment.BottomCenter) },
        { "Window_View",      new Rule(40, SpriteAlignment.Center) },
        { "Fox_Mural",        new Rule(160, SpriteAlignment.BottomCenter) },
        { "Geumjul",          new Rule(160, SpriteAlignment.BottomCenter) },
        { "Plank_Tile",       new Rule(128, SpriteAlignment.TopCenter, true) },
        { "Bridge_Plank",     new Rule(128, SpriteAlignment.TopCenter, true) },
        { "Stalactite",       new Rule(128, SpriteAlignment.TopCenter) },
        { "FG_Roots",         new Rule(100, SpriteAlignment.TopCenter) },
        { "FG_Fern",          new Rule(100, SpriteAlignment.BottomCenter) },
        { "FG_Stakes",        new Rule(100, SpriteAlignment.BottomCenter) },
        { "UI_Key_Up",        new Rule(200, SpriteAlignment.Center) },
        { "FX_Glint",         new Rule(100, SpriteAlignment.Center) },
        { "Orb_Dim",          new Rule(200, SpriteAlignment.Center) },
        // 맵3 지붕 덮개: 가로(기와)·가로세로(벽)로 반복해서 깐다
        { "Obj_Feast_RoofTop_A",  new Rule(200, SpriteAlignment.BottomCenter, true) },
        { "Obj_Feast_RoofWall_A", new Rule(200, SpriteAlignment.BottomCenter, true) },
        // 맵3 지붕 위 집: 기단·처마 그림자는 가로로 반복 (창·현판은 한 장)
        { "Obj_Feast_StoneBase_A",  new Rule(200, SpriteAlignment.BottomCenter, true) },
        { "Obj_Feast_EaveShadow_A", new Rule(200, SpriteAlignment.BottomCenter, true) },
    };

    private void OnPreprocessTexture()
    {
        string path = assetPath.Replace('\\', '/');
        if (path.StartsWith(Folder)) Apply((TextureImporter)assetImporter, path);
        else if (path.StartsWith(TerrainSkinBaker.OutDir + "/")) ApplyTerrain((TextureImporter)assetImporter);
        else if (path.StartsWith(HintFolder)) ApplyHint((TextureImporter)assetImporter, path);
        else if (path.StartsWith(ObjectFolder)) ApplyObject((TextureImporter)assetImporter, path);
    }

    /// <summary>미드저니로 뽑아 배경을 뺀 맵 오브젝트 (Obj_구역_물건_A). 크기는 놓을 때 칸 단위 높이로 맞춘다.</summary>
    public const string ObjectFolder = "Assets/Sprites/Story/Objects/";

    // 물레방아처럼 축을 맞춰 겹치는 그림(이름 끝 _Wheel · _Post)은 가운데(축)가 기준점이다
    private static bool CenterPivot(string path)
    {
        string n = System.IO.Path.GetFileNameWithoutExtension(path);
        return n.EndsWith("_Wheel") || n.EndsWith("_Post");
    }

    private static void ApplyObject(TextureImporter ti, string path = null)
    {
        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;
        var settings = new TextureImporterSettings();
        ti.ReadTextureSettings(settings);
        settings.spriteAlignment = (int)(path != null && CenterPivot(path) ? SpriteAlignment.Center : SpriteAlignment.BottomCenter);
        settings.spriteMeshType = SpriteMeshType.Tight;
        settings.spritePixelsPerUnit = 100f;
        ti.SetTextureSettings(settings);
        ti.mipmapEnabled = false;
        ti.alphaIsTransparency = true;
        ti.filterMode = FilterMode.Bilinear;
        ti.maxTextureSize = 2048;
        ti.textureCompression = TextureImporterCompression.CompressedHQ;
    }

    public static Sprite LoadObject(string name) => AssetDatabase.LoadAssetAtPath<Sprite>(ObjectFolder + name + ".png");

    /// <summary>임시 그림 묶음(Yeouljan_Placeholders)의 그림인지: 긴 변이 512px 이하. 미드저니 그림은 이보다 크다.</summary>
    public static bool IsPlaceholder(Sprite s) => s != null && s.texture != null && Mathf.Max(s.texture.width, s.texture.height) <= 512;

    public const string HintFolder = "Assets/Resources/UI/Hint/";

    // 안내 패널 그림: 키 고리는 9칸 잘라 늘림(알약 모양), 장식은 그대로
    private static void ApplyHint(TextureImporter ti, string path)
    {
        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;
        var settings = new TextureImporterSettings();
        ti.ReadTextureSettings(settings);
        settings.spriteAlignment = (int)SpriteAlignment.Center;
        settings.spriteMeshType = SpriteMeshType.FullRect;
        settings.spritePixelsPerUnit = 100f;
        ti.SetTextureSettings(settings);
        ti.spriteBorder = path.EndsWith("UI_KeyRing.png") ? new Vector4(31f, 31f, 31f, 31f) : Vector4.zero;
        ti.mipmapEnabled = false;
        ti.alphaIsTransparency = true;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.filterMode = FilterMode.Bilinear;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
    }

    // 구운 땅 그림: 1칸 = 1유닛, 왼쪽 아래 기준
    private static void ApplyTerrain(TextureImporter ti)
    {
        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;
        var settings = new TextureImporterSettings();
        ti.ReadTextureSettings(settings);
        settings.spriteAlignment = (int)SpriteAlignment.BottomLeft;
        settings.spriteMeshType = SpriteMeshType.FullRect;
        settings.spritePixelsPerUnit = TerrainSkinBaker.PxPerCell;
        ti.SetTextureSettings(settings);
        ti.spritePixelsPerUnit = TerrainSkinBaker.PxPerCell;
        ti.mipmapEnabled = false;
        ti.alphaIsTransparency = true;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.filterMode = FilterMode.Bilinear;
        ti.maxTextureSize = 1024;
        ti.textureCompression = TextureImporterCompression.Compressed;
    }

    /// <summary>규칙대로 설정한다. 바뀐 게 있으면 true.</summary>
    public static bool Apply(TextureImporter ti, string path)
    {
        string name = System.IO.Path.GetFileNameWithoutExtension(path);
        if (!Rules.TryGetValue(name, out Rule r))
            r = name.StartsWith("BG_") ? new Rule(50, SpriteAlignment.Center, true)   // 구역 배경은 이름만 맞으면 같은 규칙
                                       : new Rule(200, SpriteAlignment.BottomCenter);

        var settings = new TextureImporterSettings();
        ti.ReadTextureSettings(settings);
        bool changed = ti.textureType != TextureImporterType.Sprite
                       || settings.spriteMode != (int)SpriteImportMode.Single
                       || !Mathf.Approximately(ti.spritePixelsPerUnit, r.ppu)
                       || settings.spriteAlignment != (int)r.pivot
                       || settings.spriteMeshType != (r.tiled ? SpriteMeshType.FullRect : SpriteMeshType.Tight)
                       || ti.mipmapEnabled
                       || ti.wrapMode != (r.tiled ? TextureWrapMode.Repeat : TextureWrapMode.Clamp);
        if (!changed) return false;

        ti.textureType = TextureImporterType.Sprite;
        settings.spriteMode = (int)SpriteImportMode.Single;
        settings.spriteAlignment = (int)r.pivot;
        settings.spriteMeshType = r.tiled ? SpriteMeshType.FullRect : SpriteMeshType.Tight;
        settings.spritePixelsPerUnit = r.ppu;
        ti.SetTextureSettings(settings);
        ti.spritePixelsPerUnit = r.ppu;
        ti.mipmapEnabled = false;
        ti.alphaIsTransparency = true;
        ti.wrapMode = r.tiled ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
        ti.filterMode = FilterMode.Bilinear;
        ti.maxTextureSize = name.EndsWith("_Near") ? 4096 : 2048;   // 가까운 벽은 1칸 50px로 2048보다 넓다
        ti.textureCompression = TextureImporterCompression.CompressedHQ;
        return true;
    }

    /// <summary>폴더 안 그림을 전부 규칙대로 다시 들여온다 (규칙이 생기기 전에 들어온 그림용).</summary>
    public static void ReimportAll()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Folder.TrimEnd('/') }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (AssetImporter.GetAtPath(path) is TextureImporter ti && Apply(ti, path)) ti.SaveAndReimport();
        }
        if (AssetDatabase.IsValidFolder(ObjectFolder.TrimEnd('/')))
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { ObjectFolder.TrimEnd('/') }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(path) is TextureImporter ti && ti.textureType != TextureImporterType.Sprite)
                {
                    ApplyObject(ti, path);
                    ti.SaveAndReimport();
                }
            }
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { HintFolder.TrimEnd('/') }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (AssetImporter.GetAtPath(path) is TextureImporter ti && ti.textureType != TextureImporterType.Sprite)
            {
                ApplyHint(ti, path);
                ti.SaveAndReimport();
            }
        }
    }

    public static Sprite Load(string name) => AssetDatabase.LoadAssetAtPath<Sprite>(Folder + name + ".png");
}
