# 스토리 배치용 프리팹 (Placeable)

씬에 **끌어다 놓기만 하면** 충돌·레이어·트리거·상호작용·그림 순서가 맞게 동작하도록 묶어 둔 것들이다.
코드를 고칠 필요는 없다. 아래 "고칠 값"만 인스펙터에서 바꾼다.

좌표 기준: 땅 타일 한 칸 = 1. 플레이어 점프는 위로 약 4칸, 옆으로 약 8칸(대시 없이).

## 길·발판

| 프리팹 | 하는 일 | 놓는 법 | 고칠 값 |
|---|---|---|---|
| `Story_RopeBridge_3Lanterns` | 등불이 걸린 줄 다리. **밟고 걷는 건 줄**이다 (`줄 그림`에 한쪽 통과 EdgeCollider2D가 붙어 있어, 아래에서 뛰어 올라탈 수 있다) | 뿌리 위치 = 두 기둥 가운데, 바닥 높이. 줄 윗면은 바닥보다 약 3.9칸 위(점프 한 번으로 올라탐). 양쪽 구조물 사이 약 13칸용 | 폭은 자식 `줄 그림`의 가로 크기만 늘리면 줄 발판도 같이 늘어난다. 등불 위치는 옮겨도 된다 |
| `Story_HangLantern` | 줄에 매단 등불 장식 (충돌 없음, 빛만) | 줄 아래 원하는 자리에 | 빛 세기는 자식 `빛`(Light2D) |
| `Story_OneWayPlank` | 나무 판자 한쪽 통과 발판 (등불로 드러나는 숨은 판자로도 씀) | 윗면 높이에 놓는다 | 숨기려면 처음에 꺼 두고 `FoxShadowLantern.reveal`에 넣는다 |

## 상호작용 (↑ 키)

| 프리팹 | 하는 일 | 놓는 법 | 고칠 값 |
|---|---|---|---|
| `Story_Door` | ↑로 여는 문. 열리면 문짝이 옆으로 밀리고 막는 벽이 꺼진다. 한 판에 한 번 열면 기록이 남는다 | 뿌리 = 문 가운데(바닥 + 3). 문짝 높이 6칸 | **`StoryDoor.id`는 문마다 다르게** (예: `wt05.gate`). 안내 문구는 `KeyPrompt.label` |
| `Story_FoxShadowLantern` | ↑로 켜는 여우 그림자 등불. 켜지면 `reveal` 목록은 나타나고 `hide` 목록은 사라진다 | 바닥 위 2칸에 놓는다 (트리거 4×4) | **`id`는 등불마다 다르게**. `reveal`·`hide` 목록에 씬 안 물체를 끌어다 넣는다 (프리팹에는 빈 칸 2개가 들어 있다. 빈 칸은 무시되니 그냥 둬도 된다) |
| `Story_FoxShadow` | 등불이 켜지면 보이는 여우 그림자 그림 | 처음에 꺼 두고 등불의 `reveal`에 넣는다 | 없음 |
| `Story_Clue_Mural`, `Story_Clue_WeddingScroll` | 관찰(↑) 단서 그림 + 관찰 범위 | 그림 바닥 가운데에 놓는다 | 자식 `관찰 범위`의 `ClueSpot`: **`id`는 단서마다 다르게**, `title`·`summary`·`quote`·`body` 글 |

## 아레나·구역

| 프리팹 | 하는 일 | 놓는 법 | 고칠 값 |
|---|---|---|---|
| `Story_ArenaGate` | 아레나에 들어오면 문이 닫히고, 정예(보스)를 잡으면 열린다 | 뿌리의 트리거(40×18) = 아레나 방. 자식 `문 기둥`·`막는 벽`을 출구에 옮긴다 | **`boss`에 씬의 정예 몬스터(EnemyHealth)를 끌어다 넣는다.** 비워 두면 `openAfterSeconds`초 뒤 열림(0이면 안 열림) |
| `Story_ArenaCameraLock` | 구역 안에서 카메라 고정 (아레나, WT_03 광장 같은 닫힌 방) | 아무 데나 | `area`(아레나 사각형), `center`, `orthoSize`, `followPlayerX` |
| (스크립트) `StoryWarpPortal` | 같은 씬 안의 떨어진 방으로 옮겨 주는 포탈 (화면이 잠깐 어두워짐, 카메라는 끊어서 붙음). WT_03 광장이 이 방식 | 빈 물체에 BoxCollider2D(Is Trigger) + `StoryWarpPortal`. 도착 자리용 빈 물체를 따로 만들어 `arrival`에 넣는다 | 도착 자리는 다른 포탈 트리거 밖에 둔다. `fadeOutSeconds`, `fadeInSeconds` |
| `Story_AreaTitleZone` | 들어가면 지역 이름이 뜬다 | 구역 입구 | `id`, `title`, `subtitle`, 트리거 크기 |

## 꾸밈 (충돌 없음)

| 프리팹 | 내용 |
|---|---|
| `Deco_LanternString` | 골목·광장 위에 걸린 등불 줄 (자식 `줄 그림` 가로 크기로 길이 조절) |
| `Deco_PostLantern` | 기둥 등불 |
| `Deco_EaveLantern` | 처마 등불 |
| `Deco_LoftPlank` | 다락 판자 그림 (밟는 건 타일 발판이 따로 있어야 함) |

## 원래 있던 프리팹 (같이 쓰는 것)

- 제단(세이브·정화): `Assets/Prefabs/Field_Object/Shrine.prefab`
- 가시덤불(밟으면 피해): `Assets/Prefabs/Field_Object/ThornBush.prefab`
- 치면 부서지는 벽, 불로 태우는 벽, 유물 상자: `Assets/Prefabs/Field_Object/`
- 대시 오브(닿으면 방향키 쪽으로 튕겨 줌): `Assets/Prefabs/Story/DashOrb.prefab`
- 물 웅덩이(물결·비침·물안개): `Assets/Prefabs/Story/Water_Pool.prefab`

## 주의

- 그림만 바꾸려면 프리팹을 열어 자식 SpriteRenderer의 그림을 바꾼다. 콜라이더 크기는 그대로 두는 게 안전하다.
- 같은 `id`를 두 물체가 쓰면 하나를 열 때 다른 것도 열린 것으로 기록된다.
- 타일을 크게 고친 뒤에는 `StoryMapKit.RefreshColliders`로 충돌체를 다시 만든 다음 저장한다.
- `Map03FeastBuilder`를 다시 돌리면 WT_03의 `[맵3 잔치]`가 새로 만들어져 손으로 옮긴 위치가 사라진다. WT_03은 씬에서 직접 고친다.
