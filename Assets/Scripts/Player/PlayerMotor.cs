using UnityEngine;

[DisallowMultipleComponent]
public sealed class PlayerMotor : MonoBehaviour
{
    [SerializeField] private PlayerGrounding grounding = new PlayerGrounding();
    public PlayerGrounding Grounding => grounding;
    private void OnDrawGizmos() => grounding?.DrawGizmos();

    [SerializeField] private PlayerMove movement = new PlayerMove();

    public PlayerMove Move => movement;
}
