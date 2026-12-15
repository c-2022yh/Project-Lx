using System;
using UnityEngine;

/// <summary>
/// 화자 이름 → 대화창 초상화 목록. 대사(DialogueData.Line)에 초상화가 비어 있으면 대화창이 화자 이름으로 여기서 찾는다.
///   - 대사에 표정 이름(expression)을 적으면 그 표정 그림을, 없거나 비우면 기본 그림을 쓴다.
///   - 대사에 초상화를 직접 붙였으면 그것을 그대로 쓴다 (이 목록은 안 본다).
/// 자리: Resources/Story/SpeakerPortraits.asset
/// 그림 파일 규칙 (Resources/Story/Portraits/): Portrait_{fileKey}_{표정}.png = 반신, Portrait_{fileKey}_{표정}_Round.png = 동그란 것.
///   기본 표정 이름은 Default. 파일을 넣거나 빼면 목록이 저절로 다시 채워진다 (에디터 SpeakerPortraitsRefresher).
/// </summary>
[CreateAssetMenu(menuName = "여울잔/화자 초상화 목록", fileName = "SpeakerPortraits")]
public class SpeakerPortraits : ScriptableObject
{
    public const string ResourcePath = "Story/SpeakerPortraits";
    public const string DefaultFace = "Default";

    [Serializable]
    public class Face
    {
        [Tooltip("표정 이름 (대사의 expression과 같게)")]
        public string name = DefaultFace;
        [Tooltip("반신 초상화")]
        public Sprite bust;
        [Tooltip("동그란 초상화 (반신이 없을 때만 보인다)")]
        public Sprite round;
    }

    [Serializable]
    public class Speaker
    {
        [Tooltip("대사의 화자 이름 (이름표 글자와 같게)")]
        public string name;
        [Tooltip("같은 사람의 다른 이름표 (예: 서린)")]
        public string[] aliases = new string[0];
        [Tooltip("그림 파일 이름에 쓰는 영문 이름: Portrait_{이것}_{표정}.png")]
        public string fileKey;
        [Tooltip("반신 초상화가 설 자리")]
        public DialogueData.BustSide side = DialogueData.BustSide.Left;
        [Tooltip("표정 목록. Default가 기본")]
        public Face[] faces = new Face[0];

        public bool Matches(string speaker)
        {
            if (string.IsNullOrEmpty(speaker)) return false;
            if (speaker == name) return true;
            if (aliases != null) foreach (string a in aliases) if (a == speaker) return true;
            return false;
        }

        public Face FaceOf(string expression)
        {
            Face fallback = null;
            foreach (Face f in faces)
            {
                if (f == null) continue;
                if (!string.IsNullOrEmpty(expression) && f.name == expression) return f;
                if (f.name == DefaultFace) fallback = f;
            }
            return fallback ?? (faces.Length > 0 ? faces[0] : null);
        }
    }

    public Speaker[] speakers = new Speaker[0];

    private static SpeakerPortraits cached;
    private static bool looked;

    public static SpeakerPortraits Instance
    {
        get
        {
            if (!looked) { cached = Resources.Load<SpeakerPortraits>(ResourcePath); looked = true; }
            return cached;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { cached = null; looked = false; }

    /// <summary>화자 · 표정으로 초상화를 찾는다. 못 찾으면 false (bust · round · side는 그대로).</summary>
    public static bool Find(string speaker, string expression, ref Sprite bust, ref Sprite round, ref DialogueData.BustSide side)
    {
        SpeakerPortraits list = Instance;
        if (list == null || list.speakers == null) return false;
        foreach (Speaker s in list.speakers)
        {
            if (s == null || !s.Matches(speaker)) continue;
            Face f = s.FaceOf(expression);
            if (f == null || (f.bust == null && f.round == null)) return false;
            bust = f.bust;
            round = f.round;
            side = s.side;
            return true;
        }
        return false;
    }
}
