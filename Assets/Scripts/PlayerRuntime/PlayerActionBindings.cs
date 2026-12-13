using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectLx.PlayerRuntime
{
/// <summary>Reads/rebinds the live PlayerInput asset. Overrides belong to the user, not a class.</summary>
[DisallowMultipleComponent]
public sealed class PlayerActionBindings : MonoBehaviour
{
    private const string PreferenceKey = "ProjectLx.ActionBindings.v1";
    private PlayerInput input;
    private InputActionAsset loadedAsset;
    private string controlScheme;
    public event Action OnChanged;

    public static PlayerActionBindings Ensure(GameObject owner)
    {
        PlayerActionBindings bindings = owner.GetComponent<PlayerActionBindings>();
        if (bindings == null) bindings = owner.AddComponent<PlayerActionBindings>();
        bindings.RefreshAsset();
        return bindings;
    }

    private void OnEnable() => InputSystem.onActionChange += HandleActionChange;
    private void OnDisable() => InputSystem.onActionChange -= HandleActionChange;
    private void Start() => RefreshAsset();

    private void LateUpdate()
    {
        RefreshAsset();
        string currentScheme = input != null ? input.currentControlScheme : null;
        if (currentScheme == controlScheme) return;
        controlScheme = currentScheme;
        OnChanged?.Invoke();
    }

    private void RefreshAsset()
    {
        if (input == null) input = GetComponent<PlayerInput>();
        InputActionAsset asset = input != null ? input.actions : null;
        if (asset == loadedAsset) return;
        loadedAsset = asset;
        if (loadedAsset != null)
        {
            string json = PlayerPrefs.GetString(PreferenceKey, string.Empty);
            if (!string.IsNullOrEmpty(json))
            {
                try { loadedAsset.LoadBindingOverridesFromJson(json); }
                catch (Exception error) { Debug.LogWarning($"[ActionBindings] Could not load saved keys: {error.Message}", this); }
            }
        }
        OnChanged?.Invoke();
    }

    private void HandleActionChange(object changed, InputActionChange change)
    {
        if (change != InputActionChange.BoundControlsChanged || loadedAsset == null) return;
        InputActionAsset asset = changed as InputActionAsset;
        if (changed is InputActionMap map) asset = map.asset;
        else if (changed is InputAction action) asset = action.actionMap?.asset;
        if (asset == loadedAsset) OnChanged?.Invoke();
    }

    public string GetKeyLabel(PlayerActionId id)
    {
        InputAction action = PlayerActions.FindInputAction(loadedAsset, id);
        if (action == null) return "—";
        int index = FindBinding(action, false);
        if (index < 0 || string.IsNullOrEmpty(action.bindings[index].effectivePath)) return "—";
        return action.GetBindingDisplayString(index, InputBinding.DisplayStringOptions.DontIncludeInteractions)
            .ToUpperInvariant();
    }

    private int FindBinding(InputAction action, bool keyboardOnly)
    {
        int fallback = -1;
        string group = input != null ? input.currentControlScheme : null;
        for (int i = 0; i < action.bindings.Count; i++)
        {
            InputBinding binding = action.bindings[i];
            if (binding.isComposite || binding.isPartOfComposite) continue;
            string path = binding.effectivePath;
            if (string.IsNullOrEmpty(path)) continue;
            bool keyboard = path.StartsWith("<Keyboard>/", StringComparison.OrdinalIgnoreCase);
            if (keyboardOnly)
            {
                if (keyboard) return i;
                continue;
            }
            if (!string.IsNullOrEmpty(group) && !string.IsNullOrEmpty(binding.groups)
                && Array.IndexOf(binding.groups.Split(';'), group) >= 0) return i;
            if (fallback < 0 || keyboard) fallback = i;
        }
        return fallback;
    }

    /// <summary>Settings UI can call this for any gameplay action. Conflicts are rejected.</summary>
    public bool TryRebind(PlayerActionId id, string keyboardPath, out string reason)
    {
        RefreshAsset();
        reason = null;
        InputAction action = PlayerActions.FindInputAction(loadedAsset, id);
        if (action == null) { reason = "입력 행동을 찾을 수 없습니다."; return false; }
        if (string.IsNullOrWhiteSpace(keyboardPath)
            || !keyboardPath.StartsWith("<Keyboard>/", StringComparison.OrdinalIgnoreCase)
            || Keyboard.current == null || InputControlPath.TryFindControl(Keyboard.current, keyboardPath) == null)
        { reason = "올바른 키보드 키를 지정하세요."; return false; }
        int index = FindBinding(action, true);
        if (index < 0) { reason = "변경할 키보드 바인딩이 없습니다."; return false; }
        if (string.Equals(action.bindings[index].effectivePath, keyboardPath, StringComparison.OrdinalIgnoreCase)) return true;
        foreach (InputAction other in action.actionMap.actions)
        {
            if (other == action) continue;
            foreach (InputBinding binding in other.bindings)
                if (string.Equals(binding.effectivePath, keyboardPath, StringComparison.OrdinalIgnoreCase))
                { reason = $"이미 사용 중인 키입니다: {other.name}"; return false; }
        }
        action.ApplyBindingOverride(index, keyboardPath);
        Save();
        OnChanged?.Invoke();
        return true;
    }

    public void ResetKeys()
    {
        RefreshAsset();
        if (loadedAsset == null) return;
        foreach (PlayerActionId id in Enum.GetValues(typeof(PlayerActionId)))
        {
            InputAction action = PlayerActions.FindInputAction(loadedAsset, id);
            action?.RemoveAllBindingOverrides();
        }
        Save();
        OnChanged?.Invoke();
    }

    private void Save()
    {
        PlayerPrefs.SetString(PreferenceKey, loadedAsset.SaveBindingOverridesAsJson());
        PlayerPrefs.Save();
    }
}
}
