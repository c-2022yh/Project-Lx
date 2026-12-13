using System.Collections.Generic;
using UnityEngine;

namespace ProjectLx.PlayerRuntime
{
    /// <summary>Owns one player's common Skill clip slot. Never modifies controller or profile assets.</summary>
    public sealed class PlayerSkillMotionPlayer
    {
        public static readonly int SpeedParameter = Animator.StringToHash("SkillMotionSpeed");
        private Animator animator;
        private RuntimeAnimatorController originalController;
        private AnimatorOverrideController ownedController;
        private readonly List<KeyValuePair<AnimationClip, AnimationClip>> overrides =
            new List<KeyValuePair<AnimationClip, AnimationClip>>();
        private AnimationClip activeClip;
        private SkillMotionEndMode endMode;
        private int stateHash;
        private float elapsed, playbackSpeed;
        private bool holding;
        public bool IsPlaying => activeClip != null;

        public bool TryPlay(Animator target, AnimationClip placeholder, string stateName,
            SkillMotionProfile profile, out string reason)
        {
            reason = null;
            if (target == null || target.runtimeAnimatorController == null || placeholder == null ||
                profile == null || profile.clip == null || profile.clip.length <= 0f)
            {
                reason = "Assign a motion profile clip and a dedicated Skill placeholder clip.";
                return false;
            }
            if (string.IsNullOrEmpty(stateName) || !target.HasState(0, Animator.StringToHash(stateName)))
            {
                reason = "Common Skill state not found: " + stateName;
                return false;
            }
            bool hasSpeed = false, hasActive = false;
            foreach (AnimatorControllerParameter parameter in target.parameters)
            {
                if (parameter.nameHash == SpeedParameter && parameter.type == AnimatorControllerParameterType.Float)
                    hasSpeed = true;
                if (parameter.nameHash == Animator.StringToHash("IsSkillActive") &&
                    parameter.type == AnimatorControllerParameterType.Bool) hasActive = true;
            }
            if (!hasSpeed || !hasActive)
            {
                reason = "Common Skill requires SkillMotionSpeed (Float) and IsSkillActive (Bool).";
                return false;
            }
            // Do not restore over a controller replaced externally.
            if (ownedController != null && (animator != target || target.runtimeAnimatorController != ownedController))
                Dispose();
            RuntimeAnimatorController current = target.runtimeAnimatorController;
            AnimatorOverrideController upstream = current as AnimatorOverrideController;
            RuntimeAnimatorController root = upstream != null ? upstream.runtimeAnimatorController : current;
            if (root == null)
            {
                reason = "The AnimatorOverrideController has no base controller.";
                return false;
            }
            bool containsSlot = false;
            foreach (AnimationClip clip in root.animationClips)
                if (clip == placeholder) containsSlot = true;
            if (!containsSlot)
            {
                reason = "The placeholder must be the original clip assigned to the common Skill state.";
                return false;
            }
            if (ownedController == null)
            {
                animator = target;
                originalController = current;
                ownedController = new AnimatorOverrideController(root);
                if (upstream != null)
                {
                    upstream.GetOverrides(overrides);
                    ownedController.ApplyOverrides(overrides);
                }
                target.runtimeAnimatorController = ownedController;
            }
            ownedController.GetOverrides(overrides);
            for (int i = 0; i < overrides.Count; i++)
                if (overrides[i].Key == placeholder)
                    overrides[i] = new KeyValuePair<AnimationClip, AnimationClip>(placeholder, profile.clip);
            ownedController.ApplyOverrides(overrides);
            activeClip = profile.clip;
            endMode = profile.endMode;
            playbackSpeed = float.IsNaN(profile.playbackSpeed) || float.IsInfinity(profile.playbackSpeed)
                ? 1f : Mathf.Max(0.01f, profile.playbackSpeed);
            elapsed = 0f;
            holding = false;
            stateHash = Animator.StringToHash(stateName);
            target.SetFloat(SpeedParameter, playbackSpeed);
            target.SetBool(Animator.StringToHash("IsSkillActive"), true);
            target.Play(stateHash, 0, 0f);
            return true;
        }

        public void Tick(float deltaTime)
        {
            if (!IsPlaying || animator == null) return;
            if (animator.runtimeAnimatorController != ownedController)
            {
                Dispose();
                return;
            }
            if (holding) return;
            elapsed += Mathf.Max(0f, deltaTime) * playbackSpeed;
            if (elapsed < activeClip.length) return;
            if (endMode == SkillMotionEndMode.Loop)
            {
                elapsed %= activeClip.length;
                animator.Play(stateHash, 0, elapsed / activeClip.length);
            }
            else
            {
                holding = true;
                animator.SetFloat(SpeedParameter, 0f);
                float lastSample = Mathf.Max(0f, activeClip.length - 1f / Mathf.Max(1f, activeClip.frameRate));
                animator.Play(stateHash, 0, lastSample / activeClip.length);
            }
        }

        public void Stop()
        {
            activeClip = null;
            holding = false;
            if (animator != null && animator.runtimeAnimatorController == ownedController)
                animator.SetFloat(SpeedParameter, 1f);
        }

        public void Dispose()
        {
            Stop();
            if (animator != null && ownedController != null && animator.runtimeAnimatorController == ownedController)
                animator.runtimeAnimatorController = originalController;
            if (ownedController != null) Object.Destroy(ownedController);
            ownedController = null;
            originalController = null;
            animator = null;
            overrides.Clear();
        }
    }
}
