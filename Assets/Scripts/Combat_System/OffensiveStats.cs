using System;
using System.Collections.Generic;
using UnityEngine;

//공격 관련 스탯 표기
[Serializable] public class OffensiveStats
{
    [Header("Attack")]
    public float physicalAttack = 1f;  //물리 공격력
    public float magicalAttack = 1f;   //마법 공격력

    [NonSerialized] private Dictionary<object, float> attackModifiers;
    public float AttackMultiplier
    {
        get
        {
            float total = 0f;
            if (attackModifiers != null)
                foreach (float value in attackModifiers.Values) total += value;
            return Mathf.Max(0f, 1f + total);
        }
    }
    public float PhysicalAttack => physicalAttack * AttackMultiplier;
    public float MagicalAttack => magicalAttack * AttackMultiplier;

    public void SetAttackModifier(object source, float increase)
    {
        if (source == null) return;
        attackModifiers ??= new Dictionary<object, float>();
        attackModifiers[source] = float.IsNaN(increase) || float.IsInfinity(increase) ? 0f : Mathf.Max(0f, increase);
    }

    public void RemoveAttackModifier(object source)
    {
        if (source != null) attackModifiers?.Remove(source);
    }

    [Header("Penetration")]
    public float physicalPenetration = 0f;  //물리 관통력
    public float magicalPenetration = 0f;   //마법 관통력

    [Header("Critical")]
    [Range(0f, 1f)]
    public float criticalChance = 0.0f;    //크리티컬 확률
    public float criticalMultiplier = 1.5f; //크리티컬 데미지
    
    [Header("Final Damage Modifier")]
    public float damageAmplification = 0f;  //피해 증폭

}