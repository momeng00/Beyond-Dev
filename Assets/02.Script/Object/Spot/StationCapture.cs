using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// 업로드 영역만 촬영한다. 카메라는 공유하고 결과는 업로드별로 보관한다.
internal sealed class StationCapture
{
    // 큰 영역에서도 한 장의 최대 해상도를 제한한다.
    private const int MaxSide = 1024;
    // 현재 씬에서 요청이 있을 때만 사용하는 직교 카메라다.
    private static Camera sharedCamera;
    // 같은 업로더에 연결된 모든 다운로드 화면의 원본이다.
    private RenderTexture texture;

    // 팝업과 포커스 패스가 없는 렌더러를 고른다. 모바일은 기본 렌더러 하나만 쓴다.
    private static int FindCaptureRenderer(UniversalRenderPipelineAsset pipeline)
    {
        // 현재 품질 설정에 등록된 렌더러 목록이다.
        var renderers = pipeline.rendererDataList;
        // 추가 화면 효과가 없는 렌더러의 인덱스다.
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null && renderers[i].rendererFeatures.Count == 0)
                return i;
        }

        return -1;
    }

    // 메인 카메라와 공유 배경 카메라의 위치, 투영, 출력 대상을 건드리지 않는다.
    private static Camera GetCamera(int rendererIndex)
    {
        if (sharedCamera == null)
        {
            sharedCamera = new GameObject("Station Capture Camera").AddComponent<Camera>();
            sharedCamera.enabled = false;
            sharedCamera.orthographic = true;
            sharedCamera.clearFlags = CameraClearFlags.SolidColor;
            sharedCamera.backgroundColor = new Color(0.1226f, 0.1128f, 0.1128f, 1f);
            sharedCamera.allowHDR = false;
            sharedCamera.allowMSAA = false;
            sharedCamera.useOcclusionCulling = false;
        }

        // 스테이션 촬영에는 카메라 스택과 팝업 Volume을 사용하지 않는다.
        var data = sharedCamera.GetUniversalAdditionalCameraData();
        data.SetRenderer(rendererIndex);
        data.volumeLayerMask = 0;
        data.renderPostProcessing = false;
        data.renderShadows = false;
        return sharedCamera;
    }

    // Collider의 월드 범위를 한 번 렌더링하고 같은 크기의 텍스처는 재사용한다.
    internal RenderTexture Capture(Bounds area, int layers, int pixelsPerUnit)
    {
        if (area.size.x <= 0f || area.size.y <= 0f)
            return null;

        // 품질 설정이 바뀐 경우에도 현재 파이프라인을 기준으로 선택한다.
        var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        // 스테이션 전용 촬영에 사용할 렌더러 번호다.
        int rendererIndex = pipeline != null ? FindCaptureRenderer(pipeline) : -1;
        if (rendererIndex < 0)
        {
            Debug.LogWarning("스테이션 촬영에 필요한 Renderer Feature가 없는 URP 렌더러를 찾지 못했습니다.");
            return null;
        }

        // 월드 비율을 유지하면서 긴 쪽을 최대 해상도에 맞춘다.
        float density = Mathf.Min(Mathf.Max(1, pixelsPerUnit), MaxSide / Mathf.Max(area.size.x, area.size.y));
        // 실제 출력의 가로 및 세로 픽셀 수다.
        int width = Mathf.Max(1, Mathf.RoundToInt(area.size.x * density));
        int height = Mathf.Max(1, Mathf.RoundToInt(area.size.y * density));
        if (texture == null || texture.width != width || texture.height != height)
        {
            Release();
            texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32)
            {
                name = "Station Preview",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
        }

        if (!texture.IsCreated() && !texture.Create())
            return null;

        // 업로드 영역의 중심과 세로 반경에서 정확한 직교 투영을 만든다.
        Camera camera = GetCamera(rendererIndex);
        camera.transform.position = area.center + Vector3.back * 10f;
        camera.orthographicSize = area.extents.y;
        camera.aspect = area.size.x / area.size.y;
        camera.cullingMask = layers & ~LayerMask.GetMask("UI");

        // URP가 요청 동안만 이 텍스처를 출력 대상으로 연결한다.
        var request = new UniversalRenderPipeline.SingleCameraRequest { destination = texture };
        if (!RenderPipeline.SupportsRenderRequest(camera, request))
        {
            Debug.LogWarning("현재 렌더 파이프라인에서 스테이션 촬영을 지원하지 않습니다.");
            return null;
        }

        RenderPipeline.SubmitRenderRequest(camera, request);
        return texture;
    }

    // 다운로드 화면의 참조를 비운 뒤 업로드별 GPU 메모리를 반환한다.
    internal void Release()
    {
        if (texture == null)
            return;

        texture.Release();
        Object.Destroy(texture);
        texture = null;
    }
}
