using UnityEngine;

[CreateAssetMenu(fileName = "Skills/TripleSlash", menuName = "Skills/TripleSlash")]
public class TripleSlashData : SlashSkillData
{
    public TripleSlashData()
    {
        slashRotations = new float[] { 35f, -25f, -60f };
        slashInterval = 0.08f;
    }
}
