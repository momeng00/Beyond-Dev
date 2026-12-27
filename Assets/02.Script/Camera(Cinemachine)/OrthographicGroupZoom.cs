using Unity.Cinemachine;
using UnityEngine;

// 대상 그룹을 담는 직교 화면의 크기와 스테이지 내 위치를 조절한다.
[ExecuteAlways]
[DisallowMultipleComponent]
[RequireComponent(typeof(CinemachineCamera))]
[AddComponentMenu("Cinemachine/Procedural/Extensions/Orthographic Group Zoom")]
public sealed class OrthographicGroupZoom : CinemachineExtension
{
    // 대상 그룹이 차지할 화면 비율이다.
    [SerializeField, Range(0.01f, 1f)] private float framingSize = 0.8f;

    // 줌을 최대로 뺐을 때의 직교 화면 크기다.
    [SerializeField, Min(0.01f)] private float maxOrthographicSize = 1000f;

    // 현재 스테이지의 월드 XY 경계다. 초기에는 제한이 없다.
    private Rect? stageBounds;

    // 이번 카메라 계산에서 화면이 가장 넓은 출력의 종횡비다.
    private float widestOutputAspect;

    // 스테이지 진입 이벤트에서 경계를 읽고 이전 카메라 위치의 감쇠를 초기화한다.
    public void SetStageBounds(BoxCollider2D boundary)
    {
        if (boundary == null)
        {
            stageBounds = null;
            return;
        }

        // 비활성 콜라이더의 위치와 크기를 월드 XY 좌표로 변환한다.
        Transform boundaryTransform = boundary.transform;
        Vector3 center = boundaryTransform.TransformPoint(boundary.offset);
        Vector2 halfSize = boundary.size * 0.5f;
        Vector3 halfRight = boundaryTransform.TransformVector(Vector3.right * halfSize.x);
        Vector3 halfUp = boundaryTransform.TransformVector(Vector3.up * halfSize.y);
        Vector2 extents = new Vector2(
            Mathf.Abs(halfRight.x) + Mathf.Abs(halfUp.x),
            Mathf.Abs(halfRight.y) + Mathf.Abs(halfUp.y));
        stageBounds = Rect.MinMaxRect(
            center.x - extents.x, center.y - extents.y,
            center.x + extents.x, center.y + extents.y);

        // 다음 계산에서 새 스테이지 기준으로 추적 위치를 잡는다.
        CinemachineVirtualCameraBase camera = ComponentOwner;
        if (camera != null)
            camera.CancelDamping();
    }

    // Position Composer가 이동을 계산하기 전에 화면 크기를 정한다.
    public override void PrePipelineMutateCameraStateCallback(
        CinemachineVirtualCameraBase vcam, ref CameraState state, float deltaTime)
    {
        // 현재 렌즈를 기준으로 직교 카메라에서만 줌을 적용한다.
        LensSettings lens = state.Lens;
        if (!lens.Orthographic)
            return;

        // 가로 프레이밍에 사용할 종횡비와 카메라 자체 줌 상한이다.
        float framingAspect = Mathf.Max(lens.Aspect, Epsilon);
        float maximumSize = Mathf.Max(lens.OrthographicSize, maxOrthographicSize);
        if (stageBounds is Rect boundary)
        {
            widestOutputAspect = framingAspect;
            // 같은 가상 카메라를 쓰는 Game 뷰와 렌더 텍스처를 모두 고려한다.
            for (int i = 0; i < CinemachineBrain.ActiveBrainCount; i++)
            {
                // 이 가상 카메라 채널을 받는 활성 Brain과 출력 카메라다.
                CinemachineBrain brain = CinemachineBrain.GetActiveBrain(i);
                Camera outputCamera = brain.OutputCamera;
                if (!brain.IsValidChannel(vcam) || outputCamera == null)
                    continue;

                // 좁은 출력에 대상을 담고, 넓은 출력까지 경계 안에 맞춘다.
                float outputAspect = Mathf.Max(outputCamera.aspect, Epsilon);
                framingAspect = Mathf.Min(framingAspect, outputAspect);
                widestOutputAspect = Mathf.Max(widestOutputAspect, outputAspect);
            }

            // 화면의 가로와 세로가 모두 경계에 들어가는 줌 상한이다.
            float boundarySize = 0.5f * Mathf.Min(boundary.width / widestOutputAspect, boundary.height);
            maximumSize = Mathf.Min(maximumSize, boundarySize);
            lens.OrthographicSize = Mathf.Min(lens.OrthographicSize, maximumSize);
            state.Lens = lens;
        }

        if (vcam is not CinemachineCamera camera
            || camera.GetCinemachineComponent(CinemachineCore.Stage.Body) is not CinemachinePositionComposer composer
            || !composer.IsValid)
            return;

        // 카메라가 추적하는 그룹이다. IsEmpty에서 필요하면 그룹 위치도 갱신한다.
        ICinemachineTargetGroup group = camera.FollowTargetAsGroup;
        if (group == null || !group.IsValid || group.IsEmpty)
            return;

        // Position Composer와 같은 추적점을 기준으로 대상의 가로·세로 범위를 잰다.
        Vector3 trackingPoint = composer.FollowTargetPosition + composer.FollowTargetRotation * composer.TargetOffset;
        Matrix4x4 trackingToWorld = Matrix4x4.TRS(trackingPoint, state.RawOrientation, Vector3.one);
        Bounds bounds = group.GetViewSpaceBoundingBox(trackingToWorld, true);

        // 추적점이 Dead Zone 가장자리에 있을 때도 대상이 들어올 공간을 확보한다.
        ScreenComposerSettings composition = composer.Composition;
        Vector2 zoneSize = composition.EffectiveDeadZoneSize;
        float widthFraction = GetAvailableFraction(composition.ScreenPosition.x, zoneSize.x);
        float heightFraction = GetAvailableFraction(composition.ScreenPosition.y, zoneSize.y);

        // 그룹의 가로 범위를 담는 데 필요한 직교 화면 반높이다.
        float halfHeightFromWidth = (Mathf.Abs(bounds.center.x) + bounds.extents.x) / (framingAspect * widthFraction);
        // 그룹의 세로 범위를 담는 데 필요한 직교 화면 반높이다.
        float halfHeightFromHeight = (Mathf.Abs(bounds.center.y) + bounds.extents.y) / heightFraction;
        // 두 축을 동시에 담는 데 필요한 크기다.
        float requiredSize = Mathf.Max(halfHeightFromWidth, halfHeightFromHeight);
        lens.OrthographicSize = Mathf.Clamp(requiredSize, lens.OrthographicSize, maximumSize);
        state.Lens = lens;
    }

    // Dead Zone과 추적 위치 계산 후 화면 가장자리를 스테이지 안에 맞춘다.
    protected override void PostPipelineStageCallback(
        CinemachineVirtualCameraBase vcam, CinemachineCore.Stage stage, ref CameraState state, float deltaTime)
    {
        if (stage != CinemachineCore.Stage.Finalize || stageBounds is not Rect boundary || !state.Lens.Orthographic)
            return;

        // 카메라 화면의 반높이와 반너비다.
        float halfHeight = state.Lens.OrthographicSize;
        float halfWidth = halfHeight * widestOutputAspect;
        // 스테이지 중심에서 카메라 중심이 이동할 수 있는 범위다.
        float travelX = Mathf.Max(0f, boundary.width * 0.5f - halfWidth);
        float travelY = Mathf.Max(0f, boundary.height * 0.5f - halfHeight);
        // 스테이지 중심에서 현재 추적 위치까지의 XY 오프셋이다.
        Vector2 offset = (Vector2)state.GetCorrectedPosition() - boundary.center;
        state.PositionCorrection += new Vector3(
            Mathf.Clamp(offset.x, -travelX, travelX) - offset.x,
            Mathf.Clamp(offset.y, -travelY, travelY) - offset.y,
            0f);
    }

    // 화면 중앙에서 가장 멀어질 수 있는 추적점까지의 거리를 제외한 비율이다.
    private float GetAvailableFraction(float screenPosition, float deadZoneSize)
    {
        return Mathf.Clamp(
            Mathf.Min(framingSize, 1f - deadZoneSize - 2f * Mathf.Abs(screenPosition)),
            0.01f, 1f);
    }
}
