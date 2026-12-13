using UnityEngine;

//유물 효과가 런타임에서 어떻게 동작할지 정의하는 SO
public abstract class RelicEffect : ScriptableObject
{
    public virtual bool IsClassRelic => false;
    public abstract IRelicRuntime CreateRuntime(global::ProjectLx.PlayerRuntime.PlayerActor p);
}