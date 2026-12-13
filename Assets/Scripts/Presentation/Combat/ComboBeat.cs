using UnityEngine;

/// <summary>
/// 한 번의 타격이 연타 속 몇 번째 박자인지.
///   Step 1·2… : 베기 묶음(땅 콤보) 안에서 몇 번째 베기인지
///   Accent    : 묶음의 마지막 베기(마무리 한 방) → "탁 · 쾅" 박자
///   Heat      : 끊기지 않고 이어 친 횟수 0~1 (많이 이을수록 이펙트가 조금씩 커진다)
///   SameSwing : 같은 베기에서 이미 박자를 쳤음 (여러 적을 한 번에 맞힘 / 추가타)
///   Rapid     : 스킬처럼 아주 빠르게 여러 번 맞는 타격
/// </summary>
public readonly struct HitBeat
{
    public readonly int Step;
    public readonly int Chain;
    public readonly bool Accent;
    public readonly bool SameSwing;
    public readonly bool Rapid;
    public readonly float Heat;

    public HitBeat(int step, int chain, bool accent, bool sameSwing, bool rapid, float heat)
    {
        Step = step; Chain = chain; Accent = accent; SameSwing = sameSwing; Rapid = rapid; Heat = heat;
    }

    public static HitBeat Single => new HitBeat(1, 1, false, false, false, 0f);
}

/// <summary>
/// 연타 박자를 센다. 플레이어의 베기(AttackEffectCreated)를 듣기만 하고, 플레이어 코드는 고치지 않는다.
///
///   - 베기 하나 = 박자 하나. 같은 베기에서 여러 번 맞아도 박자는 한 번만 센다.
///   - 땅 콤보 첫 베기(묶음의 처음 그림)가 다시 나오면 묶음을 1부터 다시 센다.
///   - 묶음 길이는 지켜본 만큼 배운다(지금 프리팹은 2타). 마지막 베기가 Accent.
///   - 베기와 상관없이 들어오는 타격(스킬·투사체)은 시간 간격으로만 나눈다.
/// 시간은 실제 시간(unscaled)으로 잰다. 히트스탑이 끼어도 박자가 끊기지 않는다.
/// </summary>
public static class ComboBeat
{
    /// <summary>이 시간 안에 다음 베기가 오면 연타가 이어진다.</summary>
    public const float ChainWindow = 0.75f;
    /// <summary>같은 순간(여러 적 동시 타격)으로 볼 간격.</summary>
    public const float SameMoment = 0.03f;
    /// <summary>이보다 빨리 이어 맞으면 빠른 다단히트로 본다.</summary>
    public const float RapidGap = 0.12f;
    /// <summary>이만큼 이어 치면 Heat가 1이 된다.</summary>
    public const int HeatChain = 8;

    private static global::ProjectLx.PlayerRuntime.IPlayerAttack watched;
    private static AttackPattern stringFirst;
    private static int stringStep;
    private static int stringLength = 2;
    private static int chain;
    private static float lastSwingTime = -10f;
    private static float lastHitTime = -10f;
    private static int swingId;
    private static int beatSwingId = -1;
    private static HitBeat swingBeat = HitBeat.Single;

#if UNITY_EDITOR
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        watched = null;
        stringFirst = null;
        stringStep = 0;
        stringLength = 2;
        chain = 0;
        lastSwingTime = lastHitTime = -10f;
        swingId = 0;
        beatSwingId = -1;
        swingBeat = HitBeat.Single;
    }
#endif

    public static bool IsWatching => global::ProjectLx.PlayerRuntime.PlayerServices.IsAlive(watched);

    /// <summary>플레이어 공격 부품을 듣기 시작한다. CombatFeedback이 찾아서 넘겨 준다.</summary>
    public static void Watch(global::ProjectLx.PlayerRuntime.IPlayerAttack attack)
    {
        if (attack == watched) return;
        if (IsWatching) watched.AttackEffectCreated -= OnSwing;
        watched = attack;
        if (IsWatching) watched.AttackEffectCreated += OnSwing;
    }

    public static void Unwatch() => Watch(null);

    private static void OnSwing(AttackPattern pattern, Vector3 pos, Quaternion rot, float dir, AttackAudioContext audio)
    {
        float now = Time.unscaledTime;
        bool continues = now - lastSwingTime <= ChainWindow;
        lastSwingTime = now;
        swingId++;

        chain = continues ? chain + 1 : 1;

        // 땅 콤보 묶음 안에서 몇 번째인지
        if (!continues || stringFirst == null || pattern == stringFirst)
        {
            stringFirst = pattern;
            stringStep = 1;
        }
        else
        {
            stringStep++;
            if (stringStep > stringLength) stringLength = stringStep;
        }
    }

    /// <summary>적을 맞힐 때마다 부른다. 이번 타격의 박자를 돌려준다.</summary>
    public static HitBeat Register()
    {
        float now = Time.unscaledTime;
        float gap = now - lastHitTime;
        lastHitTime = now;

        // 방금 베기에서 나온 타격 (베기 뒤 잠깐 안)
        bool fromSwing = IsWatching && now - lastSwingTime < 0.45f;
        if (fromSwing)
        {
            if (beatSwingId == swingId)
            {
                HitBeat b = swingBeat;
                return new HitBeat(b.Step, b.Chain, b.Accent, true, gap > SameMoment && gap < RapidGap, b.Heat);
            }
            beatSwingId = swingId;
            bool accent = stringLength >= 2 && stringStep >= stringLength;
            swingBeat = new HitBeat(stringStep, chain, accent, false, false, Heat(chain));
            return swingBeat;
        }

        // 스킬·투사체: 시간 간격만 본다
        if (gap <= SameMoment) return new HitBeat(1, chain, false, true, false, Heat(chain));
        chain = gap <= ChainWindow ? chain + 1 : 1;
        return new HitBeat(1, chain, false, false, gap < RapidGap, Heat(chain));
    }

    private static float Heat(int c) => Mathf.Clamp01((c - 1) / (float)(HeatChain - 1));
}
