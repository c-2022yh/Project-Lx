using UnityEngine;

[DisallowMultipleComponent]
public sealed class PlayerPresentation : MonoBehaviour
{
    [SerializeField] private PlayerAnimation playerAnimation = new PlayerAnimation();
    [SerializeField] private PlayerWeaponVisualState weapon = new PlayerWeaponVisualState();
    [System.NonSerialized] private EnergyOrb orbVisual;

    public PlayerAnimation Animation => playerAnimation;
    public PlayerWeaponVisualState WeaponVisualState => weapon;
    public EnergyOrb OrbVisual => orbVisual;

    public EnergyOrb CreateOrbVisual(EnergyOrb prefab)
    {
        if (orbVisual != null || prefab == null) return orbVisual;
        orbVisual = Instantiate(prefab, transform.position, Quaternion.identity);
        orbVisual.Initialize(transform);
        return orbVisual;
    }

    public SoundHandle PlaySound(SoundCue cue, Vector3 position, Transform soundOwner = null, bool stopWithOwner = false)
        => GameAudio.Play(cue, position, soundOwner, stopWithOwner);

    private void OnDestroy()
    {
        if (orbVisual != null) Destroy(orbVisual.gameObject);
    }
}
