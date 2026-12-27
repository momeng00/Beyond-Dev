using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// [임시] 테스트 씬의 도착 위치만 표시한다. 이 파일을 지워도 문과 클리어 판정은 유지된다.
[DisallowMultipleComponent]
[AddComponentMenu("")]
public sealed class TemporaryDoorSign : MonoBehaviour
{
    // 표지판 하나에 해당하는 도착점과 점등 조건이다.
    private sealed class Sign
    {
        public ConditionSpot Spot;                          // 실제 도착 트리거다.
        public SpriteRenderer View;                         // 충돌체가 없는 표시 전용 자식이다.
        public bool Registered;                             // 스테이지가 검사하는 도착점인지 나타낸다.
        public readonly List<OpenDoorItem> Items = new();   // 해당 영역에서 모아야 할 아이템이다.
    }

    private readonly List<Sign> signs = new(); // 현재 스테이지에서만 표시할 표지판이다.
    private GameManager manager;               // 스테이지 진입을 알려 주는 기존 관리자다.
    private Sprite icon;                       // 두 표지판이 공유하는 런타임 이미지다.

    // 도메인 재로드를 끈 경우에도 로드 이벤트를 한 번만 연결한다.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        SceneManager.sceneLoaded -= Install;
        SceneManager.sceneLoaded += Install;
    }

    // 테스트 씬에서만 임시 표시를 자동으로 설치한다.
    private static void Install(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != "Sample_Scene_TestSH")
            return;

        foreach (var game in FindObjectsByType<GameManager>(FindObjectsSortMode.None))
        {
            if (game.gameObject.scene != scene || game.TryGetComponent<TemporaryDoorSign>(out _))
                continue;

            var preview = game.gameObject.AddComponent<TemporaryDoorSign>(); // 실행 중에만 유지한다.
            preview.hideFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;
        }
    }

    // 진입 이벤트 이전에 설치되거나 이미 진입한 상태에 설치되는 경우를 모두 처리한다.
    private void OnEnable()
    {
        manager = GetComponent<GameManager>();
        manager.initAction += ShowStage;
        ShowStage();
    }

    // 스테이지가 바뀌면 이전 표시를 해제하고 새 도착점에만 표지판을 붙인다.
    private void ShowStage()
    {
        ClearSigns();
        Stage stage = manager.currentStage; // 진입 처리에서 확정된 스테이지다.
        if (stage == null)
            return;

        foreach (var spot in stage.GetComponentsInChildren<ConditionSpot>())
        {
            if (!spot.isActiveAndEnabled || !spot.TryGetComponent(out BoxCollider2D box))
                continue;

            if (icon == null)
                icon = CreateIcon();

            var marker = new GameObject("[임시] EXIT", typeof(SpriteRenderer)); // 물리 판정은 원본에 맡긴다.
            marker.hideFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;
            marker.layer = spot.gameObject.layer;
            marker.transform.SetParent(spot.transform, false);
            marker.transform.localPosition = box.offset + Vector2.up * (box.size.y * 0.5f + 0.04f);

            var sign = new Sign // 등록되지 않은 도착점은 준비 완료로 표시하지 않는다.
            {
                Spot = spot,
                View = marker.GetComponent<SpriteRenderer>(),
                Registered = stage.conditionItems.Contains(spot)
            };
            sign.View.sprite = icon;
            // 기본 Lit 스프라이트가 흰색 전역 조명을 받고 지형보다 앞에 보이게 한다.
            sign.View.sortingLayerName = "Default";
            sign.View.sortingOrder = short.MaxValue;
            signs.Add(sign);
            if (!sign.Registered)
                Debug.LogWarning($"[임시 도착 표지판] {stage.name}의 {spot.name}이 클리어 조건에서 빠져 있습니다.", spot);
        }

        foreach (var condition in stage.conditionItems)
        {
            if (condition is not OpenDoorItem item)
                continue;

            Sign sign = FindSign(item); // 공용 아이템도 한 영역에만 연결한다.
            if (sign == null)
                continue;

            sign.Items.Add(item);
            item.AddOnCheck(Refresh);
        }

        Refresh();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        Debug.Log($"[임시 도착 표지판] {stage.name}에 EXIT {signs.Count}개 표시", stage);
#endif
    }

    // 레이어가 일치하는 도착점 중 아이템과 높이가 가장 가까운 곳을 선택한다.
    private Sign FindSign(OpenDoorItem item)
    {
        Sign nearest = null; // 현재까지 가장 가까운 도착점이다.
        float distance = float.PositiveInfinity; // 위아래로 나뉜 두 영역의 높이 차이다.
        foreach (var sign in signs)
        {
            if (!sign.Registered || (sign.Spot.layerMask.value & item.layerMask.value) == 0)
                continue;

            float gap = Mathf.Abs(sign.Spot.transform.position.y - item.transform.position.y); // 세로 거리다.
            if (gap < distance)
            {
                nearest = sign;
                distance = gap;
            }
        }
        return nearest;
    }

    // 진입과 아이템 획득·재시작 때 문과 같은 기준으로 점등한다. 미충족 상태도 위치는 보인다.
    private void Refresh()
    {
        foreach (var sign in signs)
        {
            bool ready = sign.Registered && Door.AreItemsSatisfied(sign.Items); // 도착 여부와는 별개다.
            sign.View.color = ready ? Color.white : new Color(0.45f, 0.55f, 0.5f);
        }
    }

    // 이전 스테이지의 이벤트와 임시 자식만 제거한다.
    private void ClearSigns()
    {
        foreach (var sign in signs)
        {
            foreach (var item in sign.Items)
                if (item != null)
                    item.OnCheck -= Refresh;

            if (sign.View != null)
            {
                sign.View.enabled = false;
                Destroy(sign.View.gameObject);
            }
        }
        signs.Clear();
    }

    // 관리자가 비활성화되면 다음 스테이지 진입을 구독하지 않는다.
    private void OnDisable()
    {
        if (manager != null)
            manager.initAction -= ShowStage;
        ClearSigns();
    }

    // 씬 종료 시 공유하던 런타임 리소스를 해제한다.
    private void OnDestroy()
    {
        if (icon == null)
            return;
        Destroy(icon.texture);
        Destroy(icon);
    }

    // 외부 폰트나 프리팹 없이 초록색 EXIT와 아래쪽 화살표를 그린다.
    private static Sprite CreateIcon()
    {
        const float pixelsPerUnit = 28f; // 24픽셀 표지를 한 칸 안에 두고 양옆에 약 0.07칸을 남긴다.
        string[] rows = // 위에서 아래로 읽는 픽셀 도안이다.
        {
            ".XXXXXXXXXXXXXXXXXXXXXX.",
            "X++++++++++++++++++++++X",
            "X                      X",
            "X #### #   # ### ##### X",
            "X #     # #   #    #   X",
            "X ###    #    #    #   X",
            "X #     # #   #    #   X",
            "X #### #   # ###   #   X",
            "X                      X",
            "X++++++++++++++++++++++X",
            ".XXXXXXXXX####XXXXXXXXX.",
            "..........X##X..........",
            "...........XX...........",
        };
        // 확대해도 글자가 흐려지지 않는 공용 텍스처다.
        var texture = new Texture2D(rows[0].Length, rows.Length, TextureFormat.RGBA32, false)
        {
            name = "[임시] EXIT",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };

        // 텍스처의 원점이 왼쪽 아래이므로 세로 순서를 뒤집는다.
        for (int y = 0; y < rows.Length; y++)
        {
            for (int x = 0; x < rows[y].Length; x++)
            {
                Color pixel = rows[y][x] switch // 테두리와 문자를 구분하는 색이다.
                {
                    '.' => Color.clear,
                    'X' => new Color32(10, 49, 40, 255),
                    '+' => new Color32(60, 237, 149, 255),
                    '#' => Color.white,
                    _ => new Color32(0, 146, 77, 255)
                };
                texture.SetPixel(x, texture.height - 1 - y, pixel);
            }
        }
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
            new Vector2(0.5f, 0f), pixelsPerUnit, 0, SpriteMeshType.FullRect);
    }
}
