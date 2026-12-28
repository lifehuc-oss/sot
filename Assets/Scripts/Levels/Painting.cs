using UnityEngine;

public class Painting : HobbyBase
{
    private static readonly int BaseMapPropertyId = Shader.PropertyToID("_BaseMap");

    [Header("Painting Settings")]
    [SerializeField] private MeshRenderer canvasRenderer;
    [SerializeField] private int balanceStrokesRequired = 3;
    [SerializeField] private int escalationMidStrokesRequired = 10;
    [SerializeField] private int escalationHardStrokesRequired = 20;
    [SerializeField] private float strokeFireRelief = 2f;
    [SerializeField] private int canvasResolution = 64;

    private static readonly Color[] WarmPalette =
    {
        new Color(0.86f, 0.45f, 0.22f, 1f),
        new Color(0.28f, 0.56f, 0.34f, 1f),
        new Color(0.92f, 0.72f, 0.26f, 1f),
        new Color(0.32f, 0.48f, 0.72f, 1f),
        new Color(0.76f, 0.28f, 0.30f, 1f)
    };

    private static readonly Color[] DirtyGreyPalette =
    {
        new Color(0.34f, 0.34f, 0.34f, 1f),
        new Color(0.24f, 0.25f, 0.25f, 1f),
        new Color(0.45f, 0.44f, 0.43f, 1f)
    };

    private Texture2D runtimeCanvasTexture;
    private MaterialPropertyBlock canvasPropertyBlock;
    private int currentStrokeCount;
    private int totalStrokesDrawn;

    protected override void Awake()
    {
        base.Awake();
        InitializeCanvasTexture();
    }

    private void OnDestroy()
    {
        if (runtimeCanvasTexture != null)
        {
            Destroy(runtimeCanvasTexture);
        }
    }

    public override string GetInteractionText()
    {
        if (IsBurnedOut)
        {
            return "Серая треснувшая картина (не помогает)";
        }

        if (CurrentPhase == RoomPhase.Resolution)
        {
            return "Выцветшая картина";
        }

        int required = GetRequiredStrokes();
        return "Рисовать на холсте (" + currentStrokeCount + "/" + required + ")";
    }

    public override void Interact()
    {
        if (CurrentPhase == RoomPhase.Resolution)
        {
            RaiseNarrative("Холст выцвел. Краски высохли.");
            return;
        }

        if (CurrentPhase == RoomPhase.Anhedonia)
        {
            PaintStroke(dirtyGrey: true);
            DrawCrackLine();
            TriggerAnhedoniaBurnout("Кисть оставляет лишь серые грязные мазки... Больше не приносит радости.");
            return;
        }

        PaintStroke(dirtyGrey: false);
        currentStrokeCount++;

        int required = GetRequiredStrokes();
        if (currentStrokeCount >= required)
        {
            currentStrokeCount = 0;
            CompleteHobbyAction("Тёплые краски на холсте притупляют тревогу.");
        }
        else
        {
            ReduceFireStep(strokeFireRelief);
        }
    }

    protected override void OnPhaseChanged(RoomPhase newPhase)
    {
        int required = GetRequiredStrokes();
        if (currentStrokeCount >= required)
        {
            currentStrokeCount = Mathf.Max(0, required - 1);
        }
    }

    private int GetRequiredStrokes()
    {
        switch (DifficultyStage)
        {
            case 0:
                return balanceStrokesRequired;
            case 1:
                return escalationMidStrokesRequired;
            default:
                return escalationHardStrokesRequired;
        }
    }

    private void InitializeCanvasTexture()
    {
        if (canvasRenderer == null)
        {
            return;
        }

        int size = Mathf.Clamp(canvasResolution, 32, 128);
        runtimeCanvasTexture = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            name = "Painting_RuntimeCanvas"
        };

        Color baseCanvasColor = new Color(0.92f, 0.87f, 0.77f, 1f);
        Color[] pixels = new Color[size * size];
        for (int i = 0; i < pixels.Length; i++)
        {
            pixels[i] = baseCanvasColor;
        }

        runtimeCanvasTexture.SetPixels(pixels);
        runtimeCanvasTexture.Apply(updateMipmaps: false);

        canvasPropertyBlock = new MaterialPropertyBlock();
        canvasRenderer.GetPropertyBlock(canvasPropertyBlock);
        canvasPropertyBlock.SetTexture(BaseMapPropertyId, runtimeCanvasTexture);
        canvasRenderer.SetPropertyBlock(canvasPropertyBlock);
    }

    private void PaintStroke(bool dirtyGrey)
    {
        if (runtimeCanvasTexture == null)
        {
            return;
        }

        int size = runtimeCanvasTexture.width;
        Color[] palette = dirtyGrey ? DirtyGreyPalette : WarmPalette;
        Color strokeColor = palette[totalStrokesDrawn % palette.Length];
        totalStrokesDrawn++;

        int startX = Random.Range(4, size - 12);
        int startY = Random.Range(4, size - 12);
        int length = Random.Range(size / 4, size / 2);
        int thickness = dirtyGrey ? 4 : 3;
        float dirX = Random.Range(-1f, 1f);
        float dirY = Random.Range(-1f, 1f);
        Vector2 dir = new Vector2(dirX, dirY).sqrMagnitude > 0.01f
            ? new Vector2(dirX, dirY).normalized
            : Vector2.right;

        for (int step = 0; step < length; step++)
        {
            int cx = Mathf.Clamp(Mathf.RoundToInt(startX + dir.x * step), 1, size - 2);
            int cy = Mathf.Clamp(Mathf.RoundToInt(startY + dir.y * step), 1, size - 2);

            for (int ox = -thickness / 2; ox <= thickness / 2; ox++)
            {
                for (int oy = -thickness / 2; oy <= thickness / 2; oy++)
                {
                    int px = Mathf.Clamp(cx + ox, 0, size - 1);
                    int py = Mathf.Clamp(cy + oy, 0, size - 1);
                    runtimeCanvasTexture.SetPixel(px, py, strokeColor);
                }
            }
        }

        runtimeCanvasTexture.Apply(updateMipmaps: false);
    }

    private void DrawCrackLine()
    {
        if (runtimeCanvasTexture == null)
        {
            return;
        }

        int size = runtimeCanvasTexture.width;
        Color crackColor = new Color(0.10f, 0.10f, 0.10f, 1f);
        int x = Random.Range(size / 4, (size * 3) / 4);

        for (int y = 2; y < size - 2; y++)
        {
            x = Mathf.Clamp(x + Random.Range(-1, 2), 1, size - 2);
            runtimeCanvasTexture.SetPixel(x, y, crackColor);
        }

        runtimeCanvasTexture.Apply(updateMipmaps: false);
    }
}
