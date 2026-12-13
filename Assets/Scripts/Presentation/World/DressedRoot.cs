using System.Collections.Generic;
using UnityEngine;

/// <summary>"테스트 맵 꾸미기"로 놓은 물건 목록. 다시 꾸밀 때 손으로 지운 물건을 알아보는 데 쓴다.</summary>
[AddComponentMenu("")]
[DisallowMultipleComponent]
public class DressedRoot : MonoBehaviour
{
    public List<string> keys = new List<string>();
}
