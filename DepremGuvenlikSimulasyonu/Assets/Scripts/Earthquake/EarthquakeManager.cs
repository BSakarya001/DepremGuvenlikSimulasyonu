using System;
using UnityEngine;
using DepremSimulasyonu.Interaction;
using DepremSimulasyonu.Player;

namespace DepremSimulasyonu.Earthquake
{
    /// <summary>
    /// Deprem simülasyonunun merkezi aşama (Preparation -> Shaking -> Evacuation -> Completed),
    /// fiziksel sarsıntı döngüsü, prosedürel ses ve olay (event) yöneticisi.
    /// </summary>
    public class EarthquakeManager : MonoBehaviour
    {
        public static EarthquakeManager Instance { get; private set; }

        [Header("Senaryo ve Zamanlama")]
        [SerializeField] private float shakingDuration = 20.0f;

        [Header("Otomatik Deprem Başlangıcı")]
        [SerializeField] private bool enableAutoStart = true;
        [SerializeField] private float autoStartMinDelaySeconds = 60.0f;
        [SerializeField] private float autoStartMaxDelaySeconds = 120.0f;

        [Header("Geliştirici Test Tuşları")]
        [SerializeField] private bool enableDeveloperHotkeys = true;
        [SerializeField] private KeyCode triggerEarthquakeKey = KeyCode.F6;
        [SerializeField] private KeyCode resetScenarioKey = KeyCode.F7;

        [Header("Hafif Prosedürel Ses Ayarları")]
        [SerializeField] private bool enableProceduralAudio = true;
        [SerializeField, Range(0f, 1f)] private float maxRumbleVolume = 0.42f;
        [SerializeField, Range(0f, 1f)] private float maxImpactVolume = 0.55f;

        public event Action<EarthquakePhase> OnPhaseChanged;
        public event Action OnEarthquakeStarted;
        public event Action OnEarthquakeEnded;
        public event Action OnEvacuationCompleted;
        public event Action OnScenarioReset;
        public event Action OnWorldResetForStageTransition;

        private EarthquakePhase currentPhase = EarthquakePhase.Preparation;
        private float elapsedShakeTime;
        private float currentIntensity;
        private float preparationElapsedTime;
        private float scheduledAutoStartDelay;
        private bool hasEarthquakeOccurredThisScenario;

        private EarthquakePhysicsBody[] physicsBodies;
        private SecurableObject[] securableObjects;
        private EarthquakeKitInteractable[] earthquakeKits;
        private ExitObstacleInteractable[] exitObstacles;
        private DoorInteractable[] allDoors;
        private DoorInteractable mainExitDoor;
        private PlayerController playerController;
        private EarthquakeCameraShake cameraShake;

        private AudioSource rumbleSource;
        private AudioSource impactSource;
        private AudioClip rumbleClip;
        private AudioClip impactClip;

        public EarthquakePhase CurrentPhase => currentPhase;
        public float ShakingDuration => shakingDuration;
        public float ElapsedShakeTime => elapsedShakeTime;
        public float RemainingShakeTime => currentPhase == EarthquakePhase.Shaking
            ? Mathf.Max(0f, shakingDuration - elapsedShakeTime)
            : 0f;
        public float CurrentIntensity => currentIntensity;
        public bool EnableAutoStart => enableAutoStart;
        public bool EnableDeveloperHotkeys => enableDeveloperHotkeys;
        public KeyCode TriggerEarthquakeKey => triggerEarthquakeKey;
        public KeyCode ResetScenarioKey => resetScenarioKey;

        public int TotalSecurableCount => securableObjects != null ? securableObjects.Length : 0;
        public int SecuredObjectCount
        {
            get
            {
                if (securableObjects == null) return 0;
                int count = 0;
                for (int i = 0; i < securableObjects.Length; i++)
                {
                    if (securableObjects[i] != null && securableObjects[i].IsSecured)
                    {
                        count++;
                    }
                }
                return count;
            }
        }

        public EarthquakePhysicsBody[] PhysicsBodies => physicsBodies;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            currentPhase = EarthquakePhase.Preparation;
            elapsedShakeTime = 0f;
            currentIntensity = 0f;

            if (enableProceduralAudio)
            {
                InitializeProceduralAudio();
            }
        }

        private void Start()
        {
            CacheSceneReferences();
            ApplyDoorStateForPhase(currentPhase);
            ScheduleNextAutoStart();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            if (rumbleClip != null)
            {
                Destroy(rumbleClip);
                rumbleClip = null;
            }

            if (impactClip != null)
            {
                Destroy(impactClip);
                impactClip = null;
            }
        }

        private void CacheSceneReferences()
        {
            physicsBodies = FindObjectsOfType<EarthquakePhysicsBody>();
            securableObjects = FindObjectsOfType<SecurableObject>();
            earthquakeKits = FindObjectsOfType<EarthquakeKitInteractable>();
            exitObstacles = FindObjectsOfType<ExitObstacleInteractable>();
            playerController = FindObjectOfType<PlayerController>();
            cameraShake = FindObjectOfType<EarthquakeCameraShake>();

            allDoors = FindObjectsOfType<DoorInteractable>();
            mainExitDoor = null;
            for (int i = 0; i < allDoors.Length; i++)
            {
                if (allDoors[i] != null && allDoors[i].IsMainExitDoor)
                {
                    mainExitDoor = allDoors[i];
                    break;
                }
            }
        }

        private void Update()
        {
            if (enableDeveloperHotkeys)
            {
                if (Input.GetKeyDown(triggerEarthquakeKey))
                {
                    StartEarthquake();
                }
                else if (Input.GetKeyDown(resetScenarioKey))
                {
                    ResetScenario();
                }
            }

            if (currentPhase == EarthquakePhase.Preparation)
            {
                if (enableAutoStart && !hasEarthquakeOccurredThisScenario)
                {
                    preparationElapsedTime += Time.deltaTime;
                    if (preparationElapsedTime >= scheduledAutoStartDelay)
                    {
                        StartEarthquake();
                    }
                }
            }
            else if (currentPhase == EarthquakePhase.Shaking)
            {
                elapsedShakeTime += Time.deltaTime;
                float normalizedTime = shakingDuration > 0.01f
                    ? Mathf.Clamp01(elapsedShakeTime / shakingDuration)
                    : 1f;

                currentIntensity = EvaluateShakeEnvelope(normalizedTime);
                UpdateRumbleAudio(currentIntensity);

                if (elapsedShakeTime >= shakingDuration)
                {
                    EndEarthquake();
                }
            }
            else if (currentIntensity > 0f)
            {
                currentIntensity = 0f;
                UpdateRumbleAudio(0f);
            }
        }

        private void FixedUpdate()
        {
            if (currentPhase != EarthquakePhase.Shaking || physicsBodies == null)
            {
                return;
            }

            float dt = Time.fixedDeltaTime;
            for (int i = 0; i < physicsBodies.Length; i++)
            {
                EarthquakePhysicsBody body = physicsBodies[i];
                if (body != null && body.gameObject.activeInHierarchy)
                {
                    body.TickEarthquakePhysics(elapsedShakeTime, currentIntensity, dt);
                }
            }
        }

        /// <summary>
        /// Depremi yalnızca Hazırlık (Preparation) aşamasındayken ve senaryoda henüz tetiklenmemişse başlatır.
        /// Oyuncunun bulunduğu odadan bağımsız olarak tüm evde eşzamanlı çalışır.
        /// </summary>
        public bool StartEarthquake()
        {
            if (currentPhase != EarthquakePhase.Preparation || hasEarthquakeOccurredThisScenario)
            {
                return false;
            }

            hasEarthquakeOccurredThisScenario = true;
            elapsedShakeTime = 0f;
            currentIntensity = 0.08f;
            SetPhase(EarthquakePhase.Shaking);

            if (rumbleSource != null && rumbleClip != null && !rumbleSource.isPlaying)
            {
                rumbleSource.volume = 0f;
                rumbleSource.Play();
            }

            if (InteractionManager.Instance != null)
            {
                InteractionManager.Instance.ShowFeedbackMessage("Deprem başladı! Çök-Kapan-Tutun.", 5.0f);
            }

            if (OnEarthquakeStarted != null)
            {
                OnEarthquakeStarted();
            }

            return true;
        }

        private void EndEarthquake()
        {
            if (currentPhase != EarthquakePhase.Shaking)
            {
                return;
            }

            currentIntensity = 0f;
            UpdateRumbleAudio(0f);

            if (physicsBodies != null)
            {
                for (int i = 0; i < physicsBodies.Length; i++)
                {
                    if (physicsBodies[i] != null)
                    {
                        physicsBodies[i].OnEarthquakeEnded();
                    }
                }
            }

            SetPhase(EarthquakePhase.Evacuation);

            if (InteractionManager.Instance != null)
            {
                InteractionManager.Instance.ShowFeedbackMessage(
                    "Sarsıntı sona erdi! Sakin kal ve ana çıkış kapısından güvenli şekilde tahliye ol.",
                    6.0f);
            }

            if (OnEarthquakeEnded != null)
            {
                OnEarthquakeEnded();
            }
        }

        /// <summary>
        /// Oyuncu tahliye aşamasında ana çıkış kapısından dışarı çıktığında çağrılır.
        /// </summary>
        public bool CompleteEvacuation()
        {
            if (currentPhase != EarthquakePhase.Evacuation)
            {
                return false;
            }

            SetPhase(EarthquakePhase.Completed);

            string kitInfo = EarthquakeKitInteractable.IsKitCollected
                ? "Deprem çantanı yanına aldın."
                : "Not: Deprem çantası zorunlu değildir ancak tahliye sonrası temel ihtiyaçlar için faydalıdır.";

            string pathInfo = ExitObstacleInteractable.IsExitPathCleared
                ? "Çıkış yolu engeli önceden kaldırılmıştı."
                : "Çıkış kapısı önündeki engelin önceden kaldırılması tahliyeyi hızlandırır.";

            if (InteractionManager.Instance != null)
            {
                InteractionManager.Instance.ShowFeedbackMessage(
                    string.Format("TAHLİYE TAMAMLANDI – Güvenli şekilde tahliye oldunuz. {0} {1} (Sıfırlamak için [F7])", pathInfo, kitInfo),
                    8.0f);
            }

            if (OnEvacuationCompleted != null)
            {
                OnEvacuationCompleted();
            }

            return true;
        }

        /// <summary>
        /// Otomatik deprem başlangıç zamanlayıcısını merkezi olarak açar veya duraklatır
        /// (ör. 2. deneyimde oyuncu "Hazırlığımı Tamamladım" diyene kadar duraklatılır).
        /// </summary>
        public void SetAutoStartEnabled(bool enabled, bool rescheduleTimer = true)
        {
            enableAutoStart = enabled;
            if (rescheduleTimer)
            {
                ScheduleNextAutoStart();
            }
        }

        /// <summary>
        /// Yalnızca evi, fizik nesnelerini, kapıları, çantayı, çıkış engelini ve oyuncuyu sıfırlar;
        /// 1. deneyimin kaydedilmiş sonuçlarını silmeden 2. deneyime geçişte kullanılır.
        /// </summary>
        public void ResetWorldOnly(bool autoStartAfterReset, string customFeedbackMessage = null)
        {
            PerformWorldResetInternal(autoStartAfterReset);

            if (!string.IsNullOrEmpty(customFeedbackMessage) && InteractionManager.Instance != null)
            {
                InteractionManager.Instance.ShowFeedbackMessage(customFeedbackMessage, 6.0f);
            }

            if (OnWorldResetForStageTransition != null)
            {
                OnWorldResetForStageTransition();
            }
        }

        /// <summary>
        /// F7 veya Tekrar Oyna: Tüm simülasyonu temiz biçimde başlangıca döndürür.
        /// </summary>
        public void ResetScenario()
        {
            PerformWorldResetInternal(true);

            if (InteractionManager.Instance != null)
            {
                InteractionManager.Instance.ShowFeedbackMessage(
                    "Simülasyon sıfırlandı. 1/2 Hazırlıksız Deprem Deneyimi başlıyor.",
                    5.0f);
            }

            if (OnScenarioReset != null)
            {
                OnScenarioReset();
            }
        }

        private void PerformWorldResetInternal(bool autoStartAfterReset)
        {
            elapsedShakeTime = 0f;
            currentIntensity = 0f;
            UpdateRumbleAudio(0f);

            if (cameraShake != null)
            {
                cameraShake.ResetShakeState();
            }

            if (physicsBodies != null)
            {
                for (int i = 0; i < physicsBodies.Length; i++)
                {
                    if (physicsBodies[i] != null)
                    {
                        physicsBodies[i].ResetBody();
                    }
                }
            }

            if (securableObjects != null)
            {
                for (int i = 0; i < securableObjects.Length; i++)
                {
                    if (securableObjects[i] != null)
                    {
                        securableObjects[i].ResetSecuredState();
                    }
                }
            }

            if (earthquakeKits != null)
            {
                for (int i = 0; i < earthquakeKits.Length; i++)
                {
                    if (earthquakeKits[i] != null)
                    {
                        earthquakeKits[i].ResetKitState();
                    }
                }
            }

            if (exitObstacles != null)
            {
                for (int i = 0; i < exitObstacles.Length; i++)
                {
                    if (exitObstacles[i] != null)
                    {
                        exitObstacles[i].ResetObstacleState();
                    }
                }
            }

            if (allDoors != null)
            {
                for (int i = 0; i < allDoors.Length; i++)
                {
                    if (allDoors[i] != null)
                    {
                        allDoors[i].ResetDoorToClosed();
                    }
                }
            }
            else if (mainExitDoor != null)
            {
                mainExitDoor.ResetDoorToClosed();
            }

            if (playerController != null)
            {
                playerController.ResetPlayerToInitialState();
            }

            enableAutoStart = autoStartAfterReset;
            ScheduleNextAutoStart();
            SetPhase(EarthquakePhase.Preparation);
        }

        private void ScheduleNextAutoStart()
        {
            hasEarthquakeOccurredThisScenario = false;
            preparationElapsedTime = 0f;

            float minDelay = Mathf.Max(1.0f, autoStartMinDelaySeconds);
            float maxDelay = Mathf.Max(minDelay, autoStartMaxDelaySeconds);
            scheduledAutoStartDelay = UnityEngine.Random.Range(minDelay, maxDelay);
        }

        private void SetPhase(EarthquakePhase nextPhase)
        {
            currentPhase = nextPhase;
            ApplyDoorStateForPhase(currentPhase);

            if (OnPhaseChanged != null)
            {
                OnPhaseChanged(currentPhase);
            }
        }

        private void ApplyDoorStateForPhase(EarthquakePhase phase)
        {
            if (mainExitDoor != null)
            {
                bool allowEvacuationExit = (phase == EarthquakePhase.Evacuation || phase == EarthquakePhase.Completed);
                mainExitDoor.SetMainExitEvacuationUnlocked(allowEvacuationExit);
            }
        }

        /// <summary>
        /// Başlangıçta kademeli artan, ortada doğal dalgalanmalı tepe yapan ve sonda sönümlenen sarsıntı eğrisi.
        /// </summary>
        private float EvaluateShakeEnvelope(float t)
        {
            if (t <= 0f || t >= 1f)
            {
                return 0f;
            }

            if (t < 0.15f)
            {
                float u = t / 0.15f;
                return Mathf.SmoothStep(0.08f, 0.92f, u);
            }

            if (t <= 0.78f)
            {
                float mid = (t - 0.15f) / 0.63f;
                float pulse = 0.84f + 0.16f * Mathf.Sin(mid * Mathf.PI * 5.0f);
                return Mathf.Clamp01(pulse);
            }

            float d = (t - 0.78f) / 0.22f;
            return Mathf.SmoothStep(0.86f, 0f, d);
        }

        public void PlayImpactThud(Vector3 worldPos, float normalizedStrength)
        {
            if (!enableProceduralAudio || impactSource == null || impactClip == null)
            {
                return;
            }

            float vol = Mathf.Clamp01(normalizedStrength) * maxImpactVolume;
            if (vol <= 0.02f)
            {
                return;
            }

            impactSource.transform.position = worldPos;
            impactSource.pitch = UnityEngine.Random.Range(0.82f, 1.15f);
            impactSource.PlayOneShot(impactClip, vol);
        }

        private void UpdateRumbleAudio(float intensity)
        {
            if (!enableProceduralAudio || rumbleSource == null)
            {
                return;
            }

            if (intensity <= 0.001f)
            {
                rumbleSource.volume = 0f;
                if (rumbleSource.isPlaying)
                {
                    rumbleSource.Stop();
                }
            }
            else
            {
                if (!rumbleSource.isPlaying && rumbleClip != null)
                {
                    rumbleSource.Play();
                }
                rumbleSource.volume = intensity * maxRumbleVolume;
                rumbleSource.pitch = 0.85f + intensity * 0.25f;
            }
        }

        private void InitializeProceduralAudio()
        {
            rumbleSource = gameObject.AddComponent<AudioSource>();
            rumbleSource.loop = true;
            rumbleSource.playOnAwake = false;
            rumbleSource.spatialBlend = 0f;
            rumbleSource.volume = 0f;

            GameObject impactObj = new GameObject("Earthquake_ImpactAudio");
            impactObj.transform.SetParent(transform, false);
            impactSource = impactObj.AddComponent<AudioSource>();
            impactSource.loop = false;
            impactSource.playOnAwake = false;
            impactSource.spatialBlend = 0.65f;
            impactSource.minDistance = 1.5f;
            impactSource.maxDistance = 14.0f;

            rumbleClip = GenerateRumbleClip(22050, 2.5f);
            impactClip = GenerateImpactClip(22050, 0.22f);
            rumbleSource.clip = rumbleClip;
        }

        private static AudioClip GenerateRumbleClip(int sampleRate, float durationSeconds)
        {
            int sampleCount = Mathf.RoundToInt(sampleRate * durationSeconds);
            float[] data = new float[sampleCount];
            System.Random rng = new System.Random(4021);

            float lp1 = 0f;
            float lp2 = 0f;
            for (int i = 0; i < sampleCount; i++)
            {
                float t = (float)i / sampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp1 = lp1 * 0.94f + white * 0.06f;
                lp2 = lp2 * 0.90f + lp1 * 0.10f;

                float sub = Mathf.Sin(2f * Mathf.PI * 38f * t) * 0.22f +
                            Mathf.Sin(2f * Mathf.PI * 57f * t) * 0.14f;

                // Döngü birleşiminde çıtlama olmaması için yumuşak uç penceresi
                float edge = 1f;
                int fadeSamples = sampleRate / 10;
                if (i < fadeSamples) edge = (float)i / fadeSamples;
                else if (i > sampleCount - fadeSamples) edge = (float)(sampleCount - i) / fadeSamples;

                data[i] = Mathf.Clamp((lp2 * 3.8f + sub) * edge, -0.95f, 0.95f);
            }

            AudioClip clip = AudioClip.Create("Procedural_EarthquakeRumble", sampleCount, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip GenerateImpactClip(int sampleRate, float durationSeconds)
        {
            int sampleCount = Mathf.RoundToInt(sampleRate * durationSeconds);
            float[] data = new float[sampleCount];
            System.Random rng = new System.Random(8193);

            float lp = 0f;
            for (int i = 0; i < sampleCount; i++)
            {
                float t = (float)i / sampleRate;
                float env = Mathf.Exp(-t * 22.0f);
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.86f + noise * 0.14f;
                float thump = Mathf.Sin(2f * Mathf.PI * (95f - 45f * (t / durationSeconds)) * t);
                data[i] = Mathf.Clamp((thump * 0.65f + lp * 1.4f) * env, -0.95f, 0.95f);
            }

            AudioClip clip = AudioClip.Create("Procedural_FurnitureImpact", sampleCount, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
