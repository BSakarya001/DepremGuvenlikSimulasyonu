using UnityEngine;
using DepremSimulasyonu.Player;

namespace DepremSimulasyonu.Interaction
{
    /// <summary>
    /// Menteşe pivotlu (Door_Hinge_Pivot) oda kapısı ve Ana Çıkış Kapısı etkileşim sınıfı.
    /// Kurallar:
    /// - Kapı hareket ederken BoxCollider asla kapatılmaz (daima aktif kalır).
    /// - Dönüş maksimum 0.5 derecelik açısal alt-adımlara (sub-steps) bölünür.
    /// - Her ara açıda hem OverlapBoxNonAlloc (yalnızca oyuncu katmanı) hem de tam kapsül-OBB (Segment-AABB)
    ///   mesafe kontrolü yapılır.
    /// - Oyuncu nesnesinin ölçeği (1,1,1) değilse hata bildirilir ve sessizce telafi edilmez.
    /// - Herhangi bir ara adımda çakışma varsa kapı o adıma ilerlemez, son güvenli açıda duraklar;
    ///   görsel Transform ve fizik collider konumu Physics.SyncTransforms() ile son güvenli açıda tutulur.
    /// </summary>
    public class DoorInteractable : InteractableObject
    {
        private const float MaxSubStepAngleDegrees = 0.5f;
        private const float MaxFrameDeltaTime = 0.05f;

        [Header("Kapı Menteşe ve Kanat Ayarları")]
        [SerializeField] private Transform hingePivot;
        [SerializeField] private BoxCollider doorPanelCollider;
        [SerializeField] private float openAngle = -90.0f;
        [SerializeField] private float rotateSpeed = 140.0f;
        [SerializeField] private float collisionSafetyMargin = 0.015f;
        [SerializeField] private bool isMainExitDoor = false;

        [Header("Oyuncu Çarpışma Kontrolü")]
        [SerializeField] private PlayerController playerController;

        [SerializeField, HideInInspector] private Quaternion initialPivotLocalRotation;
        [SerializeField, HideInInspector] private bool isPivotRotationInitialized;

        private readonly Collider[] playerOverlapBuffer = new Collider[8];
        private float currentAngle;
        private float targetAngle;
        private bool isOpen;
        private bool isMoving;
        private bool isBlockedByPlayer;
        private bool isEvacuationUnlocked;

        public bool IsOpen => isOpen;
        public bool IsMoving => isMoving;
        public bool IsBlockedByPlayer => isBlockedByPlayer;
        public bool IsMainExitDoor => isMainExitDoor;
        public bool IsEvacuationUnlocked => isEvacuationUnlocked;
        public float CurrentAngle => currentAngle;

        protected override void Awake()
        {
            base.Awake();
            EnsureInitialized();
        }

        private void Start()
        {
            EnsureInitialized();
        }

        /// <summary>
        /// Deprem sonrası tahliye aşamasında Ana Çıkış Kapısının fiziksel olarak açılmasına izin verir.
        /// </summary>
        public void SetMainExitEvacuationUnlocked(bool unlocked)
        {
            if (!isMainExitDoor)
            {
                return;
            }

            isEvacuationUnlocked = unlocked;
            if (!unlocked && isOpen)
            {
                ResetDoorToClosed();
            }
        }

        /// <summary>
        /// Senaryo sıfırlamasında kapıyı kapalı başlangıç açısına döndürür.
        /// </summary>
        public void ResetDoorToClosed()
        {
            isOpen = false;
            targetAngle = 0f;
            currentAngle = 0f;
            isMoving = false;
            isBlockedByPlayer = false;

            if (hingePivot != null && isPivotRotationInitialized)
            {
                hingePivot.localRotation = initialPivotLocalRotation;
                Physics.SyncTransforms();
            }
        }

        public void ConfigureDoor(
            string title,
            Transform pivot,
            BoxCollider panelCol,
            float targetOpenAngle,
            bool mainExit,
            string feedbackMsg,
            PlayerController playerRef)
        {
            objectTitle = title;
            hingePivot = pivot;
            doorPanelCollider = panelCol;
            openAngle = targetOpenAngle;
            isMainExitDoor = mainExit;
            inspectionFeedbackMessage = feedbackMsg;
            playerController = playerRef;
            currentAngle = 0f;
            targetAngle = 0f;
            isOpen = false;
            isMoving = false;
            isBlockedByPlayer = false;

            if (hingePivot != null)
            {
                initialPivotLocalRotation = hingePivot.localRotation;
                isPivotRotationInitialized = true;
            }
            else
            {
                isPivotRotationInitialized = false;
            }
        }

        private bool EnsureInitialized()
        {
            string doorLabel = transform.parent != null ? transform.parent.name : name;

            if (hingePivot == null)
            {
                Debug.LogError(string.Format("[DoorInteractable] HATA ({0}): hingePivot referansı atanmamış (null)! Kapı hareketi durduruldu.", doorLabel));
                isMoving = false;
                return false;
            }

            if (doorPanelCollider == null)
            {
                Debug.LogError(string.Format("[DoorInteractable] HATA ({0}): doorPanelCollider referansı atanmamış (null)! Kapı hareketi durduruldu.", doorLabel));
                isMoving = false;
                return false;
            }

            if (!doorPanelCollider.transform.IsChildOf(hingePivot) || doorPanelCollider.gameObject.name != "Door_Mesh")
            {
                Debug.LogError(string.Format("[DoorInteractable] HATA ({0}): doorPanelCollider ('{1}') hingePivot altındaki gerçek 'Door_Mesh' kanadı değil! Kapı hareketi durduruldu.", doorLabel, doorPanelCollider.name));
                isMoving = false;
                return false;
            }

            bool hasValidQuat = (initialPivotLocalRotation.x * initialPivotLocalRotation.x +
                                 initialPivotLocalRotation.y * initialPivotLocalRotation.y +
                                 initialPivotLocalRotation.z * initialPivotLocalRotation.z +
                                 initialPivotLocalRotation.w * initialPivotLocalRotation.w) > 0.99f;

            if (!isPivotRotationInitialized || !hasValidQuat)
            {
                if (!isMoving && Mathf.Abs(currentAngle) <= 0.0001f)
                {
                    initialPivotLocalRotation = hingePivot.localRotation;
                    isPivotRotationInitialized = true;
                }
                else
                {
                    Debug.LogError(string.Format("[DoorInteractable] HATA ({0}): Başlangıç pivot rotasyonu kapı kapalıyken başlatılmamış! Kapı hareketi durduruldu.", doorLabel));
                    isMoving = false;
                    return false;
                }
            }

            if (playerController == null)
            {
                PlayerController[] foundPlayers = FindObjectsOfType<PlayerController>();
                if (foundPlayers == null || foundPlayers.Length == 0)
                {
                    Debug.LogError(string.Format("[DoorInteractable] HATA ({0}): Sahnede hiçbir PlayerController bulunamadı! Kapı hareketi durduruldu.", doorLabel));
                    isMoving = false;
                    return false;
                }
                if (foundPlayers.Length > 1)
                {
                    Debug.LogError(string.Format("[DoorInteractable] HATA ({0}): Sahnede birden fazla ({1} adet) PlayerController bulundu! Rastgele seçim yapılmadı, kapı hareketi durduruldu.", doorLabel, foundPlayers.Length));
                    isMoving = false;
                    return false;
                }
                playerController = foundPlayers[0];
            }

            CharacterController cc = playerController.Controller;
            if (cc == null || !cc.enabled)
            {
                Debug.LogError(string.Format("[DoorInteractable] HATA ({0}): Player üzerinde aktif CharacterController bulunamadı! Kapı hareketi durduruldu.", doorLabel));
                isMoving = false;
                return false;
            }

            return true;
        }

        public override string GetInteractionPrompt()
        {
            if (!CanInteract())
            {
                return string.Empty;
            }

            if (isMainExitDoor && !isEvacuationUnlocked)
            {
                return string.Format("[E] {0} - Kontrol Et", objectTitle);
            }

            if (isMainExitDoor && isEvacuationUnlocked)
            {
                string exitVerb = isOpen ? "Kapat" : "Aç (Güvenli Tahliye)";
                return string.Format("[E] {0} - {1}", objectTitle, exitVerb);
            }

            string verb = isOpen ? "Kapat" : "Aç";
            return string.Format("[E] {0} - {1}", objectTitle, verb);
        }

        public override void Interact()
        {
            if (!CanInteract())
            {
                return;
            }

            if (isMainExitDoor && !isEvacuationUnlocked)
            {
                if (InteractionManager.Instance != null)
                {
                    string msg = !string.IsNullOrEmpty(inspectionFeedbackMessage)
                        ? inspectionFeedbackMessage
                        : "Ana Çıkış Kapısı: Deprem sırasında binadan çıkmaya çalışmayın; tahliye yolu ve kapı önü her zaman açık tutulmalıdır.";
                    InteractionManager.Instance.ShowFeedbackMessage(msg, 4.5f);
                }
                return;
            }

            if (!EnsureInitialized())
            {
                isMoving = false;
                return;
            }

            isOpen = !isOpen;
            targetAngle = isOpen ? openAngle : 0f;
            isMoving = true;

            if (isMainExitDoor && isOpen && InteractionManager.Instance != null)
            {
                InteractionManager.Instance.ShowFeedbackMessage(
                    "Ana çıkış kapısı açıldı. Dışarı çıkarak güvenli tahliyeyi tamamlayabilirsin.",
                    4.0f);
            }
        }

        private void Update()
        {
            if ((isMainExitDoor && !isEvacuationUnlocked) || !isMoving)
            {
                return;
            }

            if (!EnsureInitialized())
            {
                isMoving = false;
                return;
            }

            if (doorPanelCollider != null && !doorPanelCollider.enabled)
            {
                doorPanelCollider.enabled = true;
            }

            float dt = Mathf.Min(Time.deltaTime, MaxFrameDeltaTime);
            float desiredNextAngle = Mathf.MoveTowards(currentAngle, targetAngle, rotateSpeed * dt);
            float totalDelta = desiredNextAngle - currentAngle;

            if (Mathf.Abs(totalDelta) <= 0.0001f)
            {
                currentAngle = targetAngle;
                ApplySafePivotRotation(currentAngle);
                isMoving = false;
                isBlockedByPlayer = false;
                return;
            }

            int subStepCount = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(totalDelta) / MaxSubStepAngleDegrees));
            float subStepDelta = totalDelta / subStepCount;

            float lastSafeAngle = currentAngle;
            bool blockedThisFrame = false;

            for (int step = 1; step <= subStepCount; step++)
            {
                float candidateAngle = lastSafeAngle + subStepDelta;

                if (WouldCollideWithPlayerAtAngle(candidateAngle))
                {
                    blockedThisFrame = true;
                    break;
                }

                lastSafeAngle = candidateAngle;
            }

            currentAngle = lastSafeAngle;
            isBlockedByPlayer = blockedThisFrame;

            // Kural 7: Görsel Transform ve fizik collider konumu son güvenli açıyla birebir eşleşir.
            ApplySafePivotRotation(currentAngle);

            if (!blockedThisFrame && Mathf.Abs(currentAngle - targetAngle) <= 0.01f)
            {
                currentAngle = targetAngle;
                ApplySafePivotRotation(currentAngle);
                isMoving = false;
            }
        }

        private void ApplySafePivotRotation(float safeAngle)
        {
            hingePivot.localRotation = initialPivotLocalRotation * Quaternion.Euler(0f, safeAngle, 0f);
            Physics.SyncTransforms();
        }

        /// <summary>
        /// Aday açıda (candidateAngle) kapı kanadı kutusu ile oyuncunun CharacterController kapsülünün tamamı
        /// arasında çakışma olup olmadığını kontrol eder.
        /// </summary>
        public bool WouldCollideWithPlayerAtAngle(float candidateAngle)
        {
            if (!EnsureInitialized())
            {
                return true;
            }

            // Kural 4: Oyuncu ölçeği (1,1,1) olmalıdır; değilse sessizce telafi etme, hata bildir ve duraklat.
            if (!playerController.ValidateUnitScale())
            {
                isMoving = false;
                return true;
            }

            CharacterController cc = playerController.Controller;

            // Aday açıyı geçici olarak hesapla
            Quaternion candidateLocalRot = initialPivotLocalRotation * Quaternion.Euler(0f, candidateAngle, 0f);
            Quaternion candidateWorldRot = hingePivot.parent != null
                ? hingePivot.parent.rotation * candidateLocalRot
                : candidateLocalRot;

            Transform panelTransform = doorPanelCollider.transform;
            Vector3 panelLocalCenterInPivot = hingePivot.InverseTransformPoint(panelTransform.TransformPoint(doorPanelCollider.center));
            Vector3 candidateBoxWorldCenter = hingePivot.position + (candidateWorldRot * panelLocalCenterInPivot);

            Vector3 panelLossyScale = panelTransform.lossyScale;
            Vector3 boxSize = new Vector3(
                doorPanelCollider.size.x * Mathf.Abs(panelLossyScale.x),
                doorPanelCollider.size.y * Mathf.Abs(panelLossyScale.y),
                doorPanelCollider.size.z * Mathf.Abs(panelLossyScale.z));
            Vector3 boxHalfExtents = boxSize * 0.5f;

            // 1. Kontrol: OverlapBoxNonAlloc (Yalnızca oyuncunun katmanı taranır, oyuncu collider'ı hariç tutulmaz)
            int playerLayerMask = 1 << cc.gameObject.layer;
            Vector3 expandedHalfExtents = boxHalfExtents + Vector3.one * collisionSafetyMargin;
            int hitCount = Physics.OverlapBoxNonAlloc(
                candidateBoxWorldCenter,
                expandedHalfExtents,
                playerOverlapBuffer,
                candidateWorldRot,
                playerLayerMask,
                QueryTriggerInteraction.Ignore);

            for (int i = 0; i < hitCount; i++)
            {
                if (playerOverlapBuffer[i] == cc)
                {
                    return true;
                }
            }

            // 2. Kontrol: Tam Kapsül (Segment AB + Radius) ile Dönen Kapı Kutusu (OBB / Lokal AABB) En Kısa Mesafe Testi
            Transform playerTransform = playerController.transform;
            Vector3 capsuleCenterWorld = playerTransform.TransformPoint(cc.center);
            float capsuleRadius = cc.radius;
            float capsuleHeight = Mathf.Max(cc.height, capsuleRadius * 2f);
            float halfSegment = (capsuleHeight * 0.5f) - capsuleRadius;

            Vector3 upDir = playerTransform.up;
            Vector3 worldA = capsuleCenterWorld - upDir * halfSegment;
            Vector3 worldB = capsuleCenterWorld + upDir * halfSegment;

            // Kapsül uçlarını aday kapı kutusunun lokal uzayına (AABB merkez = 0,0,0) dönüştür
            Quaternion invCandidateRot = Quaternion.Inverse(candidateWorldRot);
            Vector3 localA = invCandidateRot * (worldA - candidateBoxWorldCenter);
            Vector3 localB = invCandidateRot * (worldB - candidateBoxWorldCenter);

            float minSqrDist = SegmentToAABBSqrDistance(localA, localB, boxHalfExtents);
            float thresholdRadius = capsuleRadius + collisionSafetyMargin;

            return minSqrDist < (thresholdRadius * thresholdRadius);
        }

        /// <summary>
        /// 3B doğru parçası (localA -> localB) ile merkezi (0,0,0) ve yarı boyutları halfExtents olan
        /// AABB arasındaki en kısa karesel mesafeyi hesaplar.
        /// </summary>
        public static float SegmentToAABBSqrDistance(Vector3 a, Vector3 b, Vector3 halfExtents)
        {
            // Kapı Y ekseninde döndüğü ve kapsül dikey olduğu durumda (X ve Z sabit, Y aralığı değişen)
            // kesin analitik aralık mesafesi:
            if (Mathf.Abs(a.x - b.x) <= 0.0001f && Mathf.Abs(a.z - b.z) <= 0.0001f)
            {
                float dx = Mathf.Max(0f, Mathf.Abs(a.x) - halfExtents.x);
                float dz = Mathf.Max(0f, Mathf.Abs(a.z) - halfExtents.z);

                float segMinY = Mathf.Min(a.y, b.y);
                float segMaxY = Mathf.Max(a.y, b.y);
                float dy = 0f;
                if (segMaxY < -halfExtents.y)
                {
                    dy = -halfExtents.y - segMaxY;
                }
                else if (segMinY > halfExtents.y)
                {
                    dy = segMinY - halfExtents.y;
                }

                return (dx * dx) + (dy * dy) + (dz * dz);
            }

            // Genel 3B eğik segment durumu için dışbükey (convex) fonksiyon üzerinde üçlü arama (ternary search) + uç noktalar
            float low = 0f;
            float high = 1f;
            for (int iter = 0; iter < 24; iter++)
            {
                float m1 = low + (high - low) / 3f;
                float m2 = high - (high - low) / 3f;
                float d1 = PointToAABBSqrDistance(Vector3.LerpUnclamped(a, b, m1), halfExtents);
                float d2 = PointToAABBSqrDistance(Vector3.LerpUnclamped(a, b, m2), halfExtents);
                if (d1 < d2)
                {
                    high = m2;
                }
                else
                {
                    low = m1;
                }
            }

            float midT = (low + high) * 0.5f;
            float best = PointToAABBSqrDistance(Vector3.LerpUnclamped(a, b, midT), halfExtents);
            best = Mathf.Min(best, PointToAABBSqrDistance(a, halfExtents));
            best = Mathf.Min(best, PointToAABBSqrDistance(b, halfExtents));
            return best;
        }

        private static float PointToAABBSqrDistance(Vector3 p, Vector3 halfExtents)
        {
            float dx = Mathf.Max(0f, Mathf.Abs(p.x) - halfExtents.x);
            float dy = Mathf.Max(0f, Mathf.Abs(p.y) - halfExtents.y);
            float dz = Mathf.Max(0f, Mathf.Abs(p.z) - halfExtents.z);
            return (dx * dx) + (dy * dy) + (dz * dz);
        }
    }
}
