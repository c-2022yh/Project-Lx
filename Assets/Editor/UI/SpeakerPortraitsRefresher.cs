using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 화자 초상화 목록(Resources/Story/SpeakerPortraits.asset)을 그림 파일 이름으로 채운다.
///   Resources/Story/Portraits/ 에 그림을 넣거나 빼면 저절로 다시 채운다. 손으로는 Tools → 여울잔 → 화자 초상화 목록 다시 채우기.
///   파일 규칙: Portrait_{fileKey}_{표정}.png = 반신, Portrait_{fileKey}_{표정}_Round.png = 동그란 것. 기본 표정 = Default.
///   화자 이름 · 다른 이름표 · 설 자리는 목록 에셋에서 고치고, 표정 그림은 파일로만 늘린다 (다시 채울 때 표정 칸은 파일 기준으로 새로 만든다).
/// 목록이 없으면 "나"(서린)와 가람을 넣어 새로 만든다.
/// </summary>
public class SpeakerPortraitsRefresher : AssetPostprocessor
{
    public const string AssetPath = "Assets/Resources/Story/SpeakerPortraits.asset";
    public const string Folder = "Assets/Resources/Story/Portraits/";
    const string RoundSuffix = "_Round";

    static bool queued;

    static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
    {
        bool touches = imported.Concat(deleted).Concat(moved).Concat(movedFrom)
            .Any(p => p.Replace('\\', '/').StartsWith(Folder) && p.EndsWith(".png"));
        if (!touches || queued) return;
        queued = true;
        EditorApplication.delayCall += () => { queued = false; Refill(); };
    }

    [MenuItem("Tools/여울잔/화자 초상화 목록 다시 채우기")]
    public static void RefillMenu() => Debug.Log(Refill());

    public static string Refill()
    {
        var list = AssetDatabase.LoadAssetAtPath<SpeakerPortraits>(AssetPath);
        if (list == null)
        {
            list = ScriptableObject.CreateInstance<SpeakerPortraits>();
            list.speakers = new[]
            {
                new SpeakerPortraits.Speaker { name = "나", aliases = new[] { "서린" }, fileKey = "Na", side = DialogueData.BustSide.Left },
                new SpeakerPortraits.Speaker { name = "가람", aliases = new[] { "검은 검사" }, fileKey = "Garam", side = DialogueData.BustSide.Right },
            };
            AssetDatabase.CreateAsset(list, AssetPath);
        }

        var report = new List<string>();
        foreach (var s in list.speakers)
        {
            if (s == null || string.IsNullOrEmpty(s.fileKey)) continue;
            string prefix = "Portrait_" + s.fileKey + "_";
            var faces = new Dictionary<string, SpeakerPortraits.Face>();
            foreach (string file in Directory.GetFiles(Folder, prefix + "*.png"))
            {
                string path = file.Replace('\\', '/');
                string rest = Path.GetFileNameWithoutExtension(path).Substring(prefix.Length);
                bool round = rest.EndsWith(RoundSuffix);
                string face = round ? rest.Substring(0, rest.Length - RoundSuffix.Length) : rest;
                if (string.IsNullOrEmpty(face)) continue;
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sprite == null) continue;
                if (!faces.TryGetValue(face, out var f)) faces[face] = f = new SpeakerPortraits.Face { name = face };
                if (round) f.round = sprite; else f.bust = sprite;
            }
            // 기본 표정을 맨 앞에 (Default가 없으면 첫 표정이 기본 노릇을 한다)
            s.faces = faces.Values.OrderBy(f => f.name == SpeakerPortraits.DefaultFace ? 0 : 1).ThenBy(f => f.name).ToArray();
            report.Add($"{s.name}: {(s.faces.Length == 0 ? "그림 없음" : string.Join(", ", s.faces.Select(f => f.name)))}");
        }
        EditorUtility.SetDirty(list);
        AssetDatabase.SaveAssetIfDirty(list);
        return "[화자 초상화] " + string.Join(" / ", report);
    }
}
