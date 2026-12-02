#pragma warning disable CS0108 // Concrete API intentionally hides the shared compatibility view.
using UnityEngine;

//플레이어 생성, 유지 스크립트
[System.Serializable]
public partial class PlayerPersistence : global::ProjectLx.PlayerRuntime.PlayerModule, global::ProjectLx.PlayerRuntime.IPlayerPersistence
{
    private static PlayerPersistence instance;

    internal override void ModuleAwake()
    {
        // 이미 유지 중인 플레이어가 있다면
        // 새로 생긴 플레이어는 제거
        if (instance != null && instance.Owner != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;

        DontDestroyOnLoad(gameObject);
    }
    internal override void ModuleOnDestroy()
    {
        if (instance == this) instance = null;
    }

}
#pragma warning restore CS0108
