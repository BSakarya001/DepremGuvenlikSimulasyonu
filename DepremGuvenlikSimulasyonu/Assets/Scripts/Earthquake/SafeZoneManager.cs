using System;
using System.Collections.Generic;
using UnityEngine;
using DepremSimulasyonu.Interaction;
using DepremSimulasyonu.Player;

namespace DepremSimulasyonu.Earthquake
{
    /// <summary>
    /// Sahnedeki SafeZoneTrigger hacimlerini, oyuncunun çömelme ve Tutun ([T]) girdisini,
    /// pencere/sabitlenmemiş mobilya yakınlık riskini ve sarsıntı sırasındaki yönlendirme mesajlarını yönetir.
    /// </summary>
    public class SafeZoneManager : MonoBehaviour
    {
        public static SafeZoneManager Instance { get; private set; }

        [Header("Çök-Kapan-Tutun Ayarları")]
        [SerializeField] private KeyCode holdOnKey = KeyCode.T;
        [SerializeField] private float windowDangerRadius = 1.35f;
        [SerializeField] private float reminderIntervalSeconds = 7.5f;

        public event Action<SafeZoneTrigger> OnSafeZoneChanged;
        public event Action<bool> OnFullProtectionChanged;

        private SafeZoneTrigger[] safeZones;
        private PlayerController playerController;
        private Transform[] windowHazardTransforms;

        private SafeZoneTrigger activeSafeZone;
        private bool isHoldingOn;
        private bool isFullyProtected;
        private bool isInNoTableArea;
        private bool isHeadNeckProtectedInPlace;
        private bool isInDangerZone;
        private float protectedSecondsDuringShaking;
        private float dangerSecondsDuringShaking;
        private float nextReminderTime;
        private int lastFeedbackStateCode = -1;

        public KeyCode HoldOnKey => holdOnKey;
        public SafeZoneTrigger ActiveSafeZone => activeSafeZone;
        public bool IsPlayerInsideSafeZone => activeSafeZone != null;
        public bool IsPlayerCrouching => playerController != null && playerController.IsCrouching;
        public bool IsCrouchingInSafeZone => IsPlayerInsideSafeZone && IsPlayerCrouching;
        public bool IsHoldingOn => isHoldingOn;
        public bool IsFullyProtected => isFullyProtected;
        public bool IsInNoTableArea => isInNoTableArea;
        public bool IsHeadNeckProtectedInPlace => isHeadNeckProtectedInPlace;
        public bool IsInDangerZone => isInDangerZone;
        public float ProtectedSecondsDuringShaking => protectedSecondsDuringShaking;
        public float DangerSecondsDuringShaking => dangerSecondsDuringShaking;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            CacheReferences();

            if (EarthquakeManager.Instance != null)
            {
                EarthquakeManager.Instance.OnEarthquakeStarted += HandleEarthquakeStarted;
                EarthquakeManager.Instance.OnEarthquakeEnded += HandleEarthquakeEnded;
                EarthquakeManager.Instance.OnScenarioReset += HandleScenarioReset;
            }
        }

        private void OnDestroy()
        {
            if (EarthquakeManager.Instance != null)
            {
                EarthquakeManager.Instance.OnEarthquakeStarted -= HandleEarthquakeStarted;
                EarthquakeManager.Instance.OnEarthquakeEnded -= HandleEarthquakeEnded;
                EarthquakeManager.Instance.OnScenarioReset -= HandleScenarioReset;
            }

            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void CacheReferences()
        {
            safeZones = FindObjectsOfType<SafeZoneTrigger>();
            playerController = FindObjectOfType<PlayerController>();

            // Pencere camlarına yakınlık riskini değerlendirmek için pencere transformlarını bir kez önbellekle
            List<Transform> windows = new List<Transform>();
            Transform[] allTransforms = FindObjectsOfType<Transform>();
            for (int i = 0; i < allTransforms.Length; i++)
            {
                Transform tr = allTransforms[i];
                if (tr == null) continue;
                string n = tr.name;
                if (n.StartsWith("Window_", StringComparison.Ordinal) && !n.Contains("Curtain"))
                {
                    windows.Add(tr);
                }
            }
            windowHazardTransforms = windows.ToArray();
        }

        private void Update()
        {
            SafeZoneTrigger previousZone = activeSafeZone;
            bool previousProtected = isFullyProtected;

            activeSafeZone = FindCurrentSafeZone();

            if (activeSafeZone != previousZone)
            {
                if (OnSafeZoneChanged != null)
                {
                    OnSafeZoneChanged(activeSafeZone);
                }
            }

            isInNoTableArea = !IsPlayerInsideSafeZone && IsPlayerInCorridorOrEntrance();

            // Tutun / Baş-Ense Koru (T) durumu:
            // - Güvenli masa altındayken çömelmişse Tutun (IsFullyProtected)
            // - Koridor/giriş gibi masa bulunmayan alanda çömelmişse yerinde baş ve ense koruma (IsHeadNeckProtectedInPlace)
            bool canUseHoldOrCover = IsCrouchingInSafeZone || (isInNoTableArea && IsPlayerCrouching);
            if (!canUseHoldOrCover)
            {
                isHoldingOn = false;
            }
            else if (Input.GetKeyDown(holdOnKey))
            {
                isHoldingOn = !isHoldingOn;
            }

            isFullyProtected = IsCrouchingInSafeZone && isHoldingOn;
            isHeadNeckProtectedInPlace = isInNoTableArea && IsPlayerCrouching && isHoldingOn;

            if (isFullyProtected != previousProtected)
            {
                if (OnFullProtectionChanged != null)
                {
                    OnFullProtectionChanged(isFullyProtected);
                }
            }

            isInDangerZone = EvaluateDangerProximity();

            EarthquakeManager manager = EarthquakeManager.Instance;
            if (manager != null && manager.CurrentPhase == EarthquakePhase.Shaking)
            {
                if (isFullyProtected || isHeadNeckProtectedInPlace)
                {
                    protectedSecondsDuringShaking += Time.deltaTime;
                }
                else if (isInDangerZone)
                {
                    dangerSecondsDuringShaking += Time.deltaTime;
                }

                UpdateShakingFeedback();
            }
        }

        private bool IsPlayerInCorridorOrEntrance()
        {
            if (playerController == null)
            {
                return false;
            }

            Vector3 p = playerController.transform.position;
            bool inCorridor = (p.x >= -0.85f && p.x <= 0.95f && p.z >= -0.35f && p.z <= 3.30f);
            bool inEntrance = (p.x >= 0.05f && p.x <= 4.30f && p.z >= -3.35f && p.z <= -0.15f);
            return inCorridor || inEntrance;
        }

        private SafeZoneTrigger FindCurrentSafeZone()
        {
            if (safeZones == null)
            {
                return null;
            }

            for (int i = 0; i < safeZones.Length; i++)
            {
                SafeZoneTrigger sz = safeZones[i];
                if (sz != null && sz.gameObject.activeInHierarchy && sz.IsPlayerInsideSafeZone())
                {
                    return sz;
                }
            }

            return null;
        }

        private bool EvaluateDangerProximity()
        {
            if (isFullyProtected || playerController == null)
            {
                return false;
            }

            Vector3 playerPos = playerController.transform.position;

            // 1. Pencerelere (cam kırılma riski) yakınlık kontrolü
            if (windowHazardTransforms != null)
            {
                float winR2 = windowDangerRadius * windowDangerRadius;
                for (int i = 0; i < windowHazardTransforms.Length; i++)
                {
                    Transform win = windowHazardTransforms[i];
                    if (win == null) continue;
                    Vector3 diff = playerPos - win.position;
                    diff.y = 0f;
                    if (diff.sqrMagnitude <= winR2)
                    {
                        return true;
                    }
                }
            }

            // 2. Sabitlenmemiş devrilebilir mobilyalara yakınlık kontrolü
            EarthquakeManager manager = EarthquakeManager.Instance;
            if (manager != null && manager.PhysicsBodies != null)
            {
                EarthquakePhysicsBody[] bodies = manager.PhysicsBodies;
                for (int i = 0; i < bodies.Length; i++)
                {
                    EarthquakePhysicsBody body = bodies[i];
                    if (body == null || !body.IsUnsecuredFurnitureRisk)
                    {
                        continue;
                    }

                    Vector3 diff = playerPos - body.transform.position;
                    diff.y = 0f;
                    float r = body.DangerRadiusMeters;
                    if (diff.sqrMagnitude <= r * r)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private void UpdateShakingFeedback()
        {
            if (InteractionManager.Instance == null)
            {
                return;
            }

            int stateCode;
            if (isFullyProtected)
            {
                stateCode = 3;
            }
            else if (IsCrouchingInSafeZone)
            {
                stateCode = 2;
            }
            else if (IsPlayerInsideSafeZone)
            {
                stateCode = 1;
            }
            else if (isHeadNeckProtectedInPlace)
            {
                stateCode = 5;
            }
            else if (isInNoTableArea && IsPlayerCrouching)
            {
                stateCode = 6;
            }
            else if (isInNoTableArea)
            {
                stateCode = 7;
            }
            else if (isInDangerZone)
            {
                stateCode = 0;
            }
            else
            {
                stateCode = 4;
            }

            if (stateCode != lastFeedbackStateCode)
            {
                lastFeedbackStateCode = stateCode;
                nextReminderTime = Time.time + reminderIntervalSeconds;

                switch (stateCode)
                {
                    case 3:
                        InteractionManager.Instance.ShowFeedbackMessage(
                            "Başını ve enseni koru, tutun. Sarsıntı sona erene kadar korunmaya devam et.",
                            4.5f);
                        break;
                    case 2:
                        InteractionManager.Instance.ShowFeedbackMessage(
                            "Güvenli korunma alanındasın. Başını ve enseni koru, tutun ([T] tuşu).",
                            4.5f);
                        break;
                    case 1:
                        InteractionManager.Instance.ShowFeedbackMessage(
                            "Güvenli korunma alanındasın. Çömel ([C]/[Ctrl]) ve tutun ([T]).",
                            4.5f);
                        break;
                    case 5:
                        InteractionManager.Instance.ShowFeedbackMessage(
                            "Olduğun yerde başını ve enseni koruyorsun. Sarsıntı sona erene kadar başka odaya veya çıkışa koşmadan sakin kal.",
                            5.0f);
                        break;
                    case 6:
                        InteractionManager.Instance.ShowFeedbackMessage(
                            "Sağlam masa yok: Olduğun yerde kal, [T] ile başını ve enseni kollarınla koru. Başka odaya veya kapıya koşma.",
                            5.0f);
                        break;
                    case 7:
                        InteractionManager.Instance.ShowFeedbackMessage(
                            "Koridor/giriştesin! Başka odaya veya çıkışa koşma; ayna/tablodan uzak durup olduğun yerde çömel ([C]/[Ctrl]) ve başını/enseni koru ([T]).",
                            5.0f);
                        break;
                    case 0:
                        InteractionManager.Instance.ShowFeedbackMessage(
                            "Tehlikeli bir konumdasın! Pencerelerden ve devrilebilecek eşyalardan uzaklaşıp sağlam bir masanın altına geç.",
                            4.5f);
                        break;
                    default:
                        InteractionManager.Instance.ShowFeedbackMessage(
                            "Deprem başladı! Sağlam bir masanın altına geçerek Çök-Kapan-Tutun yap.",
                            4.0f);
                        break;
                }
            }
            else if (Time.time >= nextReminderTime)
            {
                nextReminderTime = Time.time + reminderIntervalSeconds;

                if (isFullyProtected || isHeadNeckProtectedInPlace)
                {
                    InteractionManager.Instance.ShowFeedbackMessage(
                        "Sarsıntı sona erene kadar korunmaya devam et.",
                        3.5f);
                }
                else if (isInDangerZone)
                {
                    InteractionManager.Instance.ShowFeedbackMessage(
                        "Tehlikeli bir konumdasın!",
                        3.5f);
                }
            }
        }

        private void HandleEarthquakeStarted()
        {
            protectedSecondsDuringShaking = 0f;
            dangerSecondsDuringShaking = 0f;
            lastFeedbackStateCode = -1;
            nextReminderTime = Time.time + 3.5f;
        }

        private void HandleEarthquakeEnded()
        {
            isHoldingOn = false;
            isFullyProtected = false;
            isHeadNeckProtectedInPlace = false;
            lastFeedbackStateCode = -1;
        }

        private void HandleScenarioReset()
        {
            isHoldingOn = false;
            isFullyProtected = false;
            isInNoTableArea = false;
            isHeadNeckProtectedInPlace = false;
            isInDangerZone = false;
            protectedSecondsDuringShaking = 0f;
            dangerSecondsDuringShaking = 0f;
            lastFeedbackStateCode = -1;
        }
    }
}
