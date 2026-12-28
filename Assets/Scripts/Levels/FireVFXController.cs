using UnityEngine;

public class FireVFXController : MonoBehaviour
{
    private static readonly int BaseColorPropertyId = Shader.PropertyToID("_BaseColor");

    [Header("References")]
    [SerializeField] private FireController fireController;
    [SerializeField] private RoomStateManager roomStateManager;
    [SerializeField] private ParticleSystem windowFireParticles;
    [SerializeField] private ParticleSystem[] roomFireParticles;
    [SerializeField] private Light firePointLight;
    [SerializeField] private MeshRenderer windowBackdropRenderer;

    [Header("Visual Tuning")]
    [SerializeField] private float maxPointLightIntensity = 6.5f;
    [SerializeField] private float flickerSpeed = 14f;
    [SerializeField] private float flickerAmount = 0.22f;
    [SerializeField] private float windowFireMaxRate = 28f;
    [SerializeField] private float roomFireMaxRate = 24f;

    [SerializeField] private Color calmSkyColor = new Color(0.32f, 0.44f, 0.56f, 1f);
    [SerializeField] private Color fireSkyColor = new Color(0.88f, 0.28f, 0.10f, 1f);
    [SerializeField] private Color resolutionSkyColor = new Color(0.38f, 0.39f, 0.41f, 1f);

    private RoomPhase currentPhase = RoomPhase.Balance;
    private float currentFireNormalized;
    private MaterialPropertyBlock windowPropBlock;

    private void Awake()
    {
        windowPropBlock = new MaterialPropertyBlock();
    }

    private void OnEnable()
    {
        if (fireController != null)
        {
            fireController.OnFireLevelChanged += HandleFireLevelChanged;
        }

        if (roomStateManager != null)
        {
            roomStateManager.OnPhaseChanged += HandlePhaseChanged;
        }
    }

    private void OnDisable()
    {
        if (fireController != null)
        {
            fireController.OnFireLevelChanged -= HandleFireLevelChanged;
        }

        if (roomStateManager != null)
        {
            roomStateManager.OnPhaseChanged -= HandlePhaseChanged;
        }
    }

    private void Start()
    {
        if (roomStateManager != null)
        {
            currentPhase = roomStateManager.CurrentPhase;
        }

        if (fireController != null)
        {
            currentFireNormalized = fireController.FireNormalized;
        }

        ApplyParticleAndWindowState();
    }

    private void Update()
    {
        UpdateFlickerLight();
    }

    private void HandleFireLevelChanged(float fireLevel, float normalized)
    {
        currentFireNormalized = Mathf.Clamp01(normalized);
        ApplyParticleAndWindowState();
    }

    private void HandlePhaseChanged(RoomPhase newPhase)
    {
        currentPhase = newPhase;
        ApplyParticleAndWindowState();
    }

    private void ApplyParticleAndWindowState()
    {
        bool allowWindowFire = currentPhase != RoomPhase.Resolution && currentFireNormalized > 0.01f;
        float windowRate = allowWindowFire
            ? Mathf.Lerp(4f, windowFireMaxRate, currentFireNormalized)
            : 0f;

        SetParticleRate(windowFireParticles, windowRate);

        bool allowRoomFire = (currentPhase == RoomPhase.Escalation || currentPhase == RoomPhase.Anhedonia) &&
                             currentFireNormalized > 0.02f;

        float phaseBoost = currentPhase == RoomPhase.Anhedonia ? 1.35f : 1f;
        float roomRate = allowRoomFire
            ? Mathf.Lerp(5f, roomFireMaxRate * phaseBoost, currentFireNormalized)
            : 0f;

        if (roomFireParticles != null)
        {
            for (int i = 0; i < roomFireParticles.Length; i++)
            {
                SetParticleRate(roomFireParticles[i], roomRate);
            }
        }

        if (windowBackdropRenderer != null)
        {
            Color targetSky = currentPhase == RoomPhase.Resolution
                ? resolutionSkyColor
                : Color.Lerp(calmSkyColor, fireSkyColor, Mathf.Clamp01(currentFireNormalized * 1.35f));

            windowBackdropRenderer.GetPropertyBlock(windowPropBlock);
            windowPropBlock.SetColor(BaseColorPropertyId, targetSky);
            windowBackdropRenderer.SetPropertyBlock(windowPropBlock);
        }
    }

    private void UpdateFlickerLight()
    {
        if (firePointLight == null)
        {
            return;
        }

        if (currentFireNormalized <= 0.005f)
        {
            firePointLight.intensity = 0f;
            return;
        }

        float phaseMultiplier = currentPhase == RoomPhase.Balance ? 0.45f : 1f;
        float baseIntensity = currentFireNormalized * maxPointLightIntensity * phaseMultiplier;
        float noise = Mathf.PerlinNoise(Time.time * flickerSpeed, 0.37f) * 2f - 1f;
        firePointLight.intensity = Mathf.Max(0f, baseIntensity * (1f + noise * flickerAmount));
    }

    private static void SetParticleRate(ParticleSystem ps, float rate)
    {
        if (ps == null)
        {
            return;
        }

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = rate;

        if (rate > 0f)
        {
            if (!ps.isPlaying)
            {
                ps.Play();
            }
        }
        else if (ps.isPlaying)
        {
            ps.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmitting);
        }
    }
}
