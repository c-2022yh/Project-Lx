using System;
using System.Collections.Generic;
using ProjectLx.PlayerRuntime;
using UnityEngine;

[CreateAssetMenu(fileName = "RFX_MoonSword", menuName = "Relics/Effects/Class/Moon Sword")]
public sealed class MoonSwordRelicEffect : RelicEffect
{
    public override bool IsClassRelic => true;

    [Header("Class Skills")]
    [SerializeField] private SkillData slotA;
    [SerializeField] private MoonPhaseSwitchSkillData slotS;
    [SerializeField] private SkillData slotD;
    [SerializeField] private SkillData slotF;

    [Header("Hit Particles")]
    [SerializeField] private SkillHitBurst hitBurstPrefab;

    [Header("Second Ground Attack")]
    [SerializeField] private ThunderRelicEffect thunder;
    [SerializeField, Min(0f), Tooltip("연결된 뇌전 유물의 피해 배율을 대체합니다. 1 = 공격력의 100%.")]
    private float fullMoonDamageMultiplier = 0.8f;
    [SerializeField, Tooltip("Vertical offset for Full Moon lightning visuals in world units.")]
    private float fullMoonLightningHeight = 0.5f;
    [SerializeField] private DarkShadowRelicEffect darkShadow;
    [SerializeField] private AttackDamageSpec darkMoonBonusDamage = new()
    {
        damageType = DamageType.Physical,
        damageMultiplier = 0.5f
    };

    [Header("Phase Appearance")]
    [SerializeField] private RelicData fullMoonOrbDesign;
    [SerializeField] private Color fullMoonOrbColor = new(0.68f, 0.85f, 1f);
    [SerializeField] private RelicData darkMoonOrbDesign;
    [SerializeField] private Color darkMoonOrbColor = new(0.65f, 0.47f, 1f);

    public override IRelicRuntime CreateRuntime(PlayerActor player) => new Runtime(player, this);

    internal sealed class Runtime : IRelicRuntime
    {
        private readonly PlayerActor player;
        private readonly MoonSwordRelicEffect settings;
        private readonly ClassRelicRuntime loadout;
        private ThunderRelicEffect.ThunderRelicRuntime lightning;
        private bool darkMoon;

        internal bool IsDarkMoon => darkMoon;
        internal RelicData OrbDesign => darkMoon ? settings.darkMoonOrbDesign : settings.fullMoonOrbDesign;
        internal Color OrbColor => darkMoon ? settings.darkMoonOrbColor : settings.fullMoonOrbColor;

        internal Runtime(PlayerActor player, MoonSwordRelicEffect settings)
        {
            this.player = player;
            this.settings = settings;
            var rules = new List<ClassSkillRule>
            {
                new(1, settings.slotA, null, 0),
                new(2, settings.slotS, null, 0)
            };
            if (settings.slotD != null) rules.Add(new ClassSkillRule(3, settings.slotD, null, 0));
            if (settings.slotF != null) rules.Add(new ClassSkillRule(4, settings.slotF, null, 0));
            loadout = new ClassRelicRuntime(player, rules.ToArray(), null,
                fillOnSelection: true, fillOnRetry: true, allowEmptyDF: true);
        }

        public void Equip()
        {
            if (lightning != null) return;
            if (player == null || player.Energy == null || player.Stats?.Offense == null ||
                settings.thunder == null || settings.darkShadow == null)
                throw new InvalidOperationException("[Moon Sword] Assign the combat effects and a player with energy and offense.");

            if (!PlayerServices.IsAlive(player.GetPlayerService<IPlayerAttack>()))
                throw new InvalidOperationException("[Moon Sword] A player attack service is required.");

            try
            {
                lightning = settings.thunder.CreateThunderRuntime(player, triggerOnCritical: false,
                    visualHeight: settings.fullMoonLightningHeight,
                    damageMultiplierOverride: settings.fullMoonDamageMultiplier);
                lightning.Equip();
                darkMoon = false;
                loadout.Equip();
                player.ClassSkills.SetMoonSword(this);
                RefreshEnergy();
            }
            catch
            {
                Unequip();
                throw;
            }
        }

        public void Unequip()
        {
            if (player != null && ReferenceEquals(player.ClassSkills.MoonSword, this))
            {
                player.ClassSkills.SetMoonSword(null);
                player.Energy?.RemoveMaxEnergyLimit(this);
                player.ClassSkills.NotifyMoonPhaseChanged();
            }
            lightning?.Unequip();
            lightning = null;
            loadout.Unequip();
        }

        internal bool CanSwitch(MoonPhaseSwitchSkillData skill) => skill == settings.slotS;

        internal void SwitchPhase()
        {
            darkMoon = !darkMoon;
            RefreshEnergy();
        }

        private void RefreshEnergy()
        {
            IPlayerEnergy energy = player.Energy;
            energy.ResetEnergy();
            energy.SetMaxEnergyLimit(this, darkMoon ? 30f : 100f);
            player.ClassSkills.NotifyMoonPhaseChanged();
            energy.FillEnergy();
        }

        internal void PlayBasicHitBurst(Vector2 point, Vector2 direction, bool critical)
        {
            if (player != null) PlayHitBurst(new Vector3(point.x, point.y, player.transform.position.z));
        }

        private void PlayHitBurst(Vector3 position)
        {
            if (player == null || !ReferenceEquals(player.ClassSkills.MoonSword, this)) return;
            if (settings.hitBurstPrefab != null)
            {
                UnityEngine.Object.Instantiate(settings.hitBurstPrefab, position, Quaternion.identity);
                return;
            }

            var burst = new GameObject("Moon Sword Hit Burst") { layer = player.gameObject.layer };
            burst.transform.position = position;
            burst.AddComponent<SkillHitBurst>();
        }

        internal Action<IDamageable, DamageInfo> CaptureSecondHit(float direction)
        {
            bool useDarkMoon = darkMoon;
            bool triggered = false;
            return (target, _) =>
            {
                if (triggered || !ReferenceEquals(player.ClassSkills.MoonSword, this)
                    || !player.isActiveAndEnabled || player.Health == null || player.Health.IsDead
                    || target is not Component component || component == null) return;

                EnemyHealth enemy = component.GetComponentInParent<EnemyHealth>();
                if (enemy == null) return;

                triggered = true;
                if (!useDarkMoon)
                {
                    lightning.Trigger(target, PlayHitBurst);
                    return;
                }

                Vector3 hitPosition = enemy.transform.position;
                settings.darkShadow.PlayExecuteEffect(hitPosition, player.transform);
                DamageInfo bonus = DamageInfo.Create(player.Stats.Offense, settings.darkMoonBonusDamage, player.gameObject);
                float previousHp = enemy.CurrentHp;
                target.TakeDamage(bonus, new Vector2(direction, 0f));
                if (enemy != null && enemy.CurrentHp < previousHp) PlayHitBurst(hitPosition);
            };
        }
    }
}
