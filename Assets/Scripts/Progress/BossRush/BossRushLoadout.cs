using System;
using System.Collections.Generic;
using ProjectLx.PlayerRuntime;
using UnityEngine;

/// <summary>Uses effect definitions without entering the campaign relic inventory.</summary>
public sealed class BossRushLoadout : MonoBehaviour
{
    private readonly List<IRelicRuntime> active = new();
    private PlayerActor player;
    private bool applying;

    internal bool Apply(RelicData relic, PlayerActor owner)
    {
        if (applying || relic == null || owner == null) return false;
        PlayerRelicManager manager = owner.GetComponent<PlayerRelicManager>();
        if (manager != null)
        {
            if (manager.IsRelicEquipped(relic)) return true;
            if (manager.HasRelic(relic)) return manager.EquipRelic(relic);
            return relic.IsClassRelic
                ? manager.AcquireAndEquipClassRelic(relic)
                : manager.AcquireAndEquipSupportRelic(relic);
        }
        applying = true;
        player = owner;
        List<IRelicRuntime> pending = new();
        List<IRelicRuntime> started = new();
        try
        {
            foreach (RelicEffect effect in relic.Effects)
            {
                if (effect == null) continue;
                IRelicRuntime runtime = effect.CreateRuntime(owner);
                if (runtime != null) pending.Add(runtime);
            }
            if (pending.Count == 0) return false;
            if (owner.Skill != null) owner.Skill.BeginEquipmentChange();
            try
            {
                foreach (IRelicRuntime runtime in pending)
                {
                    started.Add(runtime);
                    runtime.Equip();
                }
                active.AddRange(pending);
                return true;
            }
            catch (Exception error)
            {
                Debug.LogException(error, this);
                Release(started);
                return false;
            }
            finally { if (owner.Skill != null) owner.Skill.EndEquipmentChange(); }
        }
        catch (Exception error)
        {
            Debug.LogException(error, this);
            return false;
        }
        finally { applying = false; }
    }

    private void Release(List<IRelicRuntime> runtimes)
    {
        for (int i = runtimes.Count - 1; i >= 0; i--)
        {
            try { runtimes[i].Unequip(); }
            catch (Exception error) { Debug.LogException(error, this); }
            finally { if (player != null && player.Skill != null) player.Skill.RevokeSource(runtimes[i]); }
        }
    }

    private void OnDestroy()
    {
        Release(active);
        active.Clear();
    }
}
