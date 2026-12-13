using UnityEngine;

/// <summary>
/// 타격 이펙트를 띄운다. CombatFeedback이 히트스탑을 건 직후 부른다.
/// 하는 일은 작은 부품에 나눠 맡긴다 (상속 없이 붙여서 쓴다).
///   - 이펙트 프리팹: FxPop(커졌다 사라짐) + FxLifetime(스스로 지움) + 파티클
///   - 그 위에 HitFlourish: 번쩍·별빛·베기 선·고리·불꽃·화면 번쩍 (박자에 따라 커짐)
///   - 맞은 적: SpriteFlashOverlay(하얗게 번쩍) + VisualJitter(히트스탑 동안 떨림)을 그때 붙인다
/// 적·플레이어 코드는 건드리지 않는다. 적 그림 위에 겹쳐 그리거나, 그림이 자식 물체일 때만 살짝 흔든다.
/// </summary>
public static class HitFx
{
    private static HitFxSettings settings;
    private static bool loaded;
    private static bool? enabledOverride;

    public static HitFxSettings Settings
    {
        get
        {
            if (!loaded) { settings = Resources.Load<HitFxSettings>("HitFxSettings"); loaded = true; }
            return settings;
        }
    }

    public static bool Enabled => enabledOverride ?? (Settings != null && Settings.enabled);

#if UNITY_EDITOR
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        settings = null;
        loaded = false;
        enabledOverride = null;
    }
#endif

    /// <summary>시연용: 켜고 끄기. 바뀐 상태를 돌려준다.</summary>
    public static bool Toggle()
    {
        enabledOverride = !Enabled;
        return Enabled;
    }

    /// <param name="target">맞은 대상 (적 본체 또는 그 자식)</param>
    /// <param name="direction">공격이 나아가는 방향 (x 부호만 쓴다)</param>
    /// <param name="stopTime">방금 건 히트스탑 길이 (번쩍·떨림을 그만큼 늘린다)</param>
    public static void Play(Component target, Vector2 direction, HitFxKind kind, float stopTime)
        => Play(target, direction, kind, stopTime, HitBeat.Single);

    /// <param name="beat">연타 박자 (ComboBeat). 박자에 따라 HitFlourish가 크기·개수를 바꾼다.</param>
    public static void Play(Component target, Vector2 direction, HitFxKind kind, float stopTime, HitBeat beat)
    {
        HitFxSettings s = Settings;
        if (s == null || !Enabled || target == null) return;

        float side = direction.x >= 0f ? 1f : -1f;
        SpriteRenderer body = MainSprite(target);
        Bounds b = body != null ? body.bounds : new Bounds(target.transform.position, Vector3.one);

        Vector3 point = b.center - new Vector3(side * b.extents.x * s.contactOffset, 0f, 0f);
        point.z = 0f;

        GameObject prefab = s.PrefabFor(kind);
        if (prefab != null)
        {
            var rot = Quaternion.Euler(0f, 0f, Random.Range(-s.angleJitter, s.angleJitter));
            GameObject fx = Object.Instantiate(prefab, point, rot);
            if (side < 0f)
            {
                Vector3 sc = fx.transform.localScale;
                sc.x = -sc.x;
                fx.transform.localScale = sc;
            }
        }

        HitFlourish.Play(point, side, kind, beat);

        if (body == null) return;
        if (s.flashTime > 0f)
            Attach<SpriteFlashOverlay>(body.gameObject).Flash(s.flashTime + stopTime, s.flashColor, s.flashMaterial);
        if (s.jitterAmount > 0f && stopTime > 0f && body.transform != target.transform.root)
            Attach<VisualJitter>(body.gameObject).Shake(stopTime, s.jitterAmount);
    }

    private static SpriteRenderer MainSprite(Component target)
    {
        SpriteRenderer best = null;
        float bestArea = 0f;
        foreach (SpriteRenderer sr in target.transform.root.GetComponentsInChildren<SpriteRenderer>())
        {
            if (!sr.enabled || sr.sprite == null || sr.GetComponent<FxOverlayMarker>() != null) continue;
            float area = sr.bounds.size.x * sr.bounds.size.y;
            if (area > bestArea) { best = sr; bestArea = area; }
        }
        return best;
    }

    private static T Attach<T>(GameObject go) where T : Component
    {
        T c = go.GetComponent<T>();
        return c != null ? c : go.AddComponent<T>();
    }
}
