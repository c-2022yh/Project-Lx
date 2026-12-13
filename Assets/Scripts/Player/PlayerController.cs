using UnityEngine;

[DisallowMultipleComponent]
[DefaultExecutionOrder(-1000)]
[RequireComponent(typeof(PlayerMotor), typeof(PlayerCombat), typeof(PlayerVitals))]
[RequireComponent(typeof(PlayerPresentation))]
public sealed class PlayerController : Player
{
}
