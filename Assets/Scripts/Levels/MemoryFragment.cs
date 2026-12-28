using System;
using UnityEngine;

public class MemoryFragment : MonoBehaviour, IInteractable
{
    private static readonly int BaseMapPropertyId = Shader.PropertyToID("_BaseMap");

    [Header("Fragment Settings")]
    [SerializeField] private string fragmentId = "Level1_Telegraph_Photo";
    [SerializeField] private string interactionPrompt = "Рассмотреть фотографию";
    [SerializeField] private MeshRenderer photoSurfaceRenderer;
    [SerializeField] private Light softGlowLight;
    [SerializeField] private int textureResolution = 64;
    [SerializeField] private float floatAmplitude = 0.015f;
    [SerializeField] private float floatFrequency = 1.8f;

    private Texture2D runtimePhotoTexture;
    private MaterialPropertyBlock propertyBlock;
    private Vector3 initialPosition;
    private bool isCollected;

    public string FragmentId => fragmentId;
    public Texture2D PhotoTexture => runtimePhotoTexture;
    public bool IsCollected => isCollected;

    public static event Action<MemoryFragment> OnFragmentInspected;

    private void Awake()
    {
        GenerateProceduralPhotoTexture();
    }

    private void Start()
    {
        initialPosition = transform.position;
    }

    private void OnDestroy()
    {
        if (runtimePhotoTexture != null)
        {
            Destroy(runtimePhotoTexture);
        }
    }

    private void Update()
    {
        if (isCollected)
        {
            return;
        }

        // Лёгкое парение и пульсация подсветки, чтобы фотография выделялась среди серых обломков
        float yOffset = Mathf.Sin(Time.time * floatFrequency) * floatAmplitude;
        transform.position = new Vector3(initialPosition.x, initialPosition.y + yOffset, initialPosition.z);

        if (softGlowLight != null)
        {
            softGlowLight.intensity = 1.4f + Mathf.Sin(Time.time * 2.5f) * 0.3f;
        }
    }

    public string GetInteractionText()
    {
        return isCollected ? string.Empty : interactionPrompt;
    }

    public void Interact()
    {
        if (isCollected)
        {
            return;
        }

        OnFragmentInspected?.Invoke(this);
    }

    public void Collect()
    {
        if (isCollected)
        {
            return;
        }

        isCollected = true;
        gameObject.SetActive(false);
    }

    private void GenerateProceduralPhotoTexture()
    {
        runtimePhotoTexture = CreateProceduralPhotoTexture(textureResolution);

        if (photoSurfaceRenderer != null)
        {
            propertyBlock = new MaterialPropertyBlock();
            photoSurfaceRenderer.GetPropertyBlock(propertyBlock);
            propertyBlock.SetTexture(BaseMapPropertyId, runtimePhotoTexture);
            photoSurfaceRenderer.SetPropertyBlock(propertyBlock);
        }
    }

    public static Texture2D CreateProceduralPhotoTexture(int resolution = 64)
    {
        int size = Mathf.Clamp(resolution, 32, 128);
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            name = "MemoryPhoto_ProceduralPS1"
        };

        Color borderColor = new Color(0.84f, 0.79f, 0.69f, 1f);
        Color bgDark = new Color(0.18f, 0.16f, 0.14f, 1f);
        Color bgMid = new Color(0.30f, 0.27f, 0.23f, 1f);
        Color handTone = new Color(0.68f, 0.61f, 0.51f, 1f);
        Color brassTone = new Color(0.78f, 0.68f, 0.44f, 1f);
        Color darkInk = new Color(0.10f, 0.09f, 0.08f, 1f);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                bool isBorder = x < 4 || x >= size - 4 || y < 6 || y >= size - 4;
                if (isBorder)
                {
                    float grain = ((x * 13 + y * 29) % 7) * 0.008f;
                    tex.SetPixel(x, y, borderColor - new Color(grain, grain, grain, 0f));
                    continue;
                }

                float nx = (float)(x - 4) / (size - 8);
                float ny = (float)(y - 6) / (size - 10);

                float dx = nx - 0.5f;
                float dy = ny - 0.5f;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                Color px = Color.Lerp(bgMid, bgDark, Mathf.Clamp01(dist * 1.5f));

                if (ny > 0.14f && ny < 0.30f && nx > 0.24f && nx < 0.76f)
                {
                    px = darkInk;
                }
                else if (ny >= 0.30f && ny < 0.44f && nx > 0.30f && nx < 0.70f)
                {
                    px = brassTone;
                }

                if (ny >= 0.42f && ny < 0.50f && nx > 0.26f && nx < 0.62f)
                {
                    px = brassTone * 0.9f;
                }

                float handLine = 0.82f - (nx - 0.32f) * 0.55f;
                if (nx > 0.38f && ny > handLine - 0.14f && ny < handLine + 0.12f)
                {
                    px = handTone;
                }

                if (nx > 0.28f && nx <= 0.44f && ny > 0.46f && ny < 0.58f)
                {
                    px = handTone * 0.92f;
                }

                float filmNoise = (((x * 37 + y * 17) % 11) - 5) * 0.009f;
                px = new Color(
                    Mathf.Clamp01(px.r + filmNoise),
                    Mathf.Clamp01(px.g + filmNoise),
                    Mathf.Clamp01(px.b + filmNoise),
                    1f
                );

                tex.SetPixel(x, y, px);
            }
        }

        tex.Apply(updateMipmaps: false);
        return tex;
    }
}
