using UnityEngine;

/// <summary>
/// 타격감 연출(히트스탑 + 카메라 흔들림 + 줌 펀치 + 이펙트)을 한 곳에서 정한다.
///
/// 연타 박자(ComboBeat): 땅 콤보의 앞 베기는 "탁"(짧게, 위아래로 번갈아 튐),
/// 마지막 베기는 "쾅"(길게 멈췄다 천천히 풀림 + 화면 당김 + 큰 이펙트).
/// 여러 적을 동시에 맞히거나 다단히트는 아주 짧게 "따닥". 오래 이을수록 조금씩 세진다.
///
/// - 플레이어 공격이 적에게 맞음: AttackEffectHitbox가 OnPlayerHit을 부른다.
/// - 플레이어가 맞음: PlayerHealth.OnDamaged를 스스로 구독한다.
/// - 보스(BossMarker)는 더 세게.
///
/// 수치는 CombatFeedbackTuning에 있다 (Resources에 에셋을 두면 플레이 중에 손볼 수 있다).
/// </summary>
public class CombatFeedback : MonoBehaviour
{
    // ── 적을 때릴 때 ─────────────────────────
    private static float HitStopNormal => Tuning.hitStopNormal;
    private static float HitStopCritical => Tuning.hitStopCritical;
    private static float HitStopKill => Tuning.hitStopKill;
    private static float ShakeNormal => Tuning.shakeNormal;
    private static float ShakeCritical => Tuning.shakeCritical;
    private static float ShakeKill => Tuning.shakeKill;
    private static float KickNormal => Tuning.kickNormal;

    // ── 보스를 때릴 때 (위 값 대신) ───────────
    private static float HitStopBoss => Tuning.hitStopBoss;
    private static float HitStopBossCritical => Tuning.hitStopBossCritical;
    private static float ShakeBoss => Tuning.shakeBoss;
    private static float ShakeBossCritical => Tuning.shakeBossCritical;
    private static float KickBoss => Tuning.kickBoss;

    // ── 플레이어가 맞을 때 ───────────────────
    private static float HitStopHurt => Tuning.hitStopHurt;
    private static float ShakeHurt => Tuning.shakeHurt;

    private static CombatFeedback instance;
    private static CombatFeedbackTuning tuning;

    private static CombatFeedbackTuning Tuning => tuning != null ? tuning : (tuning = CombatFeedbackTuning.Load());

    private global::ProjectLx.PlayerRuntime.IPlayerHealth watchedHealth;
    private float nextSearchTime;
    private float nextAttackSearchTime;
    private string toggleMessage;
    private float toggleMessageUntil;

#if UNITY_EDITOR
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
        tuning = null;
    }
#endif

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (instance != null) return;
        GameObject go = new GameObject("[CombatFeedback]");
        instance = go.AddComponent<CombatFeedback>();
        DontDestroyOnLoad(go);
    }

    /// <summary>플레이어 공격이 대상에게 들어간 직후 부른다.</summary>
    public static void OnPlayerHit(IDamageable target, float attackDirection, bool isCritical)
        => OnPlayerHitObject(target as Component, attackDirection, isCritical);

    /// <summary>IDamageable로 받지 않는 곳(스킬 등)에서 쓴다.</summary>
    public static void OnPlayerHitObject(Component c, float attackDirection, bool isCritical)
    {
        if (c == null) return;

        EnemyHealth enemy = c.GetComponentInParent<EnemyHealth>();
        if (enemy == null) return;   // 적이 아닌 대상(상자 등)은 연출 없음

        if (enemy.SuppressHitReaction && !enemy.IsDead) return;
        bool isBoss = c.GetComponentInParent<BossMarker>() != null;
        bool killed = enemy.IsDead;
        float side = attackDirection >= 0f ? 1f : -1f;
        Vector2 dir = new Vector2(side, 0f);
        CombatFeedbackTuning t = Tuning;
        HitBeat beat = ComboBeat.Register();

        HitFxKind kind = isBoss ? (isCritical || killed ? HitFxKind.Critical : HitFxKind.Boss)
                       : killed ? HitFxKind.Kill
                       : isCritical ? HitFxKind.Critical
                       : HitFxKind.Normal;

        // 같은 베기에서 또 맞은 적(여러 마리 동시) / 추가타·다단히트: 아주 짧게 "따닥"
        if (!killed && (beat.SameSwing || beat.Rapid))
        {
            float micro = beat.SameSwing && !beat.Rapid ? 0f : t.hitStopMicro;
            if (micro > 0f) HitStop.Beat(micro);
            CameraShake.Shake(ShakeNormal * 0.5f);
            if (!beat.SameSwing) CameraShake.Kick(dir, KickNormal * 0.5f);
            HitFx.Play(c, dir, kind, micro, beat);
            return;
        }

        float stop, ramp = 0f, shake, kick, zoom = 0f;
        Vector2 lift = Vector2.zero;
        if (isBoss)
        {
            // 보스 처치 연출(슬로모션 등)은 BossRoom이 따로 한다.
            bool heavy = isCritical || killed || beat.Accent;
            stop = heavy ? HitStopBossCritical : HitStopBoss;
            shake = heavy ? ShakeBossCritical : ShakeBoss;
            kick = KickBoss;
            if (heavy) { ramp = t.accentRampUp; zoom = t.zoomPunchBoss; lift = Vector2.down * t.kickBeatLift * 1.5f; }
        }
        else if (killed)
        {
            stop = Mathf.Max(HitStopKill, t.hitStopAccent);
            ramp = t.killRampUp;
            shake = ShakeKill;
            kick = t.kickAccent;
            zoom = t.zoomPunchKill;
            lift = Vector2.down * t.kickBeatLift * 2f;
        }
        else if (beat.Accent)
        {
            // 콤보 마무리 "쾅": 길게 멈췄다 살짝 느리게 풀리고, 화면이 훅 당겨지며 아래로 찍힌다
            stop = t.hitStopAccent * (isCritical ? 1.2f : 1f);
            ramp = t.accentRampUp;
            shake = Mathf.Max(t.shakeAccent, isCritical ? ShakeCritical : 0f);
            kick = t.kickAccent;
            zoom = t.zoomPunchAccent;
            lift = Vector2.down * t.kickBeatLift * 1.5f;
        }
        else
        {
            // "탁": 짧고 또렷하게, 위·아래로 번갈아 튀어 박자가 느껴지게
            stop = isCritical ? HitStopCritical : HitStopNormal;
            shake = isCritical ? ShakeCritical : ShakeNormal;
            kick = KickNormal * (isCritical ? 1.3f : 1f);
            if (isCritical) zoom = t.zoomPunchAccent * 0.6f;
            lift = (beat.Chain % 2 == 0 ? Vector2.up : Vector2.down) * t.kickBeatLift;
        }

        stop *= 1f + beat.Heat * t.heatStopBonus;   // 오래 이을수록 조금 더 묵직하게

        HitStop.Beat(stop, ramp);
        CameraShake.Shake(shake);
        CameraShake.Kick(dir, kick);
        if (lift != Vector2.zero) CameraShake.Kick(lift, lift.magnitude);
        if (zoom > 0f) CameraPunch.Zoom(zoom);
        HitFx.Play(c, dir, kind, stop, beat);
    }

    private void Update()
    {
        // 시연용: F8로 새 타격 이펙트를 켜고 끈다 (예전 느낌과 비교)
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null && kb.f8Key.wasPressedThisFrame)
        {
            bool on = HitFx.Toggle();
            toggleMessage = "타격 이펙트 시안: " + (on ? "켜짐" : "꺼짐") + "  (F8)";
            toggleMessageUntil = Time.unscaledTime + 1.5f;
        }

        // 연타 박자: 플레이어 공격 부품의 베기를 듣는다 (플레이어 코드는 그대로)
        if (!ComboBeat.IsWatching && Time.unscaledTime >= nextAttackSearchTime)
        {
            nextAttackSearchTime = Time.unscaledTime + 0.5f;
            var attack = global::ProjectLx.PlayerRuntime.PlayerServices.Find<global::ProjectLx.PlayerRuntime.IPlayerAttack>();
            if (global::ProjectLx.PlayerRuntime.PlayerServices.IsAlive(attack)) ComboBeat.Watch(attack);
        }

        // 플레이어는 DontDestroyOnLoad라 한 번 찾으면 계속 쓴다. 없을 때만 가끔 다시 찾는다.
        if (global::ProjectLx.PlayerRuntime.PlayerServices.IsAlive(watchedHealth) || Time.unscaledTime < nextSearchTime) return;
        nextSearchTime = Time.unscaledTime + 0.5f;

        global::ProjectLx.PlayerRuntime.IPlayerHealth health = global::ProjectLx.PlayerRuntime.PlayerServices.Find<global::ProjectLx.PlayerRuntime.IPlayerHealth>();
        if (!global::ProjectLx.PlayerRuntime.PlayerServices.IsAlive(health)) return;

        watchedHealth = health;
        watchedHealth.OnDamaged += HandlePlayerDamaged;
    }

    private void OnDestroy()
    {
        if (global::ProjectLx.PlayerRuntime.PlayerServices.IsAlive(watchedHealth)) watchedHealth.OnDamaged -= HandlePlayerDamaged;
        if (instance == this) { instance = null; ComboBeat.Unwatch(); }
    }

    private void HandlePlayerDamaged(float amount)
    {
        if (amount <= 0f) return;
        HitStop.Freeze(HitStopHurt, Tuning.hurtRampUp);
        CameraShake.Shake(ShakeHurt);
    }

    private void OnGUI()
    {
        if (Time.unscaledTime > toggleMessageUntil || string.IsNullOrEmpty(toggleMessage)) return;
        var style = new GUIStyle(GUI.skin.label) { fontSize = 22 };
        style.normal.textColor = Color.white;
        GUI.Label(new Rect(24f, 24f, 600f, 40f), toggleMessage, style);
    }
}
