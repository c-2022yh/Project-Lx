using UnityEngine;

namespace ProjectLx.PlayerRuntime
{
public static class PlayerServices
{
    public static T Get<T>(GameObject target)
    {
        if (target == null) return default;
        var season2 = target.GetComponent<PlayerController>();
        if (season2 != null && season2.Modules != null)
            foreach (var module in season2.Modules)
                if (module is T service) return service;
        return target.GetComponent<T>();
    }

    public static T Find<T>()
    {
        foreach (var actor in Object.FindObjectsByType<PlayerActor>(FindObjectsInactive.Exclude))
        {
            T service = Get<T>(actor.gameObject);
            if (IsAlive(service)) return service;
        }
        return default;
    }

    public static bool IsAlive(object service)
    {
        if (service is PlayerModule module) return module.Owner != null;
        if (service is Object component) return component != null;
        return service != null;
    }
}
}

// Global extensions keep call sites usable without adding runtime namespace imports.
public static class PlayerServiceExtensions
{
    public static T GetPlayerService<T>(this GameObject target)
        => ProjectLx.PlayerRuntime.PlayerServices.Get<T>(target);
    public static T GetPlayerService<T>(this Component target)
        => target == null ? default : ProjectLx.PlayerRuntime.PlayerServices.Get<T>(target.gameObject);
    public static T GetPlayerService<T>(this ProjectLx.PlayerRuntime.IPlayerService target)
        => !ProjectLx.PlayerRuntime.PlayerServices.IsAlive(target) ? default : ProjectLx.PlayerRuntime.PlayerServices.Get<T>(target.gameObject);
    public static T GetPlayerServiceInParent<T>(this Component target)
    {
        if (target == null) return default;
        for (Transform current = target.transform; current != null; current = current.parent)
        {
            T service = current.GetPlayerService<T>();
            if (ProjectLx.PlayerRuntime.PlayerServices.IsAlive(service)) return service;
        }
        return default;
    }
    public static T GetPlayerServiceInParent<T>(this GameObject target)
        => target == null ? default : target.transform.GetPlayerServiceInParent<T>();
}
