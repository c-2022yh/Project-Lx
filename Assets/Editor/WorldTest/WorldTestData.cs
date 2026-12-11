using System.Collections.Generic;

/// <summary>
/// 월드맵 시안 → 테스트맵 방 목록. 좌표(x, y)와 크기(w, h)는 월드맵 칸 단위 (y는 시안 그림처럼 아래로 커진다).
/// 1칸 = 타일 5칸. 2차 작업(WT_05~)은 여기에 목록만 더 적으면 된다.
/// </summary>
public enum WTTerrain { Flat, StairsUp, StairsDown, Shaft, Floating, Roof, Water }

public class WTRoom
{
    public string name;
    public int x, y, w, h;
    public WTTerrain terrain;
    /// <summary>기믹 이름. 비우면 방 이름으로 GimmickSpot을 만든다.</summary>
    public string gimmick;

    public WTRoom(string name, int x, int y, int w, int h, WTTerrain terrain, string gimmick = null)
    { this.name = name; this.x = x; this.y = y; this.w = w; this.h = h; this.terrain = terrain; this.gimmick = gimmick; }
}

/// <summary>다른 씬으로 가는 포탈. room 안 side('L' 왼쪽 끝, 'R' 오른쪽 끝)에 놓는다.</summary>
public class WTPortal
{
    public string room; public char side; public string targetShort;
    public WTPortal(string room, char side, string targetShort) { this.room = room; this.side = side; this.targetShort = targetShort; }
}

public class WTScene
{
    public string shortName;      // 예: WT_02
    public string sceneName;      // 씬 파일 이름 (WT_02)
    public string source;         // 복사해 올 원본 씬
    public string startRoom;      // 처음 시작하는 방
    public bool pasteOriginal;    // true면 원본 씬 지형 덩어리를 잘라 붙이고, 맞는 게 없는 방만 새로 깐다
    public List<WTRoom> rooms = new List<WTRoom>();
    public List<WTPortal> portals = new List<WTPortal>();
}

public static class WorldTestData
{
    public const string Folder = "Assets/Scenes/Test/WorldTest";
    public const string F01Scene = "Assets/Scenes/Test/Test_F01_Story.unity";

    /// <summary>짧은 이름 → 씬 이름 (WT_01은 기존 Test_F01_Story를 그대로 쓴다).</summary>
    public const string Map10Scene = "Assets/Scenes/Test/Test_Map10_Imugi.unity";

    /// <summary>WT_01 = Test_F01_Story, WT_10 = Test_Map10_Imugi (둘 다 이미 만들어진 씬이라 새로 만들지 않고 포탈만 붙인다).</summary>
    public static string SceneNameOf(string shortName)
    {
        if (shortName == "WT_01") return "Test_F01_Story";
        if (shortName == "WT_10") return "Test_Map10_Imugi";
        return shortName;
    }

    // ───────────── 1막 잠입 구조 개편안 (Claude Doc "잠입 구조 개편안" 탭, 2026-12-11) ─────────────
    // 구역마다: 마을 초입 1~2방 → 보스 건물 바깥 → 잠입로 → 내부 → 보스방. 홀수 맵 = 마을~잠입로, 짝수 맵 = 내부~보스방.
    // gimmick 칸 = GimmickSpot_ 이름. '|'로 이으면 자리가 그만큼 생긴다.
    //   RisingRoot 솟는 뿌리 · FoxLantern 여우 그림자 등불 · FoldingScreen 병풍 뒤 비밀 문 · TreasureChest 보물 상자 숨기
    //   Scale 저울 발판 · SpiritWall 이승·저승 벽 · MistStep 안개 발판 · WaterColumn 물기둥 · Sluice 레버 수문
    //   Altar1 제단 1(마을 초입) · Altar2 제단 2(보스방 바로 앞)

    /// <summary>맵2 신목 신당 안쪽: 땅굴 출구(가람 추격) → 가람전 → 줄기 속 오르기 → 뿌리 사당. 끝에서 WT_03으로.</summary>
    public static WTScene WT02()
    {
        var s = new WTScene { shortName = "WT_02", sceneName = "WT_02", source = "Assets/Scenes/Game/F_02.unity", startRoom = "땅굴 출구 · 가람 추격", pasteOriginal = true };
        s.rooms.Add(new WTRoom("땅굴 출구 · 가람 추격", 114, 38, 12, 4, WTTerrain.Floating));
        s.rooms.Add(new WTRoom("가람전 (아레나)", 126, 36, 7, 7, WTTerrain.Flat));
        s.rooms.Add(new WTRoom("줄기 속 오르기", 133, 16, 4, 27, WTTerrain.Shaft, "RisingRoot|Altar2"));
        s.rooms.Add(new WTRoom("뿌리 사당 · 보스 신목 (아레나)", 137, 13, 11, 11, WTTerrain.Flat));
        s.portals.Add(new WTPortal("땅굴 출구 · 가람 추격", 'L', "WT_01"));
        s.portals.Add(new WTPortal("뿌리 사당 · 보스 신목 (아레나)", 'R', "WT_03"));
        return s;
    }

    /// <summary>맵3 각시여우 대궐 앞: 잔치 마을 입구 → 광장 → 바깥 담 → 지붕 길 → (떨어져) 행랑채 → 행랑 끝. 오른쪽에서 왼쪽으로 간다. 끝에서 WT_04로.</summary>
    public static WTScene WT03()
    {
        var s = new WTScene { shortName = "WT_03", sceneName = "WT_03", source = "Assets/Scenes/Game/F_03.unity", startRoom = "잔치 마을 입구", pasteOriginal = true };
        s.rooms.Add(new WTRoom("잔치 마을 입구", 90, 42, 8, 5, WTTerrain.Flat));
        s.rooms.Add(new WTRoom("광장", 82, 40, 8, 7, WTTerrain.Flat, "Altar1"));
        s.rooms.Add(new WTRoom("대궐 바깥 담", 78, 34, 4, 13, WTTerrain.Shaft));
        s.rooms.Add(new WTRoom("지붕 길", 66, 34, 12, 4, WTTerrain.Roof));
        s.rooms.Add(new WTRoom("행랑채", 58, 38, 10, 5, WTTerrain.Flat, "FoxLantern"));
        s.rooms.Add(new WTRoom("행랑 끝 · 도깨비 정예 (아레나)", 50, 36, 8, 7, WTTerrain.Flat));
        s.portals.Add(new WTPortal("잔치 마을 입구", 'R', "WT_02"));
        s.portals.Add(new WTPortal("행랑 끝 · 도깨비 정예 (아레나)", 'L', "WT_04"));
        return s;
    }

    /// <summary>맵4 각시여우 대궐 안: 다락(병풍 뒤 비밀 문) → 안채(제단 2) → 혼례 마당. 끝에서 WT_05로.</summary>
    public static WTScene WT04()
    {
        var s = new WTScene { shortName = "WT_04", sceneName = "WT_04", source = "Assets/Scenes/Game/F_04.unity", startRoom = "다락", pasteOriginal = true };
        s.rooms.Add(new WTRoom("다락", 52, 38, 6, 5, WTTerrain.StairsUp, "FoldingScreen"));
        s.rooms.Add(new WTRoom("안채", 44, 34, 8, 8, WTTerrain.StairsUp, "Altar2"));
        s.rooms.Add(new WTRoom("혼례 마당 · 보스 각시여우 (아레나)", 33, 32, 11, 10, WTTerrain.Flat));
        s.portals.Add(new WTPortal("다락", 'R', "WT_03"));
        s.portals.Add(new WTPortal("혼례 마당 · 보스 각시여우 (아레나)", 'L', "WT_05"));
        return s;
    }

    /// <summary>맵5 업두꺼비 창고성 앞: 등롱 거리 → 항아리 제단 → 보물 정문 → 상자에 숨기 → 하역장. 끝에서 WT_06으로.</summary>
    public static WTScene WT05()
    {
        var s = new WTScene { shortName = "WT_05", sceneName = "WT_05", source = "Assets/Scenes/Game/F_05.unity", startRoom = "등롱 거리", pasteOriginal = true };
        s.rooms.Add(new WTRoom("등롱 거리", 50, 24, 8, 5, WTTerrain.Flat));
        s.rooms.Add(new WTRoom("항아리 제단", 58, 20, 6, 9, WTTerrain.StairsUp, "Altar1"));
        s.rooms.Add(new WTRoom("보물 정문", 64, 20, 7, 5, WTTerrain.Flat));
        s.rooms.Add(new WTRoom("상자에 숨기", 71, 20, 6, 5, WTTerrain.Flat, "TreasureChest"));
        s.rooms.Add(new WTRoom("하역장", 77, 20, 10, 6, WTTerrain.Floating, "TreasureChest"));
        s.portals.Add(new WTPortal("등롱 거리", 'L', "WT_04"));
        s.portals.Add(new WTPortal("하역장", 'R', "WT_06"));
        return s;
    }

    /// <summary>맵6 업두꺼비 창고성 안: 저울 창고 → 동전 꿰미 곳간(제단 2) → 동전산. 끝에서 WT_07로.</summary>
    public static WTScene WT06()
    {
        var s = new WTScene { shortName = "WT_06", sceneName = "WT_06", source = "Assets/Scenes/Game/F_06.unity", startRoom = "저울 창고", pasteOriginal = true };
        s.rooms.Add(new WTRoom("저울 창고", 70, 25, 10, 5, WTTerrain.Floating, "Scale"));
        s.rooms.Add(new WTRoom("동전 꿰미 곳간", 80, 14, 4, 16, WTTerrain.Shaft, "CoinString|Altar2"));
        s.rooms.Add(new WTRoom("동전산 · 보스 업두꺼비 (아레나)", 84, 13, 11, 11, WTTerrain.Flat));
        s.portals.Add(new WTPortal("저울 창고", 'L', "WT_05"));
        s.portals.Add(new WTPortal("동전산 · 보스 업두꺼비 (아레나)", 'R', "WT_07"));
        return s;
    }

    /// <summary>맵7 저승차사 내무성 앞: 나루 입구 → 나룻배 건너기 → 내무성 정문 → 이승·저승 벽 → 안개 마당. 끝에서 WT_08로.</summary>
    public static WTScene WT07()
    {
        var s = new WTScene { shortName = "WT_07", sceneName = "WT_07", source = "Assets/Scenes/Game/F_07.unity", startRoom = "나루 입구", pasteOriginal = true };
        s.rooms.Add(new WTRoom("나루 입구", 2, 26, 8, 5, WTTerrain.Water, "Altar1"));
        s.rooms.Add(new WTRoom("나룻배 건너기", 10, 25, 10, 5, WTTerrain.Water));
        s.rooms.Add(new WTRoom("내무성 정문", 20, 24, 6, 6, WTTerrain.Flat));
        s.rooms.Add(new WTRoom("이승·저승 벽", 26, 24, 7, 6, WTTerrain.Flat, "SpiritWall"));
        s.rooms.Add(new WTRoom("안개 마당", 33, 23, 8, 6, WTTerrain.Floating, "MistStep"));
        s.portals.Add(new WTPortal("나루 입구", 'L', "WT_06"));
        s.portals.Add(new WTPortal("안개 마당", 'R', "WT_08"));
        return s;
    }

    /// <summary>맵8 저승차사 내무성 안: 명부 보관소(서가 오르기, 제단 2) → 판결 대청. 끝에서 WT_09로.</summary>
    public static WTScene WT08()
    {
        var s = new WTScene { shortName = "WT_08", sceneName = "WT_08", source = "Assets/Scenes/Game/F_08.unity", startRoom = "명부 보관소", pasteOriginal = true };
        s.rooms.Add(new WTRoom("명부 보관소", 14, 20, 6, 16, WTTerrain.Shaft, "Altar2"));
        s.rooms.Add(new WTRoom("판결 대청 · 보스 저승차사 (아레나)", 20, 22, 11, 10, WTTerrain.Flat));
        s.portals.Add(new WTPortal("명부 보관소", 'L', "WT_07"));
        s.portals.Add(new WTPortal("판결 대청 · 보스 저승차사 (아레나)", 'R', "WT_09"));
        return s;
    }

    /// <summary>맵9 이무기 수련성 앞: 물레방아 마을 → 폭포 아래 → 나무 물길 → 폭포 뒤 동굴. 끝에서 WT_10(= Test_Map10_Imugi)으로.</summary>
    public static WTScene WT09()
    {
        var s = new WTScene { shortName = "WT_09", sceneName = "WT_09", source = "Assets/Scenes/Game/F_09.unity", startRoom = "물레방아 마을", pasteOriginal = true };
        s.rooms.Add(new WTRoom("물레방아 마을", 14, 6, 10, 7, WTTerrain.Flat, "WaterWheel|Altar1"));
        s.rooms.Add(new WTRoom("폭포 아래", 24, 6, 8, 7, WTTerrain.Water));
        s.rooms.Add(new WTRoom("나무 물길", 32, 4, 8, 5, WTTerrain.Floating));
        s.rooms.Add(new WTRoom("폭포 뒤 동굴", 40, 4, 7, 7, WTTerrain.StairsDown));
        s.portals.Add(new WTPortal("물레방아 마을", 'L', "WT_08"));
        s.portals.Add(new WTPortal("폭포 뒤 동굴", 'R', "WT_10"));
        return s;
    }

    /// <summary>최종 서천꽃밭 (Boss 바탕). 시작 방에서 WT_01(Test_F01_Story)의 숨은 구역으로 돌아간다.</summary>
    public static WTScene WTFinal()
    {
        var s = new WTScene { shortName = "WT_Final", sceneName = "WT_Final", source = "Assets/Scenes/Game/Boss.unity", startRoom = "꺾인 꽃대 길", pasteOriginal = true };
        s.rooms.Add(new WTRoom("꺾인 꽃대 길", 98, 8, 6, 4, WTTerrain.StairsUp));
        s.rooms.Add(new WTRoom("구름 위 꽃밭", 104, 3, 10, 9, WTTerrain.Floating));
        s.rooms.Add(new WTRoom("빈 꽃자리", 114, 5, 5, 5, WTTerrain.Flat));
        s.rooms.Add(new WTRoom("서린 아레나 (아레나)", 119, 0, 11, 11, WTTerrain.Flat));
        s.rooms.Add(new WTRoom("배웅", 130, 3, 5, 6, WTTerrain.Flat));
        s.portals.Add(new WTPortal("꺾인 꽃대 길", 'L', "WT_01"));
        return s;
    }
}
