using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Единый менеджер декора кабинета (заменяет 278 отдельных Update() на один плоский цикл):
/// - обновляет только 30 анимируемых объектов (свечи и листки);
/// - применяет _Desaturation через MaterialPropertyBlock ТОЛЬКО при смене фазы (не ломая SRP Batcher).
/// </summary>
public class AmbientDecorManager : MonoBehaviour
{
    private static readonly int DesaturationPropertyId = Shader.PropertyToID("_Desaturation");

    [SerializeField] private RoomStateManager roomStateManager;
    [SerializeField] private FireController fireController;
    [SerializeField] private Transform decorRoot;

    private struct SwayEntry
    {
        public Transform Target;
        public Vector3 InitialPos;
        public Quaternion InitialRot;
        public float Amplitude;
        public float Speed;
        public float PhaseOffset;
    }

    private SwayEntry[] swayEntries;
    private Renderer[] desaturatableRenderers;
    private MaterialPropertyBlock propBlock;
    private float currentFireNorm;
    private float appliedDesaturation = -1f;

    private void Awake()
    {
        propBlock = new MaterialPropertyBlock();

        if (roomStateManager == null) roomStateManager = FindFirstObjectByType<RoomStateManager>();
        if (fireController == null) fireController = FindFirstObjectByType<FireController>();

        CacheDecorProps();
    }

    private void OnEnable()
    {
        if (roomStateManager != null)
        {
            roomStateManager.OnPhaseChanged += HandlePhaseChanged;
        }

        if (fireController != null)
        {
            fireController.OnFireLevelChanged += HandleFireChanged;
        }
    }

    private void OnDisable()
    {
        if (roomStateManager != null)
        {
            roomStateManager.OnPhaseChanged -= HandlePhaseChanged;
        }

        if (fireController != null)
        {
            fireController.OnFireLevelChanged -= HandleFireChanged;
        }
    }

    private void Start()
    {
        if (fireController != null)
        {
            currentFireNorm = fireController.FireNormalized;
        }

        if (roomStateManager != null)
        {
            HandlePhaseChanged(roomStateManager.CurrentPhase);
        }
    }

    private void Update()
    {
        if (swayEntries == null || swayEntries.Length == 0)
        {
            return;
        }

        float time = Time.time;
        float fireMult = 1f + currentFireNorm;

        for (int i = 0; i < swayEntries.Length; i++)
        {
            ref SwayEntry e = ref swayEntries[i];
            if (e.Target == null)
            {
                continue;
            }

            float s = Mathf.Sin(time * e.Speed + e.PhaseOffset) * e.Amplitude * fireMult;
            e.Target.localPosition = new Vector3(e.InitialPos.x, e.InitialPos.y + s * 0.5f, e.InitialPos.z);
            e.Target.localRotation = e.InitialRot * Quaternion.Euler(0f, 0f, s * 35f);
        }
    }

    private void CacheDecorProps()
    {
        AmbientDecorProp[] props = decorRoot != null
            ? decorRoot.GetComponentsInChildren<AmbientDecorProp>(true)
            : FindObjectsByType<AmbientDecorProp>(FindObjectsSortMode.None);

        List<SwayEntry> swayList = new List<SwayEntry>(32);
        List<Renderer> rendList = new List<Renderer>(props.Length);

        for (int i = 0; i < props.Length; i++)
        {
            AmbientDecorProp p = props[i];
            if (p == null) continue;

            if (p.AnimateSway)
            {
                float phase = Mathf.Approximately(p.PhaseOffset, 0f)
                    ? (p.transform.position.x * 1.7f + p.transform.position.z * 2.3f)
                    : p.PhaseOffset;

                swayList.Add(new SwayEntry
                {
                    Target = p.transform,
                    InitialPos = p.transform.localPosition,
                    InitialRot = p.transform.localRotation,
                    Amplitude = p.SwayAmplitude,
                    Speed = p.SwaySpeed,
                    PhaseOffset = phase
                });
            }

            Renderer r = p.GetComponent<Renderer>();
            if (r != null)
            {
                rendList.Add(r);
            }
        }

        swayEntries = swayList.ToArray();
        desaturatableRenderers = rendList.ToArray();
    }

    private void HandleFireChanged(float fireLevel, float normalized)
    {
        currentFireNorm = normalized;
    }

    private void HandlePhaseChanged(RoomPhase newPhase)
    {
        float targetDesat = (newPhase == RoomPhase.Anhedonia || newPhase == RoomPhase.Resolution) ? 0.85f : 0f;
        if (Mathf.Approximately(targetDesat, appliedDesaturation))
        {
            return;
        }

        appliedDesaturation = targetDesat;
        if (desaturatableRenderers == null || targetDesat <= 0.001f)
        {
            // В Balance/Escalation не создаём PropertyBlock вообще, чтобы SRP Batcher работал на 100%
            if (desaturatableRenderers != null)
            {
                for (int i = 0; i < desaturatableRenderers.Length; i++)
                {
                    if (desaturatableRenderers[i] != null)
                    {
                        desaturatableRenderers[i].SetPropertyBlock(null);
                    }
                }
            }

            return;
        }

        for (int i = 0; i < desaturatableRenderers.Length; i++)
        {
            Renderer r = desaturatableRenderers[i];
            if (r == null) continue;
            r.GetPropertyBlock(propBlock);
            propBlock.SetFloat(DesaturationPropertyId, targetDesat);
            r.SetPropertyBlock(propBlock);
        }
    }
}
