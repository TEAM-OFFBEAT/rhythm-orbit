using UnityEngine;

/// <summary>
/// 카메라 이동에 반응하여 배경 레이어를 패럴랙스 스크롤링.
/// 배경은 카메라와 동시에 출발해 더 늦게 멈추며, 멈춘 위치는 레이어별 비율로 정해진다.
/// 라운드 전환 시 레이어별 스프라이트를 서서히 교체한다.
/// </summary>
// GameCamera가 이번 프레임 위치를 확정한 뒤 실행해야 레이어가 한 프레임 밀리지 않는다.
[DefaultExecutionOrder(1)]
public class ParallaxBackground : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Camera targetCamera;
    [SerializeField] private Transform spaceLayer;
    [SerializeField] private Transform sparkleLayer;
    [SerializeField] private Transform planetLayer;

    [Header("Parallax Factors")]
    [SerializeField] private float spaceFactor = 0.8f;
    [SerializeField] private float sparkleFactor = 0.25f;
    [SerializeField] private float planetFactor = 0.333f;

    [Header("Follow")]
    [Tooltip("배경이 멈추기까지의 감속 시간(초). 약 3배 시간에 95%까지 도착하며, 클수록 늦게 멈춘다.")]
    [SerializeField, Min(0.01f)] private float followSmoothTime = 0.3f;

    [Header("Round Sprites")]
    [SerializeField] private Sprite[] spaceSprites;
    [SerializeField] private Sprite[] sparkleSprites;
    [SerializeField] private Sprite[] planetSprites;

    [Header("Transition")]
    [SerializeField] private float transitionDuration = 1f;

    private GameCamera gameCamera;
    private float cameraStartX;
    private float followedDelta;
    private Vector3 spaceStartLocalPos;
    private Vector3 sparkleStartLocalPos;
    private Vector3 planetStartLocalPos;

    private SpriteRenderer spaceRenderer;
    private SpriteRenderer sparkleRenderer;
    private SpriteRenderer planetRenderer;

    private void Awake()
    {
        spaceRenderer   = spaceLayer?.GetComponent<SpriteRenderer>();
        sparkleRenderer = sparkleLayer?.GetComponent<SpriteRenderer>();
        planetRenderer  = planetLayer?.GetComponent<SpriteRenderer>();
    }

    private void Start()
    {
        if (targetCamera == null)
            targetCamera = Camera.main;

        gameCamera = targetCamera.GetComponent<GameCamera>();
        cameraStartX = targetCamera.transform.position.x;
        spaceStartLocalPos   = spaceLayer   != null ? spaceLayer.localPosition   : Vector3.zero;
        sparkleStartLocalPos = sparkleLayer != null ? sparkleLayer.localPosition : Vector3.zero;
        planetStartLocalPos  = planetLayer  != null ? planetLayer.localPosition  : Vector3.zero;
    }

    private void LateUpdate()
    {
        float cameraDelta = targetCamera.transform.position.x - cameraStartX;
        // 카메라의 현재 위치를 쫓으면 출발도 늦어지므로, 카메라와 같은 목표를 향해 바로 출발한다.
        float targetDelta = gameCamera.TargetX - cameraStartX;
        followedDelta = Mathf.Lerp(targetDelta, followedDelta, Mathf.Exp(-Time.deltaTime / followSmoothTime));
        // 카메라와 배경의 이동량 차이를 더해, 화면에서는 배경이 따로 감속하는 것처럼 보이게 한다.
        float lead = cameraDelta - followedDelta;

        if (spaceLayer != null)
        {
            Vector3 pos = spaceStartLocalPos;
            pos.x += lead + followedDelta * spaceFactor;
            spaceLayer.localPosition = pos;
        }

        if (sparkleLayer != null)
        {
            Vector3 pos = sparkleStartLocalPos;
            pos.x += lead - followedDelta * sparkleFactor;
            sparkleLayer.localPosition = pos;
        }

        if (planetLayer != null)
        {
            Vector3 pos = planetStartLocalPos;
            pos.x += lead - followedDelta * planetFactor;
            planetLayer.localPosition = pos;
        }
    }

    /// <summary>
    /// 라운드 인덱스에 해당하는 스프라이트로 배경 레이어를 전환한다.
    /// animate가 true이면 페이드 아웃 → 교체 → 페이드 인 순서로 서서히 전환한다.
    /// </summary>
    public void ApplyRound(int roundIndex, bool animate = true)
    {
        ApplyLayer(spaceRenderer,   spaceSprites,   roundIndex, animate);
        ApplyLayer(sparkleRenderer, sparkleSprites, roundIndex, animate);
        ApplyLayer(planetRenderer,  planetSprites,  roundIndex, animate);
    }

    private void ApplyLayer(SpriteRenderer renderer, Sprite[] sprites, int roundIndex, bool animate)
    {
        if (renderer == null) return;
        var sprite = GetSprite(sprites, roundIndex);
        if (sprite == null) return;

        // 라운드 전환 영상(RoundTransitionVideoPlayer)이 전환 연출을 담당하므로 crossfade 비활성화
        // if (animate && transitionDuration > 0f)
        //     StartCoroutine(CrossfadeSprite(renderer, sprite));
        // else
        renderer.sprite = sprite;
    }

    private static Sprite GetSprite(Sprite[] sprites, int index)
    {
        if (sprites == null || sprites.Length == 0) return null;
        return sprites[Mathf.Clamp(index, 0, sprites.Length - 1)];
    }

    // private IEnumerator CrossfadeSprite(SpriteRenderer target, Sprite newSprite)
    // {
    //     if (target.sprite == newSprite) yield break;
    //     var tempGo = new GameObject("_fade");
    //     tempGo.transform.SetParent(target.transform, false);
    //     var temp = tempGo.AddComponent<SpriteRenderer>();
    //     temp.sprite = target.sprite;
    //     temp.material = target.material;
    //     temp.sortingLayerID = target.sortingLayerID;
    //     temp.sortingOrder = target.sortingOrder - 1;
    //     temp.color = Color.white;
    //     target.sprite = newSprite;
    //     target.color  = new Color(1f, 1f, 1f, 0f);
    //     float elapsed = 0f;
    //     while (elapsed < transitionDuration)
    //     {
    //         elapsed += Time.deltaTime;
    //         float t = Mathf.Clamp01(elapsed / transitionDuration);
    //         target.color = new Color(1f, 1f, 1f, t);
    //         temp.color   = new Color(1f, 1f, 1f, 1f - t);
    //         yield return null;
    //     }
    //     target.color = Color.white;
    //     Destroy(tempGo);
    // }
}
