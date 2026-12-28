using System;
using System.Collections;
using UnityEngine;

public class CarryController : MonoBehaviour
{
    [Header("Hold Point (Child of Player Camera)")]
    [SerializeField] private Transform holdPoint;

    [Header("Smash Animation Timing")]
    [SerializeField] private float windUpDuration = 0.22f;
    [SerializeField] private float strikeDuration = 0.11f;
    [SerializeField] private float recoverDuration = 0.20f;

    private Vector3 defaultHoldLocalPos;
    private Quaternion defaultHoldLocalRot;
    private Coroutine smashCoroutine;

    public HeavyObject CurrentCarriedObject { get; private set; }
    public bool IsCarryingHeavyObject => CurrentCarriedObject != null;
    public bool IsSmashing { get; private set; }

    public event Action<HeavyObject> OnObjectPickedUp;
    public event Action<HeavyObject> OnObjectReleased;
    public event Action OnSmashWindUp;
    public event Action OnSmashImpact;

    private void Awake()
    {
        if (holdPoint != null)
        {
            defaultHoldLocalPos = holdPoint.localPosition;
            defaultHoldLocalRot = holdPoint.localRotation;
        }
    }

    public bool PickUp(HeavyObject heavyObject)
    {
        if (heavyObject == null || IsCarryingHeavyObject || IsSmashing)
        {
            return false;
        }

        if (holdPoint == null)
        {
            Debug.LogWarning("CarryController: HoldPoint не назначен!", this);
            return false;
        }

        CurrentCarriedObject = heavyObject;
        heavyObject.AttachToHoldPoint(holdPoint);
        OnObjectPickedUp?.Invoke(heavyObject);
        return true;
    }

    public void PlaySmashAnimation(Action onImpact)
    {
        if (IsSmashing)
        {
            return;
        }

        if (holdPoint == null)
        {
            onImpact?.Invoke();
            OnSmashImpact?.Invoke();
            ClearCarriedObject();
            return;
        }

        smashCoroutine = StartCoroutine(SmashRoutine(onImpact));
    }

    public void ClearCarriedObject()
    {
        if (CurrentCarriedObject == null)
        {
            return;
        }

        HeavyObject released = CurrentCarriedObject;
        CurrentCarriedObject = null;
        released.HideAfterUse();
        OnObjectReleased?.Invoke(released);
    }

    private IEnumerator SmashRoutine(Action onImpact)
    {
        IsSmashing = true;
        OnSmashWindUp?.Invoke();

        Vector3 windUpPos = defaultHoldLocalPos + new Vector3(0.08f, 0.26f, -0.14f);
        Quaternion windUpRot = defaultHoldLocalRot * Quaternion.Euler(-48f, -12f, 18f);

        Vector3 strikePos = defaultHoldLocalPos + new Vector3(-0.18f, -0.16f, 0.34f);
        Quaternion strikeRot = defaultHoldLocalRot * Quaternion.Euler(58f, 14f, -24f);

        // 1. Замах
        float t = 0f;
        while (t < windUpDuration)
        {
            t += Time.deltaTime;
            float k = windUpDuration > 0f ? Mathf.Clamp01(t / windUpDuration) : 1f;
            float ease = 1f - (1f - k) * (1f - k);
            holdPoint.localPosition = Vector3.Lerp(defaultHoldLocalPos, windUpPos, ease);
            holdPoint.localRotation = Quaternion.Slerp(defaultHoldLocalRot, windUpRot, ease);
            yield return null;
        }

        // 2. Резкий удар вперёд
        t = 0f;
        while (t < strikeDuration)
        {
            t += Time.deltaTime;
            float k = strikeDuration > 0f ? Mathf.Clamp01(t / strikeDuration) : 1f;
            float ease = k * k;
            holdPoint.localPosition = Vector3.Lerp(windUpPos, strikePos, ease);
            holdPoint.localRotation = Quaternion.Slerp(windUpRot, strikeRot, ease);
            yield return null;
        }

        // 3. Момент удара
        OnSmashImpact?.Invoke();
        onImpact?.Invoke();
        ClearCarriedObject();

        // 4. Возврат точки удержания
        t = 0f;
        while (t < recoverDuration)
        {
            t += Time.deltaTime;
            float k = recoverDuration > 0f ? Mathf.Clamp01(t / recoverDuration) : 1f;
            holdPoint.localPosition = Vector3.Lerp(strikePos, defaultHoldLocalPos, k);
            holdPoint.localRotation = Quaternion.Slerp(strikeRot, defaultHoldLocalRot, k);
            yield return null;
        }

        holdPoint.localPosition = defaultHoldLocalPos;
        holdPoint.localRotation = defaultHoldLocalRot;
        IsSmashing = false;
        smashCoroutine = null;
    }
}
