using UnityEngine;

/// <summary>
/// Оптимизированный маркер декора кабинета:
/// больше не имеет собственного Update(), не ищет менеджеры и не инстанцирует материалы.
/// Всем декором управляет единый AmbientDecorManager.
/// </summary>
public class AmbientDecorProp : MonoBehaviour
{
    [Header("Prop Visual Reaction")]
    [SerializeField] private Color baseTint = Color.white;
    [SerializeField] private bool animateSway;
    [SerializeField] private float swayAmplitude = 0.015f;
    [SerializeField] private float swaySpeed = 2.2f;
    [SerializeField] private float phaseOffset;

    public Color BaseTint => baseTint;
    public bool AnimateSway => animateSway;
    public float SwayAmplitude => swayAmplitude;
    public float SwaySpeed => swaySpeed;
    public float PhaseOffset => phaseOffset;
}
