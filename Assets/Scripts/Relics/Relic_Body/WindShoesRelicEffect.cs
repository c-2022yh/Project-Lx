
using UnityEngine;

[CreateAssetMenu( fileName = "RFX_WindShoes", menuName = "Relics/Effects/Wind Shoes")]

//바람의 신발
//장착 시 Shift 대쉬를 사용할 수 있게 한다.
public class WindShoesRelicEffect : RelicEffect
{
    public override IRelicRuntime CreateRuntime(global::ProjectLx.PlayerRuntime.PlayerActor player)
    {
        return new WindShoesRuntime(player);
    }

    private sealed class WindShoesRuntime : IRelicRuntime
    {
        private readonly global::ProjectLx.PlayerRuntime.PlayerActor player;

        private global::ProjectLx.PlayerRuntime.IPlayerMove playerMove;
        private bool isEquipped;

        public WindShoesRuntime(global::ProjectLx.PlayerRuntime.PlayerActor player)
        {
            this.player = player;
        }

        public void Equip()
        {
            if (isEquipped) return;
            if (player == null) return;
            

            playerMove = player.GetPlayerService<global::ProjectLx.PlayerRuntime.IPlayerMove>();

            if (!global::ProjectLx.PlayerRuntime.PlayerServices.IsAlive(playerMove)) return;
            

            //Shift 대쉬 해금
            playerMove.SetDashUnlocked(true);

            isEquipped = true;

            Debug.Log("[WindShoes] 바람의 신발 장착 - 대쉬 활성화");

        }

        public void Unequip()
        {
            if (!isEquipped) return;

            if (global::ProjectLx.PlayerRuntime.PlayerServices.IsAlive(playerMove))
            {
                //Shift 대쉬 잠금
                playerMove.SetDashUnlocked(false);
            }

            isEquipped = false;
            playerMove = null;

            Debug.Log("[WindShoes] 바람의 신발 해제 - 대쉬 비활성화");
        }
    }
}