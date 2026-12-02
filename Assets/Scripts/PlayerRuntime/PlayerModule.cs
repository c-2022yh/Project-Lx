using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectLx.PlayerRuntime
{
/// <summary>Serialized Season 2 logic owned by one of the five player components.</summary>
[Serializable]
public abstract class PlayerModule : IPlayerService
{
    [NonSerialized] private MonoBehaviour owner;
    private readonly List<Routine> routines = new List<Routine>();
    private sealed class Routine { public Coroutine Handle; }

    public GameObject gameObject => owner.gameObject;
    public Transform transform => owner.transform;
    public string name => owner.name;
    public bool enabled { get => owner.enabled; set => owner.enabled = value; }
    public bool isActiveAndEnabled => owner != null && owner.isActiveAndEnabled;
    internal MonoBehaviour Owner => owner;
    protected PlayerPresentation Presentation => owner.GetComponent<PlayerPresentation>();
    internal void Bind(MonoBehaviour host) => owner = host;
    public int GetInstanceID() => owner.GetInstanceID();
    public T GetComponent<T>() => owner.GetPlayerService<T>();
    protected T GetComponentInChildren<T>() => owner.GetComponentInChildren<T>();
    protected T[] GetComponentsInChildren<T>() => owner.GetComponentsInChildren<T>();

    public Coroutine StartCoroutine(IEnumerator routine)
    {
        var entry = new Routine();
        routines.Add(entry);
        entry.Handle = owner.StartCoroutine(Run(routine, entry));
        return entry.Handle;
    }

    private IEnumerator Run(IEnumerator routine, Routine entry)
    {
        try { while (routine.MoveNext()) yield return routine.Current; }
        finally { (routine as IDisposable)?.Dispose(); routines.Remove(entry); }
    }

    public void StopCoroutine(Coroutine routine)
    {
        if (routine == null) return;
        owner.StopCoroutine(routine);
        routines.RemoveAll(entry => entry.Handle == routine);
    }

    public void StopAllCoroutines()
    {
        foreach (var entry in routines.ToArray())
            if (entry.Handle != null) owner.StopCoroutine(entry.Handle);
        routines.Clear();
    }

    protected static T Instantiate<T>(T original, Vector3 position, Quaternion rotation) where T : UnityEngine.Object
        => UnityEngine.Object.Instantiate(original, position, rotation);
    protected static void Destroy(UnityEngine.Object target) => UnityEngine.Object.Destroy(target);
    protected static void Destroy(UnityEngine.Object target, float delay) => UnityEngine.Object.Destroy(target, delay);
    protected static void DontDestroyOnLoad(UnityEngine.Object target) => UnityEngine.Object.DontDestroyOnLoad(target);
    protected static T[] FindObjectsByType<T>(FindObjectsInactive inactive) where T : UnityEngine.Object
        => UnityEngine.Object.FindObjectsByType<T>(inactive);

    internal virtual void ModuleAwake() { }
    internal virtual void ModuleOnEnable() { }
    internal virtual void ModuleStart() { }
    internal virtual void ModuleUpdate() { }
    internal virtual void ModuleFixedUpdate() { }
    internal virtual void ModuleLateUpdate() { }
    internal virtual void ModuleOnDisable() { }
    internal virtual void ModuleOnDestroy() { }
}
}
