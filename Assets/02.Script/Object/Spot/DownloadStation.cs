using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class DownloadStation : MonoBehaviour, ISwitchable
{
    // 배치용 SpriteRenderer와 같은 정렬 순서로 표시할 월드 공간 화면이다.
    [SerializeField] private Canvas previewPrefab;
    // 비우면 공용 프리팹의 머티리얼을 사용하고, 지정하면 이 목적지에만 적용한다.
    [SerializeField] private Material previewMaterial;
    // 기존 On/Off 클립의 펼침 곡선이 이 값을 애니메이션한다.
    [SerializeField, HideInInspector] private float screenOpen;
    // 목적지별로 처음 업로드될 때 한 번 생성하는 캔버스다.
    private RectTransform previewRect;
    // 업로더의 촬영 결과를 그대로 표시하는 UI다.
    private RawImage screen;
    // 다른 다운로드 화면과 펼침 값이 섞이지 않도록 분리한 머티리얼이다.
    private Material screenMaterial;
    // 스테이션 셰이더의 펼침 정도다.
    private static readonly int OpenId = Shader.PropertyToID("_In");
    [SerializeField] private UploadStation partnerStation;
    public List<DownloadStationSwtich> switches;
    public List<GameObject> blocks = new List<GameObject>();
    private Animator ani;
    // 목적지의 비활성화와 재활성화 사이에도 업로드 상태를 유지한다.
    private bool hasUpload;
    // 닫힘 애니메이션이 끝날 때까지 촬영 결과가 필요한지 나타낸다.
    internal bool NeedsPreview => hasUpload || (screen != null && screen.isActiveAndEnabled);

    public Switch Switch => throw new System.NotImplementedException();

    // 기존 스프라이트는 에디터에서 범위를 배치하는 용도로만 사용한다.
    private void Awake()
    {
        GetComponent<SpriteRenderer>().enabled = false;
        ani = GetComponent<Animator>();
    }

    // 목적지의 Animator가 재시작될 때 현재 업로드 상태를 복원한다.
    private void OnEnable()
    {
        ani.SetBool("activate", hasUpload);
    }

    // 연결된 다운로드 스위치만 등록한다.
    private void Start()
    {
        foreach (Switch sw in switches)
        {
            if (sw != null)
                sw.SetSwitch(this);
        }
    }

    // 공유 텍스처를 연결하고 월드 크기를 목적지의 로컬 크기로 변환한다.
    internal void SetPreview(RenderTexture texture, Vector2 worldSize)
    {
        if (texture == null)
        {
            if (screen != null)
            {
                screen.enabled = false;
                screen.texture = null;
            }
            return;
        }

        if (screen == null)
        {
            if (previewPrefab == null)
            {
                Debug.LogError("다운로드 스테이션에 Preview Prefab을 연결하세요.", this);
                return;
            }

            // 기존 스프라이트의 정렬 레이어와 순서를 그대로 따른다.
            SpriteRenderer layout = GetComponent<SpriteRenderer>();
            // 캔버스는 목적지마다 하나만 두고 다음 업로드에도 재사용한다.
            Canvas canvas = Instantiate(previewPrefab, transform, false);
            canvas.sortingLayerID = layout.sortingLayerID;
            canvas.sortingOrder = layout.sortingOrder;
            previewRect = (RectTransform)canvas.transform;
            screen = canvas.GetComponentInChildren<RawImage>(true);
            if (screen == null)
            {
                Debug.LogError("스테이션 Preview Prefab에 RawImage가 없습니다.", this);
                Destroy(canvas.gameObject);
                return;
            }

            if (previewMaterial != null)
                screen.material = previewMaterial;
            if (screen.material.HasProperty(OpenId))
            {
                screenMaterial = new Material(screen.material);
                screen.material = screenMaterial;
            }
        }

        // 상위 오브젝트의 스케일이 화면 크기에 두 번 반영되지 않도록 보정한다.
        Vector3 scale = transform.lossyScale;
        previewRect.sizeDelta = new Vector2(
            worldSize.x / Mathf.Max(0.0001f, Mathf.Abs(scale.x)),
            worldSize.y / Mathf.Max(0.0001f, Mathf.Abs(scale.y)));
        screen.texture = texture;
        ApplyScreenOpen();
    }

    // Animator가 펼침 곡선을 적용한 프레임에만 화면을 갱신한다.
    private void OnDidApplyAnimationProperties()
    {
        if (screen == null || screen.texture == null)
            return;

        ApplyScreenOpen();
        if (!NeedsPreview && partnerStation != null)
            partnerStation.ReleaseClosedPreview();
    }

    // 키프레임의 오버슈트가 실제 Collider 바깥까지 커지지 않도록 제한한다.
    private void ApplyScreenOpen()
    {
        // 완전히 접힌 화면은 그리지 않는다.
        float amount = Mathf.Clamp01(screenOpen);
        screen.enabled = amount > 0f;
        if (screenMaterial != null)
            screenMaterial.SetFloat(OpenId, amount);
        else
            screen.rectTransform.localScale = new Vector3(amount, amount, 1f);
    }

    // 원본 머티리얼과 업로더의 RenderTexture는 유지한다.
    private void OnDestroy()
    {
        if (screenMaterial != null)
            Destroy(screenMaterial);
    }

    public bool SwitchOn(bool value)
    {
        if (!value || partnerStation == null
            || !partnerStation.TrySelectDownload(this))
            return false;

        foreach (GameObject block in blocks)
        {
            if (block == null)
                continue;

            block.GetComponent<Collider2D>().enabled = true;
            block.GetComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Dynamic;
        }

        ani.SetBool("activate", false);
        return true;
    }
    // 목적지가 비활성 상태인 경우 다음 활성화 시 Animator에 반영한다.
    public void RefreshVisuals(bool state)
    {
        hasUpload = state;
        if (isActiveAndEnabled)
            ani.SetBool("activate", state);
    }

    // 스테이션과 연결된 스위치의 표시를 함께 전환한다.
    public void UploadComplete(bool value)
    {
        RefreshVisuals(value);
        foreach (DownloadStationSwtich dss in switches)
        {
            if (dss == null)
                continue;

            dss.isUpload = value;
            if (dss.anime != null)
                dss.anime.SetBool("activate", value);
        }
    }
}
