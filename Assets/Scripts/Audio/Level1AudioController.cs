using UnityEngine;

public class Level1AudioController : MonoBehaviour
{
    [Header("Level Event Sources")]
    [SerializeField] private RoomStateManager roomStateManager;
    [SerializeField] private FireController fireController;
    [SerializeField] private Telegraph telegraph;
    [SerializeField] private CarryController carryController;

    [Header("Audio Clips (Optional — Procedural Fallbacks Generated If Empty)")]
    [SerializeField] private AudioClip ambientPianoClip;
    [SerializeField] private AudioClip telegraphRingClip;
    [SerializeField] private AudioClip telegraphScreechClip;
    [SerializeField] private AudioClip fireLoopClip;
    [SerializeField] private AudioClip hobbyPleasantClip;
    [SerializeField] private AudioClip hobbyScrapeClip;
    [SerializeField] private AudioClip smashImpactClip;
    [SerializeField] private AudioClip waterDripClip;

    [Header("Volumes & Timing")]
    [SerializeField] private float ambientPianoVolume = 0.32f;
    [SerializeField] private float telegraphRingVolume = 0.55f;
    [SerializeField] private float telegraphScreechVolume = 0.42f;
    [SerializeField] private float maxFireVolume = 0.65f;
    [SerializeField] private float sfxVolume = 0.65f;
    [SerializeField] private float waterDripVolume = 0.45f;
    [SerializeField] private float waterDripMinInterval = 2.2f;
    [SerializeField] private float waterDripMaxInterval = 3.4f;

    private AudioSource ambientPianoSource;
    private AudioSource telegraphLoopSource;
    private AudioSource fireLoopSource;
    private AudioSource sfxSource;

    private RoomPhase currentPhase = RoomPhase.Balance;
    private float currentFireNormalized;
    private int lastPendingMessages;
    private bool isInAbsoluteSilence;
    private bool isWaterDripActive;
    private float waterDripTimer;
    private float balanceRingPulseTimer;

    private void Awake()
    {
        SetupAudioSources();
        EnsureProceduralFallbackClips();
    }

    private void OnEnable()
    {
        if (roomStateManager != null)
        {
            roomStateManager.OnPhaseChanged += HandlePhaseChanged;
            roomStateManager.OnResolutionSilenceStarted += HandleResolutionSilenceStarted;
            roomStateManager.OnResolutionSilenceEnded += HandleResolutionSilenceEnded;
        }

        if (fireController != null)
        {
            fireController.OnFireLevelChanged += HandleFireLevelChanged;
        }

        if (telegraph != null)
        {
            telegraph.OnPendingMessagesChanged += HandlePendingMessagesChanged;
            telegraph.OnRingingStateChanged += HandleRingingStateChanged;
            telegraph.OnMessageAnswered += HandleMessageAnswered;
            telegraph.OnTelegraphImpact += HandleTelegraphImpact;
        }

        if (carryController != null)
        {
            carryController.OnSmashWindUp += HandleSmashWindUp;
        }

        HobbyBase.OnAnyHobbyCompleted += HandleHobbyCompleted;
        HobbyBase.OnAnyHobbyBurnedOut += HandleHobbyBurnedOut;
    }

    private void OnDisable()
    {
        if (roomStateManager != null)
        {
            roomStateManager.OnPhaseChanged -= HandlePhaseChanged;
            roomStateManager.OnResolutionSilenceStarted -= HandleResolutionSilenceStarted;
            roomStateManager.OnResolutionSilenceEnded -= HandleResolutionSilenceEnded;
        }

        if (fireController != null)
        {
            fireController.OnFireLevelChanged -= HandleFireLevelChanged;
        }

        if (telegraph != null)
        {
            telegraph.OnPendingMessagesChanged -= HandlePendingMessagesChanged;
            telegraph.OnRingingStateChanged -= HandleRingingStateChanged;
            telegraph.OnMessageAnswered -= HandleMessageAnswered;
            telegraph.OnTelegraphImpact -= HandleTelegraphImpact;
        }

        if (carryController != null)
        {
            carryController.OnSmashWindUp -= HandleSmashWindUp;
        }

        HobbyBase.OnAnyHobbyCompleted -= HandleHobbyCompleted;
        HobbyBase.OnAnyHobbyBurnedOut -= HandleHobbyBurnedOut;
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

        UpdateFireAudio();
        UpdateAmbientPiano();
    }

    private void Update()
    {
        if (isInAbsoluteSilence)
        {
            return;
        }

        if (isWaterDripActive)
        {
            waterDripTimer -= Time.deltaTime;
            if (waterDripTimer <= 0f)
            {
                PlayOneShot(waterDripClip, waterDripVolume, Random.Range(0.92f, 1.08f));
                waterDripTimer = Random.Range(waterDripMinInterval, waterDripMaxInterval);
            }

            return;
        }

        // Повторяющийся ритмичный звон телеграфа, пока есть ожидающие сообщения в Balance/Escalation
        if (telegraph != null && telegraph.IsRinging && !telegraph.IsContinuousRinging && currentPhase != RoomPhase.Resolution)
        {
            balanceRingPulseTimer -= Time.deltaTime;
            if (balanceRingPulseTimer <= 0f)
            {
                float pitch = currentPhase == RoomPhase.Escalation ? 1.15f : 1.0f;
                float vol = currentPhase == RoomPhase.Escalation ? telegraphRingVolume * 1.15f : telegraphRingVolume;
                PlayOneShot(telegraphRingClip, vol, pitch);
                balanceRingPulseTimer = currentPhase == RoomPhase.Escalation ? 1.3f : 2.6f;
            }
        }
    }

    private void SetupAudioSources()
    {
        ambientPianoSource = gameObject.AddComponent<AudioSource>();
        ambientPianoSource.loop = true;
        ambientPianoSource.playOnAwake = false;
        ambientPianoSource.spatialBlend = 0f;

        telegraphLoopSource = gameObject.AddComponent<AudioSource>();
        telegraphLoopSource.loop = true;
        telegraphLoopSource.playOnAwake = false;
        telegraphLoopSource.spatialBlend = 0f;

        fireLoopSource = gameObject.AddComponent<AudioSource>();
        fireLoopSource.loop = true;
        fireLoopSource.playOnAwake = false;
        fireLoopSource.spatialBlend = 0f;

        sfxSource = gameObject.AddComponent<AudioSource>();
        sfxSource.loop = false;
        sfxSource.playOnAwake = false;
        sfxSource.spatialBlend = 0f;
    }

    private void HandlePhaseChanged(RoomPhase newPhase)
    {
        currentPhase = newPhase;

        if (newPhase == RoomPhase.Anhedonia && !isInAbsoluteSilence)
        {
            StartContinuousScreech();
        }
        else if (newPhase != RoomPhase.Anhedonia)
        {
            StopContinuousScreech();
        }

        if (newPhase != RoomPhase.Resolution)
        {
            isInAbsoluteSilence = false;
            isWaterDripActive = false;
        }

        UpdateFireAudio();
        UpdateAmbientPiano();
    }

    private void UpdateAmbientPiano()
    {
        if (ambientPianoSource == null || ambientPianoClip == null)
        {
            return;
        }

        bool shouldPlay = !isInAbsoluteSilence && (currentPhase == RoomPhase.Balance || currentPhase == RoomPhase.Escalation);
        if (!shouldPlay)
        {
            if (ambientPianoSource.isPlaying) ambientPianoSource.Stop();
            return;
        }

        if (ambientPianoSource.clip != ambientPianoClip)
        {
            ambientPianoSource.clip = ambientPianoClip;
        }

        ambientPianoSource.volume = currentPhase == RoomPhase.Escalation ? ambientPianoVolume * 0.85f : ambientPianoVolume;
        ambientPianoSource.pitch = currentPhase == RoomPhase.Escalation ? 0.96f : 1.0f;
        if (!ambientPianoSource.isPlaying)
        {
            ambientPianoSource.Play();
        }
    }

    private void HandleResolutionSilenceStarted()
    {
        // Абсолютная тишина на 3 секунды: мгновенно глушим звон и рёв огня
        isInAbsoluteSilence = true;
        isWaterDripActive = false;
        StopContinuousScreech();

        if (fireLoopSource != null && fireLoopSource.isPlaying)
        {
            fireLoopSource.Stop();
        }

        if (ambientPianoSource != null && ambientPianoSource.isPlaying)
        {
            ambientPianoSource.Stop();
        }
    }

    private void HandleResolutionSilenceEnded()
    {
        // После 3 секунд тишины — первый тихий звук капающей воды
        isInAbsoluteSilence = false;
        isWaterDripActive = true;
        PlayOneShot(waterDripClip, waterDripVolume, 1f);
        waterDripTimer = Random.Range(waterDripMinInterval, waterDripMaxInterval);
    }

    private void HandleFireLevelChanged(float fireLevel, float normalized)
    {
        currentFireNormalized = Mathf.Clamp01(normalized);
        UpdateFireAudio();
    }

    private void HandlePendingMessagesChanged(int count)
    {
        if (!isInAbsoluteSilence && count > lastPendingMessages && currentPhase != RoomPhase.Anhedonia)
        {
            float pitch = currentPhase == RoomPhase.Escalation ? 1.18f : 1.0f;
            PlayOneShot(telegraphRingClip, telegraphRingVolume, pitch);
            balanceRingPulseTimer = currentPhase == RoomPhase.Escalation ? 1.3f : 2.6f;
        }

        lastPendingMessages = count;
    }

    private void HandleRingingStateChanged(bool isRinging)
    {
        if (!isRinging)
        {
            StopContinuousScreech();
        }
        else if (currentPhase == RoomPhase.Anhedonia && !isInAbsoluteSilence)
        {
            StartContinuousScreech();
        }
    }

    private void HandleMessageAnswered()
    {
        if (!isInAbsoluteSilence)
        {
            PlayOneShot(telegraphRingClip, telegraphRingVolume * 0.65f, 1.35f);
        }
    }

    private void HandleTelegraphImpact()
    {
        StopContinuousScreech();
        if (fireLoopSource != null && fireLoopSource.isPlaying)
        {
            fireLoopSource.Stop();
        }

        PlayOneShot(smashImpactClip, 0.9f, 1f);
    }

    private void HandleSmashWindUp()
    {
        // Тихий сухой звук замаха перед ударом
        PlayOneShot(hobbyScrapeClip, 0.25f, 0.7f);
    }

    private void HandleHobbyCompleted(HobbyBase hobby)
    {
        if (!isInAbsoluteSilence)
        {
            PlayOneShot(hobbyPleasantClip, sfxVolume, Random.Range(0.95f, 1.05f));
        }
    }

    private void HandleHobbyBurnedOut(HobbyBase hobby)
    {
        if (!isInAbsoluteSilence)
        {
            PlayOneShot(hobbyScrapeClip, sfxVolume * 0.8f, Random.Range(0.85f, 1.0f));
        }
    }

    private void StartContinuousScreech()
    {
        if (telegraphLoopSource == null || telegraphScreechClip == null)
        {
            return;
        }

        if (telegraphLoopSource.clip != telegraphScreechClip)
        {
            telegraphLoopSource.clip = telegraphScreechClip;
        }

        telegraphLoopSource.volume = telegraphScreechVolume;
        if (!telegraphLoopSource.isPlaying)
        {
            telegraphLoopSource.Play();
        }
    }

    private void StopContinuousScreech()
    {
        if (telegraphLoopSource != null && telegraphLoopSource.isPlaying)
        {
            telegraphLoopSource.Stop();
        }
    }

    private void UpdateFireAudio()
    {
        if (fireLoopSource == null || fireLoopClip == null)
        {
            return;
        }

        if (isInAbsoluteSilence || currentPhase == RoomPhase.Resolution || currentFireNormalized <= 0.01f)
        {
            if (fireLoopSource.isPlaying)
            {
                fireLoopSource.Stop();
            }

            return;
        }

        if (fireLoopSource.clip != fireLoopClip)
        {
            fireLoopSource.clip = fireLoopClip;
        }

        float phaseGain = currentPhase == RoomPhase.Anhedonia ? 1.2f : (currentPhase == RoomPhase.Escalation ? 1.0f : 0.45f);
        fireLoopSource.volume = Mathf.Clamp01(currentFireNormalized * maxFireVolume * phaseGain);
        fireLoopSource.pitch = Mathf.Lerp(0.85f, 1.15f, currentFireNormalized);

        if (!fireLoopSource.isPlaying)
        {
            fireLoopSource.Play();
        }
    }

    private void PlayOneShot(AudioClip clip, float volume, float pitch)
    {
        if (sfxSource == null || clip == null)
        {
            return;
        }

        sfxSource.pitch = pitch;
        sfxSource.PlayOneShot(clip, Mathf.Clamp01(volume));
    }

    private void EnsureProceduralFallbackClips()
    {
        const int sampleRate = 22050;

        if (telegraphRingClip == null)
        {
            telegraphRingClip = CreateToneClip("Procedural_TelegraphRing", sampleRate, 0.24f, (t, dur) =>
            {
                float env = Mathf.Exp(-t * 14f);
                float tone = Mathf.Sin(2f * Mathf.PI * 880f * t) * 0.65f +
                             Mathf.Sin(2f * Mathf.PI * 1320f * t) * 0.35f;
                return tone * env * 0.6f;
            });
        }

        if (telegraphScreechClip == null)
        {
            telegraphScreechClip = CreateToneClip("Procedural_TelegraphScreech", sampleRate, 1.0f, (t, dur) =>
            {
                float mod = 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * 14f * t);
                float s = Mathf.Sin(2f * Mathf.PI * 1860f * t) * 0.45f +
                          Mathf.Sin(2f * Mathf.PI * 1925f * t) * 0.35f +
                          Mathf.Sin(2f * Mathf.PI * 2940f * t) * 0.20f;
                return s * mod * 0.35f;
            });
        }

        if (fireLoopClip == null)
        {
            int samples = sampleRate * 2;
            float[] data = new float[samples];
            float lp = 0f;
            System.Random rng = new System.Random(42);
            for (int i = 0; i < samples; i++)
            {
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.92f + white * 0.08f;
                float crackle = rng.NextDouble() < 0.0025 ? (float)(rng.NextDouble() * 0.75 - 0.375) : 0f;
                data[i] = Mathf.Clamp(lp * 2.4f + crackle, -0.9f, 0.9f) * 0.65f;
            }
            fireLoopClip = AudioClip.Create("Procedural_FireLoop", samples, 1, sampleRate, false);
            fireLoopClip.SetData(data, 0);
        }

        if (hobbyPleasantClip == null)
        {
            hobbyPleasantClip = CreateToneClip("Procedural_HobbyPleasant", sampleRate, 0.38f, (t, dur) =>
            {
                float env = Mathf.Exp(-t * 7.5f);
                float c5 = Mathf.Sin(2f * Mathf.PI * 523.25f * t);
                float e5 = Mathf.Sin(2f * Mathf.PI * 659.25f * t);
                float g5 = Mathf.Sin(2f * Mathf.PI * 783.99f * t);
                return (c5 * 0.45f + e5 * 0.35f + g5 * 0.20f) * env * 0.55f;
            });
        }

        if (hobbyScrapeClip == null)
        {
            int samples = Mathf.RoundToInt(sampleRate * 0.28f);
            float[] data = new float[samples];
            float prev = 0f;
            System.Random rng = new System.Random(108);
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                float env = Mathf.Sin(Mathf.PI * (t / 0.28f));
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                float hp = white - prev * 0.85f;
                prev = white;
                data[i] = Mathf.Clamp(hp, -1f, 1f) * env * 0.35f;
            }
            hobbyScrapeClip = AudioClip.Create("Procedural_HobbyScrape", samples, 1, sampleRate, false);
            hobbyScrapeClip.SetData(data, 0);
        }

        if (smashImpactClip == null)
        {
            int samples = Mathf.RoundToInt(sampleRate * 0.50f);
            float[] data = new float[samples];
            System.Random rng = new System.Random(777);
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                float thump = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(140f, 38f, Mathf.Clamp01(t * 5f)) * t) * Mathf.Exp(-t * 10f);
                float crunch = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 14f) * 0.7f;
                float metal = Mathf.Sin(2f * Mathf.PI * 1140f * t) * Mathf.Exp(-t * 18f) * 0.25f;
                data[i] = Mathf.Clamp(thump * 0.85f + crunch + metal, -0.95f, 0.95f);
            }
            smashImpactClip = AudioClip.Create("Procedural_SmashImpact", samples, 1, sampleRate, false);
            smashImpactClip.SetData(data, 0);
        }

        if (waterDripClip == null)
        {
            waterDripClip = CreateToneClip("Procedural_WaterDrip", sampleRate, 0.16f, (t, dur) =>
            {
                float norm = t / dur;
                float freq = Mathf.Lerp(640f, 1480f, norm * norm);
                float env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(norm * 1.4f)) * Mathf.Exp(-t * 22f);
                return Mathf.Sin(2f * Mathf.PI * freq * t) * env * 0.85f;
            });
        }
    }

    private static AudioClip CreateToneClip(string clipName, int sampleRate, float duration, System.Func<float, float, float> sampleFunc)
    {
        int samples = Mathf.Max(1, Mathf.RoundToInt(sampleRate * duration));
        float[] data = new float[samples];
        for (int i = 0; i < samples; i++)
        {
            float t = (float)i / sampleRate;
            data[i] = Mathf.Clamp(sampleFunc(t, duration), -0.95f, 0.95f);
        }

        AudioClip clip = AudioClip.Create(clipName, samples, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
