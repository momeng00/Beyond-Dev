using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

// [임시] 시작 구도와 이동 중 하단 보정용. 씬에 저장하지 않으며 삭제하면 기존 추적만 남는다.
[DisallowMultipleComponent]
[AddComponentMenu("")]
public sealed class TemporaryStageStartFraming : CinemachineExtension
{
    // 시작 화면에서 지형 바깥에 남길 월드 단위 여백이다.
    private const float Padding = 0.5f;
    // 이동 중에도 가능하면 지형 밑면 아래에 남길 월드 단위 여백이다.
    private const float FollowBottomPadding = 0.25f;
    // 첫 이동 또는 점프부터 하단을 고려한 추적으로 전환하는 시간이다.
    private const float BlendSeconds = 0.8f;

    private GameManager manager;      // 진입과 재시작을 알려 주는 현재 씬의 관리자다.
    private InputSystem input;        // 메뉴 입력으로 전환되지 않도록 플레이 상태를 확인한다.
    private Stage framedStage;        // 시작과 이동 중에 같은 하단 기준을 적용할 스테이지다.
    private Rect cameraBounds;        // 기존 CameraBounds가 허용하는 월드 범위다.
    private Rect viewBounds;          // 시작 범위와 이동 중 하단 기준이 되는 지형 또는 수동 지정 영역이다.
    private float blendStart;         // 음수이면 아직 이동 입력을 기다리는 중이다.
    private bool logPending;          // 진입과 재시작 때 한 번씩만 결과를 출력한다.

    // 도메인 재로드를 끈 경우에도 씬 로드 콜백은 한 번만 등록한다.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        SceneManager.sceneLoaded -= Install;
        SceneManager.sceneLoaded += Install;
    }

    // 기존 그룹 줌이 있는 씬의 카메라에만 플레이 중 임시 확장을 붙인다.
    private static void Install(Scene scene, LoadSceneMode mode)
    {
        foreach (var zoom in FindObjectsByType<OrthographicGroupZoom>(FindObjectsSortMode.None))
        {
            if (zoom.gameObject.scene != scene || !zoom.isActiveAndEnabled
                || zoom.TryGetComponent<TemporaryStageStartFraming>(out _))
                continue;

            // 컴포넌트를 씬이나 빌드 데이터에 직렬화하지 않는다.
            var preview = zoom.gameObject.AddComponent<TemporaryStageStartFraming>();
            preview.hideFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;
        }
    }

    // 기존 스테이지 진입 처리가 끝난 뒤와 캐릭터 재시작 때 구도를 다시 잡는다.
    protected override void OnEnable()
    {
        base.OnEnable();
        manager = FindAnyObjectByType<GameManager>();
        if (manager == null || manager.gameObject.scene != gameObject.scene)
            return;

        manager.initAction += BeginPreview;
        manager.OnReset += BeginPreview;
        BeginPreview();
    }

    // 비활성화되면 이벤트 연결과 진행 중인 보정을 모두 해제한다.
    private void OnDisable()
    {
        if (manager != null)
        {
            manager.initAction -= BeginPreview;
            manager.OnReset -= BeginPreview;
        }
        framedStage = null;
    }

    // 스테이지 직속 StartViewBounds로 시작 범위를 지정할 수 있다. 없으면 Ground_B를 쓴다.
    private void BeginPreview()
    {
        framedStage = null;
        Stage current = manager.currentStage; // 이번에 실제로 진입한 스테이지다.
        if (current == null)
            return;

        Transform root = current.transform; // 다른 스테이지의 지형은 검색하지 않는다.
        if (!TryReadBox(root.Find("CameraBounds"), out cameraBounds)
            || (!TryReadBox(root.Find("StartViewBounds"), out viewBounds)
                && !TryReadGround(root.Find("Ground_B"), out viewBounds)))
        {
            Debug.LogWarning($"[임시 카메라] {current.name} 범위가 없어 기존 추적을 유지합니다.", current);
            return;
        }

        framedStage = current;
        blendStart = -1f;
        logPending = true;
    }

    // 꺼진 BoxCollider2D도 물리 충돌을 켜지 않고 크기와 중심을 읽는다.
    private static bool TryReadBox(Transform marker, out Rect area)
    {
        area = default;
        if (marker == null || !marker.TryGetComponent(out BoxCollider2D box))
            return false;

        area = WorldRect(marker, box.offset, box.size);
        return area.width > Epsilon && area.height > Epsilon;
    }

    // 지운 타일의 빈 칸이 cellBounds에 남을 수 있으므로 진입 시 실제 칸만 합친다.
    private static bool TryReadGround(Transform ground, out Rect area)
    {
        area = default;
        if (ground == null || !ground.TryGetComponent(out Tilemap map))
            return false;

        Bounds? painted = null; // 실제 타일을 감싸는 로컬 경계다.
        foreach (var cell in map.cellBounds.allPositionsWithin)
        {
            if (!map.HasTile(cell))
                continue;

            Bounds tile = map.GetBoundsLocal(cell); // 타일의 양 끝을 모두 포함한다.
            if (painted is Bounds previous)
                tile.Encapsulate(previous);
            painted = tile;
        }
        if (painted is not Bounds bounds)
            return false;

        area = WorldRect(ground, bounds.center, bounds.size);
        return area.width > Epsilon && area.height > Epsilon;
    }

    // 부모의 이동, 회전, 음수 배율을 포함해 월드 XY 경계로 바꾼다.
    private static Rect WorldRect(Transform owner, Vector2 center, Vector2 size)
    {
        Vector2 point = owner.TransformPoint(center); // 월드 중심이다.
        Vector2 right = owner.TransformVector(Vector3.right * size.x); // 가로 변이다.
        Vector2 up = owner.TransformVector(Vector3.up * size.y); // 세로 변이다.
        // 회전된 두 변이 각 축으로 차지하는 전체 길이다.
        Vector2 span = new(Mathf.Abs(right.x) + Mathf.Abs(up.x), Mathf.Abs(right.y) + Mathf.Abs(up.y));
        return new Rect(point - span * 0.5f, span);
    }

    // 일시 정지 중 입력은 무시하고 최초 조작 시간만 기록한다.
    private void Update()
    {
        if (framedStage == null || blendStart >= 0f || logPending)
            return;
        if (Input.GetAxisRaw("Horizontal") == 0f && !Input.GetKeyDown(KeyCode.Space))
            return;

        if (input == null)
            input = FindAnyObjectByType<InputSystem>();
        if (input != null && input.CanProcessGameplayInput)
            blendStart = Time.time;
    }

    // 일반 추적 결과에만 보정을 더한다. 렌즈 원본, 타깃, 카메라 Transform은 유지한다.
    protected override void PostPipelineStageCallback(CinemachineVirtualCameraBase vcam,
        CinemachineCore.Stage stage, ref CameraState state, float deltaTime)
    {
        if (stage != CinemachineCore.Stage.Finalize || framedStage == null
            || manager == null || manager.currentStage != framedStage
            || !state.Lens.Orthographic || vcam is not CinemachineCamera camera)
            return;

        // 두 출력이 같은 프레임을 계산해도 전환 시간은 한 번만 흐른다.
        float elapsed = blendStart < 0f ? 0f : Time.time - blendStart;
        // 전환이 끝나면 시작 화면 계산만 생략하고 하단 보정은 유지한다.
        float weight = 1f - Mathf.SmoothStep(0f, 1f, elapsed / BlendSeconds);

        // 좁은 화면에는 지형을 담고 넓은 화면은 기존 경계 안에 둔다.
        float narrow = Mathf.Max(Epsilon, state.Lens.Aspect);
        float wide = narrow; // 같은 채널에 연결된 최대 종횡비다.
        for (int i = 0; i < CinemachineBrain.ActiveBrainCount; i++)
        {
            var brain = CinemachineBrain.GetActiveBrain(i); // 이번 출력을 구동하는 브레인이다.
            Camera output = brain.OutputCamera; // 게임 뷰 또는 렌더 텍스처다.
            if (!brain.IsValidChannel(vcam) || output == null || output.aspect <= Epsilon)
                continue;
            narrow = Mathf.Min(narrow, output.aspect);
            wide = Mathf.Max(wide, output.aspect);
        }

        LensSettings lens = state.Lens; // 이번 출력에서만 쓰는 렌즈 복사본이다.
        Vector2 live = state.GetCorrectedPosition(); // 기존 카메라의 경계 보정까지 끝난 위치다.
        Vector2 center = live; // 이번 프레임에 적용할 화면 중심이다.
        float halfHeight = lens.OrthographicSize; // 기존 추적에서 확보한 화면 반높이다.
        Rect focus = viewBounds; // 시작 시 지형과 두 캐릭터가 함께 들어갈 목표 범위다.
        var group = camera.FollowTargetAsGroup; // 기존 캐릭터 그룹의 반경도 고려한다.
        if (group != null && group.IsValid && !group.IsEmpty)
        {
            // 스테이지를 바꾼 첫 프레임에 이전 그룹 위치가 남아 있는 경우를 제외한다.
            Bounds actors = group.BoundingBox;
            if (cameraBounds.Contains((Vector2)actors.center))
            {
                if (weight > 0f)
                {
                    focus.min = Vector2.Min(focus.min, actors.min);
                    focus.max = Vector2.Max(focus.max, actors.max);
                }
                if (weight < 1f)
                    center = CalculateFollowFrame(cameraBounds, live, viewBounds.yMin, actors.max.y, wide, ref halfHeight);
            }
        }

        if (weight > 0f)
        {
            // 전환 중에도 시작 구도는 원래 렌즈를 기준으로 계산한다.
            Vector2 start = CalculateFrame(cameraBounds, focus, lens.OrthographicSize, narrow, wide, out float startHeight);
            center = Vector2.Lerp(center, start, weight);
            halfHeight = Mathf.Lerp(halfHeight, startHeight, weight);
        }
        state.PositionCorrection += (Vector3)(center - live);
        lens.OrthographicSize = halfHeight;
        state.Lens = lens;

        if (logPending)
        {
            logPending = false;
            LogFrame(focus, center, halfHeight, narrow, wide);
        }
    }

    // 하단이 올라갈 때만 보정한다. 줌 한계에서는 위쪽 캐릭터를 우선한다.
    internal static Vector2 CalculateFollowFrame(Rect limits, Vector2 live, float groundBottom,
        float actorTop, float wide, ref float halfHeight)
    {
        // 이미 밑면과 여백이 보이면 기존 이동과 줌을 그대로 쓴다.
        float bottom = Mathf.Max(limits.yMin, groundBottom - FollowBottomPadding);
        if (live.y - halfHeight <= bottom)
            return live;

        // 캐릭터 그룹 상단과 지형 밑면이 동시에 담기지 않을 때만 줌을 더 뺀다.
        float maxSize = 0.5f * Mathf.Min(limits.width / wide, limits.height);
        float needed = 0.5f * (actorTop - bottom);
        halfHeight = Mathf.Max(halfHeight, Mathf.Min(needed, maxSize));

        // 넓어진 화면이 경계에 닿을 때만 가로 추적 위치를 조정한다.
        float travelX = Mathf.Max(0f, limits.width * 0.5f - halfHeight * wide);
        float travelY = Mathf.Max(0f, limits.height * 0.5f - halfHeight);
        float y = Mathf.Max(bottom + halfHeight, actorTop - halfHeight); // 위쪽 캐릭터가 보이는 최저 중심이다.
        return new Vector2(
            Mathf.Clamp(live.x, limits.center.x - travelX, limits.center.x + travelX),
            Mathf.Clamp(y, limits.center.y - travelY, limits.center.y + travelY));
    }

    // 화면을 더 넓힐 수 없으면 아래쪽을 먼저 맞추고, 위쪽 여백부터 줄인다.
    internal static Vector2 CalculateFrame(Rect limits, Rect focus, float baseSize,
        float narrow, float wide, out float halfHeight)
    {
        // 기존 경계 안에서 가능한 최대 줌과 여백을 포함한 권장 줌이다.
        float maxSize = 0.5f * Mathf.Min(limits.width / wide, limits.height);
        float preferred = Mathf.Max((focus.width * 0.5f + Padding) / narrow, focus.height * 0.5f + Padding);
        halfHeight = Mathf.Min(maxSize, Mathf.Max(baseSize, preferred));

        // 가로로 긴 맵에서 가장자리만 잘리면 시작 구도에 한해 필요한 만큼만 더 담는다.
        // 확장 한도는 가장자리당 여백 한 칸분이다. 초과하면 원래 경계와 밑면을 우선한다.
        float minimum = 0.5f * Mathf.Max(focus.width / narrow, focus.height);
        if (minimum > maxSize && minimum * wide <= limits.width * 0.5f + Padding
            && minimum <= limits.height * 0.5f + Padding)
            halfHeight = minimum;

        // 화면이 경계보다 커진 축은 중앙에 고정해 양 끝의 초과분을 나눈다.
        float travelX = Mathf.Max(0f, limits.width * 0.5f - halfHeight * wide);
        float travelY = Mathf.Max(0f, limits.height * 0.5f - halfHeight);
        // 공간이 부족하면 하단 여백을 줄이되 밑면은 화면 안에 둔다.
        float bottom = Mathf.Clamp(focus.yMax - 2f * halfHeight, focus.yMin - Padding, focus.yMin);
        return new Vector2(
            Mathf.Clamp(focus.center.x, limits.center.x - travelX, limits.center.x + travelX),
            Mathf.Clamp(bottom + halfHeight, limits.center.y - travelY, limits.center.y + travelY));
    }

    // 임시 기능의 적용 결과와 경계 때문에 잘리는 경우를 한 번씩만 알린다.
    private void LogFrame(Rect focus, Vector2 center, float halfHeight, float narrow, float wide)
    {
        float halfWidth = halfHeight * narrow; // 가장 좁은 출력의 반너비다.
        // 시작 구도의 실제 하단과 지정한 하단을 비교하기 위한 기록이다.
        string result = $"[임시 카메라] {framedStage.name} 시작 범위 {viewBounds}, 중심 {center}, " +
            $"Size {halfHeight:F3}, 화면 하단 {center.y - halfHeight:F2}, 목표 하단 {viewBounds.yMin:F2}";
        if (center.y - halfHeight > focus.yMin + Epsilon || center.y + halfHeight < focus.yMax - Epsilon
            || center.x - halfWidth > focus.xMin + Epsilon || center.x + halfWidth < focus.xMax - Epsilon)
            Debug.LogWarning(result + " | 전체 표시 불가. CameraBounds와 화면비를 확인하세요.", framedStage);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        else if (halfHeight * wide > cameraBounds.width * 0.5f + Epsilon || halfHeight > cameraBounds.height * 0.5f + Epsilon)
            Debug.Log(result + " | 시작 화면에서만 경계 밖 여백을 사용합니다.", framedStage);
        else
            Debug.Log(result, framedStage);
#endif
    }
}
