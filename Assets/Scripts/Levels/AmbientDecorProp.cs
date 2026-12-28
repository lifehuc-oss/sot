using UnityEngine;

/// <summary>
/// Наивный компонент декора кабинета (v1.0-before):
/// висит на каждом элементе реквизита/свече/книге и в собственном Update()
/// ищет менеджеры, инстанцирует r.material и реагирует на уровень огня/фазу.
/// </summary>
public class AmbientDecorProp : MonoBehaviour
{
    [Header("Prop Visual Reaction")]
    [SerializeField] private Color baseTint = Color.white;
    [SerializeField] private bool animateSway;
    [SerializeField] private float swayAmplitude = 0.015f;
    [SerializeField] private float swaySpeed = 2.2f;
    [SerializeField] private float phaseOffset;

    private Vector3 initialLocalPos;
    private Quaternion initialLocalRot;

    private void Start()
    {
        initialLocalPos = transform.localPosition;
        initialLocalRot = transform.localRotation;
        if (Mathf.Approximately(phaseOffset, 0f))
        {
            phaseOffset = (transform.position.x * 1.7f + transform.position.z * 2.3f);
        }
    }

    private void Update()
    {
        // Типичные ошибки прототипирования: FindFirstObjectByType + Camera.main + GetComponent + .material каждый кадр
        RoomStateManager rsm = FindFirstObjectByType<RoomStateManager>();
        FireController fc = FindFirstObjectByType<FireController>();
        Camera cam = Camera.main;

        float fireNorm = fc != null ? fc.FireNormalized : 0f;
        float desat = (rsm != null && (rsm.CurrentPhase == RoomPhase.Anhedonia || rsm.CurrentPhase == RoomPhase.Resolution)) ? 0.85f : 0f;

        float distFactor = 1f;
        if (cam != null)
        {
            float dist = Vector3.Distance(cam.transform.position, transform.position);
            distFactor = Mathf.Clamp01(1f - dist / 24f);
        }

        Renderer rend = GetComponent<Renderer>();
        if (rend != null)
        {
            // Прямое обращение к rend.material создаёт уникальный Material Instance на каждый объект и ломает SRP Batcher
            float flicker = 1f + Mathf.Sin(Time.time * 7.5f + phaseOffset) * 0.04f * fireNorm * distFactor;
            Color warmShift = Color.Lerp(baseTint, baseTint * new Color(1.06f, 0.96f, 0.90f, 1f), fireNorm * 0.35f) * flicker;
            warmShift.a = 1f;

            Material mat = rend.material;
            if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", warmShift);
            }

            if (mat.HasProperty("_Desaturation"))
            {
                mat.SetFloat("_Desaturation", desat);
            }
        }

        if (animateSway)
        {
            float s = Mathf.Sin(Time.time * swaySpeed + phaseOffset) * swayAmplitude * (1f + fireNorm);
            transform.localPosition = initialLocalPos + new Vector3(0f, s * 0.5f, 0f);
            transform.localRotation = initialLocalRot * Quaternion.Euler(0f, 0f, s * 35f);
        }
    }
}
