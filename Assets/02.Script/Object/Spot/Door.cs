using System;
using System.Collections.Generic;
using UnityEngine;

public class Door : MonoBehaviour
{
    [Header("트리거 액션인가 그거")]
    public Collider2D doorCollider;

    public List<OpenDoorItem> satisfiedItem;

    private void Start()
    {
        doorCollider.enabled = false;
        foreach (OpenDoorItem item in satisfiedItem)
        {
            item.AddOnCheck(LoveIsOpenDoor);
        }
    }

    // 이 문에 연결된 아이템이 모두 충족됐는지 확인한다.
    public bool IsSatisfied()
    {
        return AreItemsSatisfied(satisfiedItem);
    }

    // 충돌체를 건드리지 않고 전달받은 목록만 검사한다. 조건이 없으면 바로 충족된다.
    public static bool AreItemsSatisfied(List<OpenDoorItem> items)
    {
        foreach (OpenDoorItem item in items)
        {
            if (!item.IsSatisfied())
            {
                return false;
            }
        }
        return true;
    }
    public void LoveIsOpenDoor()
    {
        if (IsSatisfied())
        {
            doorCollider.enabled = true;
        }
        else
        {
            doorCollider.enabled = false;
        }
    }

}
