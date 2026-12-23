using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Installed anchors belong to a player, never to a shared skill asset.</summary>
[DisallowMultipleComponent]
public sealed class ShadowSwapRuntime : MonoBehaviour
{
    private sealed class Anchor
    {
        public GameObject shadow;
        public float readyAt;
    }

    private readonly Dictionary<ShadowSwapSkillData, Anchor> anchors = new();
    private global::ProjectLx.PlayerRuntime.IPlayerHealth health;
    private global::ProjectLx.PlayerRuntime.IPlayerSkill skills;
    private readonly List<ShadowSwapSkillData> removedSkills = new();

    private void OnEnable()
    {
        SceneManager.sceneLoaded += HandleSceneLoaded;
        health = this.GetPlayerService<global::ProjectLx.PlayerRuntime.IPlayerHealth>();
        if (global::ProjectLx.PlayerRuntime.PlayerServices.IsAlive(health)) health.OnDied += ClearAnchors;
        skills = this.GetPlayerService<global::ProjectLx.PlayerRuntime.IPlayerSkill>();
        if (global::ProjectLx.PlayerRuntime.PlayerServices.IsAlive(skills)) skills.OnSkillsChanged += ClearUnequippedAnchors;
    }

    public GameObject GetShadow(ShadowSwapSkillData skill)
    {
        return anchors.TryGetValue(skill, out var anchor) ? anchor.shadow : null;
    }

    public float GetRecastRemaining(ShadowSwapSkillData skill)
    {
        return anchors.TryGetValue(skill, out var anchor) && anchor.shadow != null
            ? Mathf.Max(0f, anchor.readyAt - Time.time) : 0f;
    }

    public void Install(ShadowSwapSkillData skill, GameObject shadow, float delay)
    {
        anchors[skill] = new Anchor { shadow = shadow, readyAt = Time.time + Mathf.Max(0f, delay) };
    }

    public GameObject TakeShadow(ShadowSwapSkillData skill)
    {
        GameObject shadow = GetShadow(skill);
        anchors.Remove(skill);
        return shadow;
    }

    private void ClearUnequippedAnchors()
    {
        if (!global::ProjectLx.PlayerRuntime.PlayerServices.IsAlive(skills)) return;

        removedSkills.Clear();
        foreach (var entry in anchors)
        {
            if (!skills.IsSkillEquipped(entry.Key)) removedSkills.Add(entry.Key);
        }

        foreach (var skill in removedSkills)
        {
            GameObject shadow = TakeShadow(skill);
            if (shadow != null) Destroy(shadow);
        }
        removedSkills.Clear();
    }

    internal static void CancelPlacementFor(global::ProjectLx.PlayerRuntime.PlayerActor player)
    {
        if (player != null && player.TryGetComponent<ShadowSwapRuntime>(out var runtime))
            runtime.CancelPlacement();
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Single)
            CancelPlacement();
    }

    private void CancelPlacement()
    {
        if (anchors.Count == 0) return;

        // Teleport removes its anchor, so its full cooldown is never reset here.
        var placedSkills = new List<ShadowSwapSkillData>(anchors.Keys);
        ClearAnchors();
        if (!global::ProjectLx.PlayerRuntime.PlayerServices.IsAlive(skills)) return;
        foreach (var skill in placedSkills)
        {
            int slot = skills.GetEquippedSlot(skill);
            if (slot >= 0) skills.ResetCooldown(slot);
        }
    }

    private void ClearAnchors()
    {
        foreach (var anchor in anchors.Values)
            if (anchor.shadow != null) Destroy(anchor.shadow);
        anchors.Clear();
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        if (global::ProjectLx.PlayerRuntime.PlayerServices.IsAlive(health)) health.OnDied -= ClearAnchors;
        if (global::ProjectLx.PlayerRuntime.PlayerServices.IsAlive(skills)) skills.OnSkillsChanged -= ClearUnequippedAnchors;
        ClearAnchors();
    }
}
