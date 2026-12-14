using ProjectLx.PlayerRuntime;
using UnityEngine;
using UnityEngine.Serialization;
using System.Collections;

/// <summary>All-energy use rule layered over the shared slash motion.</summary>
[CreateAssetMenu(fileName = "FinishingSlash", menuName = "Skills/Finishing Slash")]
public sealed class FinishingSlashSkillData : SlashSkillData
{
    [Header("Energy Use Rule")]
    [Min(0f)] public float minimumEnergy = 1f;
    [Tooltip("Enable if this skill should require a full energy gauge.")]
    public bool requireFullEnergy;

    [Header("Q Sword Charge")]
    [FormerlySerializedAs("enableCinematicEffects")]
    [SerializeField] private bool enableSwordCharge = true;
    [SerializeField, Tooltip("Sword charge offset from the player's sprite center in world units. X mirrors with facing.")]
    private Vector2 swordChargeOffset = new(0.54f, 0.45f);
    [SerializeField] private SwordChargeStyle swordChargeStyle = new();
    [SerializeField, Tooltip("Hide the original slash visuals to preview the sword charge with the hitbox intact.")]
    private bool hideOriginalSlashEffects;

    [Header("Q Ground Burst")]
    [SerializeField, Tooltip("The clip starts with the ground burst. Play from frame zero when the hitbox spawns.")]
    private bool burstSequenceStartsOnImpact = true;
    [SerializeField, Range(0.25f, 3f)] private float burstPlaybackSpeed = 1f;
    [SerializeField, Min(0.01f)] private float burstFadeDuration = 0.22f;
    [SerializeField] private bool drawBurstSparksInFront = true;
    [SerializeField, Range(2, 32), Tooltip("Sorting offset above the burst sprite on the same layer. The sprite outline uses +1.")]
    private int burstSparkSortingOffset = 2;

    [System.Serializable]
    internal sealed class SwordChargeStyle
    {
        [Range(-90f, 90f)] public float bladeAngle = 42f;
        [Range(1, 8)] public int strokeCount = 3;
        [Min(0.05f)] public float gatherRadius = 1.25f;
        public Vector2 strokeSize = new(1.05f, 0.23f);
        [ColorUsage(true, true)] public Color gatherColor = new(0.80f, 0.035f, 0.09f);
        [Tooltip("Time reserved for the flash along the blade before the descending trace.")]
        [Min(0.01f)] public float flashDuration = 0.08f;
        public Vector2 flashSize = new(1.5f, 0.20f);
        [ColorUsage(true, true)] public Color flashColor = new(1f, 0.14f, 0.22f);
        [Header("Falling Blade Trace")]
        public bool enableFallingTrace = true;
        [Min(0.01f)] public float traceDuration = 0.12f;
        [Min(0.05f)] public float traceLength = 1.10f;
        [Min(0.01f)] public float traceWidth = 0.24f;
        [Min(0f)] public float traceCurve = 0.30f;
        [ColorUsage(true, true)] public Color traceColor = new(1.25f, 0.07f, 0.18f);
        [Tooltip("Adjust the trace endpoint relative to the release fan origin or the ground fallback. X mirrors with facing.")]
        public Vector2 traceImpactOffset;
    }

    internal bool BurstSequenceStartsOnImpact => burstSequenceStartsOnImpact;
    internal float BurstPlaybackSpeed => Mathf.Max(0.01f, burstPlaybackSpeed);
    internal float BurstFadeDuration => Mathf.Max(0.01f, burstFadeDuration);
    internal bool DrawBurstSparksInFront => drawBurstSparksInFront;
    internal int BurstSparkSortingOffset => Mathf.Max(2, burstSparkSortingOffset);
    protected override bool ShowOriginalSlashEffects => !hideOriginalSlashEffects;
    protected override bool ShowStarlightPreparation => ShowOriginalSlashEffects && !enableSwordCharge;

    public override float GetEnergyCost(PlayerActor p) => p != null && p.Energy != null
        ? Mathf.Max(0f, p.Energy.CurrentEnergy) : 0f;

    public override string GetEnergyCostLabel() => "전량";

    public override bool CanUse(PlayerActor p)
    {
        return p != null && p.Energy != null && p.Energy.HasOrb
            && p.Energy.CurrentEnergy > 0f && p.Energy.CurrentEnergy >= minimumEnergy
            && (!requireFullEnergy || p.Energy.IsFull) && base.CanUse(p);
    }

    protected override IEnumerator WaitForWindup(PlayerActor p)
    {
        FinishingSlashVisual preparation = null;
        GameObject swordCharge = null;
        if (p != null && slashEffectPrefab != null && slashRotations != null && slashRotations.Length > 0)
        {
            FinishingSlashVisual template = slashEffectPrefab.GetComponentInChildren<FinishingSlashVisual>();
            if (ShowOriginalSlashEffects && !burstSequenceStartsOnImpact && template != null)
                preparation = template.CreatePreparation(p, this);
            if (enableSwordCharge && swordChargeStyle != null && windupTime > 0f)
                swordCharge = FinishingSlashVisual.CreateSwordCharge(p, this, template, swordChargeOffset, swordChargeStyle);
        }

        try
        {
            yield return base.WaitForWindup(p);
        }
        finally
        {
            if (preparation != null) preparation.EndPreparation();
            FinishingSlashVisual.EndSwordCharge(swordCharge);
        }
    }

    public override void OnCastCancelled(PlayerActor p)
    {
        base.OnCastCancelled(p);
        if (p == null) return;
        FinishingSlashVisual.CancelSwordCharge(p);

        foreach (FinishingSlashVisual visual in p.GetComponentsInChildren<FinishingSlashVisual>(true))
            if (visual.PreparingSkill == this) visual.EndPreparation();
    }
}
