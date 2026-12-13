using UnityEngine;

public enum SkillMotionEndMode
{
    HoldLastFrame,
    Loop
}

[CreateAssetMenu(fileName = "SkillMotion", menuName = "Skills/Presentation/Motion Profile")]
public sealed class SkillMotionProfile : ScriptableObject
{
    public AnimationClip clip;
    [Min(0.01f)] public float playbackSpeed = 1f;
    [Tooltip("Presentation only. The skill runtime still determines when the cast ends.")]
    public SkillMotionEndMode endMode = SkillMotionEndMode.HoldLastFrame;
}
