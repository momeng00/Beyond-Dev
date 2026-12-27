using System.Collections.Generic;
using UnityEngine;

public class UploadStation : Spot, ISwitchable, IReset
{
    public List<DownloadStation> partnerStations = new List<DownloadStation>();
    public List<Switch> switches;

    // 기존 배치는 스프라이트 크기를 따르고, 해제하면 직접 편집한 Collider를 사용한다.
    [SerializeField] private bool fitColliderToSprite = true;
    // 촬영할 월드 레이어다. 전송 블록과 UI는 별도로 제외한다.
    [SerializeField] private LayerMask captureLayers = ~0;
    // 업로드 영역 한 유닛에 할당할 가로·세로 픽셀 수다.
    [SerializeField, Min(1)] private int pixelsPerUnit = 32;
    // 이 업로더의 모든 다운로드 목적지가 공유하는 촬영 결과다.
    private readonly StationCapture capture = new StationCapture();

    private BoxCollider2D col;
    private Animator ani;
    private Material material;
    private SpriteRenderer spriteRenderer;

    private bool stationState;

    private List<GameObject> detectedList = new List<GameObject>();

    [SerializeField]
    private List<GameObject> uploadList = new List<GameObject>();

    private List<GameObject> activeList = new List<GameObject>();
    private Dictionary<(GameObject original, DownloadStation station), GameObject> readyList = new Dictionary<(GameObject original, DownloadStation station), GameObject>();
    private DownloadStation selectedDownloadStation;

    private bool isUploading = false;

    public Switch Switch => throw new System.NotImplementedException();

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();

        material = spriteRenderer.material;
        material.SetVector("_Size", spriteRenderer.size);

        col = GetComponent<BoxCollider2D>();
        ani = GetComponentInChildren<Animator>();
    }

    // 업로드 판정과 배경 촬영에 사용할 동일한 Collider를 먼저 준비한다.
    private void Start()
    {
        col.isTrigger = true;
        if (fitColliderToSprite)
        {
            col.size = spriteRenderer.size;
            // 업로드 스프라이트의 피벗은 오른쪽 위다.
            col.offset = -col.size * 0.5f;
        }

        foreach (Switch sw in switches)
        {
            if (sw != null)
                sw.SetSwitch(this);
        }

        stationState = false;

        GameManager.Instance.OnReset += ResetAction;
    }

    // 원본을 숨긴 다음 배경을 촬영하고 같은 중심을 기준으로 블록을 복제한다.
    public void invisibleBlock()
    {
        if (!stationState || !object.ReferenceEquals(selectedDownloadStation, null))
            return;

        foreach (GameObject sp in detectedList)
        {
            sp.GetComponent<SpriteRenderer>().enabled = false;
        }

        // 촬영과 블록 이동에 동일한 월드 좌표를 쓴다.
        Bounds area = col.bounds;
        CapturePreview(area);

        foreach (DownloadStation requester in partnerStations)
        {
            if (requester == null)
                continue;

            foreach (GameObject ob in uploadList)
            {
                // 업로드 영역의 중심에서 블록까지의 월드 오프셋이다.
                Vector3 blockOffset = ob.transform.position - area.center;

                GameObject clone = PoolingGet(ob, requester);

                clone.GetComponent<Collider2D>().enabled = false;

                if (!clone.activeSelf)
                {
                    clone.SetActive(true);
                }

                clone.GetComponent<SpriteRenderer>().enabled = true;

                clone.transform.position = requester.transform.position + blockOffset;

                if (!requester.blocks.Contains(clone))
                {
                    requester.blocks.Add(clone);
                }

                if (clone.TryGetComponent(out PushBlock clonePushBlock))
                {
                    clonePushBlock.UDAnimationPlay(true);
#if UNITY_EDITOR
                    Debug.Log(clonePushBlock);
#endif
                }

                if (ob.TryGetComponent(out PushBlock pushBlock))
                {
                    pushBlock.UDAnimationPlay(false);
#if UNITY_EDITOR
                    Debug.Log(pushBlock);
#endif
                }

                if (!activeList.Contains(clone))
                {
                    activeList.Add(clone);
                }
            }
        }
    }

    public bool SwitchOn(bool value)
    {
        if (!value)
        {
            if (!stationState)
                return false;

            PoolingReturn();
            return true;
        }

        detectedList.RemoveAll(ob => ob == null);
        if (stationState || detectedList.Count == 0)
            return false;

        stationState = true;
        isUploading = true;
        uploadList.Clear();
        uploadList.AddRange(detectedList);

        foreach (GameObject ob in uploadList)
        {
            ob.GetComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Static;
            ob.GetComponent<Collider2D>().enabled = false;
        }

        foreach (DownloadStation ds in partnerStations)
        {
            if (ds != null)
                ds.blocks.Clear();
        }

        invisibleBlock();

        foreach (DownloadStation ds in partnerStations)
        {
            if (ds != null)
                ds.UploadComplete(true);
        }

        isUploading = false;
        return true;
    }

    public bool TrySelectDownload(DownloadStation requester)
    {
        if (!stationState || isUploading || requester == null
            || !object.ReferenceEquals(selectedDownloadStation, null)
            || !partnerStations.Contains(requester) || uploadList.Count == 0)
            return false;

        foreach (GameObject original in uploadList)
        {
            if (original == null
                || !readyList.TryGetValue((original, requester), out GameObject clone)
                || clone == null || !requester.blocks.Contains(clone))
                return false;
        }

        selectedDownloadStation = requester;
        foreach (DownloadStation ds in partnerStations)
        {
            if (ds != null)
                ds.UploadComplete(false);
        }

        return true;
    }

    // 업로드가 수락된 시점에만 촬영하고 각 목적지에 같은 이미지를 연결한다.
    private void CapturePreview(Bounds area)
    {
        // 배경에 전송 대상이 남으면 복제 블록과 두 번 보이므로 제외한다.
        RenderTexture preview = capture.Capture(area, captureLayers.value & ~layerMask.value, pixelsPerUnit);
        // 같은 업로더에 연결된 다운로드 화면이다.
        foreach (DownloadStation partner in partnerStations)
        {
            if (partner != null)
                partner.SetPreview(preview, area.size);
        }
    }

    // 활성 업로드를 유지한 채 스테이지가 다시 켜지면 화면만 복구한다.
    private void OnEnable()
    {
        if (stationState && selectedDownloadStation == null)
            CapturePreview(col.bounds);
    }

    // 스테이지를 벗어나면 화면 참조부터 제거하고 촬영 버퍼를 반환한다.
    private void OnDisable()
    {
        ClearPreview();
    }

    // 마지막 화면까지 닫힌 후에만 공유 텍스처를 반환한다.
    internal void ReleaseClosedPreview()
    {
        // 다른 목적지에서 아직 사용 중인 배경은 유지한다.
        foreach (DownloadStation partner in partnerStations)
        {
            if (partner != null && partner.NeedsPreview)
                return;
        }
        ClearPreview();
    }

    // 여러 목적지가 공유하는 텍스처는 업로더만 해제한다.
    private void ClearPreview()
    {
        // 해제할 텍스처를 참조하는 다운로드 화면이다.
        foreach (DownloadStation partner in partnerStations)
        {
            if (partner != null)
                partner.SetPreview(null, Vector2.zero);
        }
        capture.Release();
    }

    public void PoolingReturn()
    {
        isUploading = true;
        stationState = false;
        selectedDownloadStation = null;

        foreach (DownloadStation ds in partnerStations)
        {
            if (ds == null)
                continue;

            ds.UploadComplete(false);
            ds.blocks.Clear();
        }

        foreach (GameObject ob in uploadList)
        {
            if (ob == null)
                continue;

            ob.GetComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Dynamic;
            ob.GetComponent<Collider2D>().enabled = true;
            ob.GetComponent<SpriteRenderer>().enabled = true;

            if (ob.TryGetComponent(out PushBlock pushBlock))
                pushBlock.UDAnimationPlay(true);
        }

        foreach (GameObject ob in activeList)
        {
            if (ob == null)
                continue;

            ob.GetComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic;
            ob.GetComponent<Collider2D>().enabled = false;
            if (ob.TryGetComponent(out PushBlock pushBlock))
                pushBlock.UDAnimationPlay(false);
            else
                ob.SetActive(false);
        }

        activeList.Clear();
        uploadList.Clear();
        isUploading = false;
    }

    public void GetDetectedObject(GameObject requester)
    {
        if (requester != null
            && requester.TryGetComponent(out DownloadStation station)
            && partnerStations.Contains(station))
            station.SwitchOn(true);
    }

    private void OnTriggerStay2D(Collider2D collision)
    {
        if (isUploading)
            return;

        GameObject target = collision.gameObject;

        if (IsInLayerMask(target, layerMask) &&
            IsFullyContained(collision.bounds))
        {
            if (!detectedList.Contains(target))
            {
                target.GetComponent<Block>().OnBlockAction();
                detectedList.Add(target);
            }
        }
        else
        {
            detectedList.Remove(target);
        }

        ani.SetBool("IsDetected", detectedList.Count > 0);
    }

    private bool IsFullyContained(Bounds blockBounds)
    {
        Bounds area = col.bounds;

        return area.Contains(blockBounds.min) && area.Contains(blockBounds.max);
    }

    private void OnTriggerExit2D(Collider2D collision)
    {
        if (isUploading)
        {
            return;
        }

        if (detectedList.Contains(collision.gameObject))
        {
            detectedList.Remove(collision.gameObject);
        }

        if (detectedList.Count <= 0)
        {
            ani.SetBool("IsDetected", false);
        }
    }

    // 정적 원본에서 복제한 물체는 Kinematic으로 바꾼 뒤 속도를 초기화한다.
    private GameObject PoolingGet(GameObject original, DownloadStation requester)
    {
        // 목적지별로 원본 하나에 대응하는 복제본 키다.
        var key = (original, requester);
        if (!readyList.TryGetValue(key, out GameObject clone) || clone == null)
        {
            clone = Instantiate(original);
            readyList[key] = clone;
        }

        // 대기 중에는 충돌 없이 정지할 복제본의 물리 컴포넌트다.
        Rigidbody2D body = clone.GetComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Kinematic;
        body.linearVelocity = Vector2.zero;
        body.angularVelocity = 0f;
        return clone;
    }

    public void InitializeReset()
    {
    }

    // 재시작 시 복제 블록과 이전 배경을 함께 정리한다.
    public void ResetAction()
    {
        PoolingReturn();
        ClearPreview();

        foreach (GameObject clone in readyList.Values)
        {
            if (clone != null)
                Destroy(clone);
        }

        readyList.Clear();
        detectedList.Clear();
    }
}
