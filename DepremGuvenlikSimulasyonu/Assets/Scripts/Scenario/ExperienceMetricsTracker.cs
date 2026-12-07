using System.Collections.Generic;
using UnityEngine;
using DepremSimulasyonu.Earthquake;
using DepremSimulasyonu.Interaction;

namespace DepremSimulasyonu.Scenario
{
    /// <summary>
    /// Deprem deneyimi boyunca benzersiz kimliklerle devrilen/düşen ve yer değiştiren eşyaları,
    /// korunma sürelerini, tehlikeli alan maruziyetini ve tahliye durumunu kaydeder.
    /// </summary>
    public class ExperienceMetricsTracker : MonoBehaviour
    {
        private readonly HashSet<string> toppledObjectIds = new HashSet<string>();
        private readonly HashSet<string> displacedObjectIds = new HashSet<string>();
        private readonly List<string> toppledDisplayNames = new List<string>();

        private bool usedSafeZoneCover;
        private bool usedInPlaceCover;
        private bool exposedToDanger;
        private bool exitPathClearedBeforeEarthquake;
        private bool hasRecordedPreQuakeExitState;

        public int UniqueToppledCount => toppledObjectIds.Count;
        public int UniqueDisplacedCount => displacedObjectIds.Count;

        private void Start()
        {
            if (EarthquakeManager.Instance != null)
            {
                EarthquakeManager.Instance.OnEarthquakeStarted += HandleEarthquakeStarted;
            }
        }

        private void OnDestroy()
        {
            if (EarthquakeManager.Instance != null)
            {
                EarthquakeManager.Instance.OnEarthquakeStarted -= HandleEarthquakeStarted;
            }
        }

        private void HandleEarthquakeStarted()
        {
            exitPathClearedBeforeEarthquake = ExitObstacleInteractable.IsExitPathCleared;
            hasRecordedPreQuakeExitState = true;
        }

        private void Update()
        {
            EarthquakeManager eq = EarthquakeManager.Instance;
            if (eq == null || (eq.CurrentPhase != EarthquakePhase.Shaking && eq.CurrentPhase != EarthquakePhase.Evacuation))
            {
                return;
            }

            if (eq.CurrentPhase == EarthquakePhase.Shaking)
            {
                SafeZoneManager szm = SafeZoneManager.Instance;
                if (szm != null)
                {
                    if (szm.IsFullyProtected) usedSafeZoneCover = true;
                    if (szm.IsHeadNeckProtectedInPlace) usedInPlaceCover = true;
                    if (szm.IsInDangerZone) exposedToDanger = true;
                }
            }

            // Benzersiz nesne kimlikleriyle devrilen/düşen ve yer değiştiren eşyaları kaydet (çifte sayım olmaz)
            EarthquakePhysicsBody[] bodies = eq.PhysicsBodies;
            if (bodies == null) return;

            for (int i = 0; i < bodies.Length; i++)
            {
                EarthquakePhysicsBody body = bodies[i];
                if (body == null) continue;

                string uid = body.gameObject.name;
                if (body.HasMovedOrToppled)
                {
                    displacedObjectIds.Add(uid);
                }

                if (body.HasToppledOrFallen && toppledObjectIds.Add(uid))
                {
                    toppledDisplayNames.Add(string.IsNullOrEmpty(body.BodyDisplayName) ? uid : body.BodyDisplayName);
                }
            }
        }

        public void ResetLiveMetrics()
        {
            toppledObjectIds.Clear();
            displacedObjectIds.Clear();
            toppledDisplayNames.Clear();
            usedSafeZoneCover = false;
            usedInPlaceCover = false;
            exposedToDanger = false;
            exitPathClearedBeforeEarthquake = false;
            hasRecordedPreQuakeExitState = false;
        }

        /// <summary>
        /// Tamamlanan deneyimin bağımsız anlık görüntüsünü (snapshot) oluşturur.
        /// Gerçekte ölçülmemiş ölüm/yaralanma oranları üretmez; yalnızca gözlemlenebilir oyun verilerini kaydeder.
        /// </summary>
        public EarthquakeExperienceResult CaptureResultSnapshot(int experienceNumber, ScoreManager scoreManager)
        {
            bool clearedAtEnd = ExitObstacleInteractable.IsExitPathCleared;
            bool clearedBefore = hasRecordedPreQuakeExitState && exitPathClearedBeforeEarthquake;

            EarthquakeExperienceResult res = new EarthquakeExperienceResult
            {
                ExperienceNumber = experienceNumber,
                ToppledOrFallenCount = toppledObjectIds.Count,
                DisplacedObjectCount = displacedObjectIds.Count,
                ExitPathClearedBeforeEarthquake = clearedBefore,
                ExitPathCleared = clearedAtEnd,
                EarthquakeKitCollected = EarthquakeKitInteractable.IsKitCollected,
                EvacuationCompleted = true
            };

            for (int i = 0; i < toppledDisplayNames.Count; i++)
            {
                res.ToppledObjectNames.Add(toppledDisplayNames[i]);
            }

            EarthquakeManager eq = EarthquakeManager.Instance;
            if (eq != null)
            {
                res.ShakingDuration = eq.ShakingDuration;
                res.TotalSecurableCount = eq.TotalSecurableCount;
                res.SecuredFurnitureCount = eq.SecuredObjectCount;
            }

            SecurableObject[] allSecurable = FindObjectsOfType<SecurableObject>();
            for (int i = 0; i < allSecurable.Length; i++)
            {
                if (allSecurable[i] != null && allSecurable[i].IsSecured)
                {
                    res.SecuredObjectNames.Add(allSecurable[i].gameObject.name);
                }
            }

            SafeZoneManager szm = SafeZoneManager.Instance;
            if (szm != null)
            {
                res.ProtectedSeconds = szm.ProtectedSecondsDuringShaking;
                res.DangerSeconds = szm.DangerSecondsDuringShaking;
            }

            res.UsedSafeZoneDropCoverHold = usedSafeZoneCover && res.ProtectedSeconds >= 6.0f;
            res.UsedInPlaceHeadNeckCover = usedInPlaceCover && res.ProtectedSeconds >= 6.0f;
            res.ExposedToDangerZone = exposedToDanger && res.DangerSeconds >= 4.0f;

            if (scoreManager != null && experienceNumber == 2)
            {
                res.TotalScore = scoreManager.CurrentScore;
                res.ValidQuestionsAnsweredCount = scoreManager.ValidQuestionCount;
            }

            PopulateEducationalFeedbackLists(res);
            return res;
        }

        private static void PopulateEducationalFeedbackLists(EarthquakeExperienceResult res)
        {
            if (res.UsedSafeZoneDropCoverHold)
            {
                res.CorrectBehaviors.Add("Sarsıntı sırasında güvenli masa altında yeterli süre Çök-Kapan-Tutun uyguladın.");
            }
            else if (res.UsedInPlaceHeadNeckCover)
            {
                res.CorrectBehaviors.Add("Masa bulunmayan alanda koşmadan olduğun yerde baş ve boynunu korudun.");
            }
            else
            {
                res.ImprovementAreas.Add("Sarsıntı boyunca sağlam masa altında yeterli süre Çök-Kapan-Tutun (C/Ctrl + T) uygulanmalı.");
            }

            if (res.SecuredFurnitureCount > 0)
            {
                res.CorrectBehaviors.Add(string.Format("{0} riskli eşyayı önceden sabitleyerek devrilme riskini azalttın.", res.SecuredFurnitureCount));
            }
            else if (res.ExperienceNumber == 2)
            {
                res.ImprovementAreas.Add("Gardırop, monitör, kitaplık ve üst dolap gibi yüksek eşyalar deprem öncesinde sabitlenmeli.");
            }

            if (res.ExitPathClearedBeforeEarthquake)
            {
                res.CorrectBehaviors.Add("Ana çıkış kapısı önündeki engeli depremden önce kaldırarak tahliye yolunu açık tuttun.");
            }
            else if (res.ExitPathCleared)
            {
                res.ImprovementAreas.Add("Çıkış kapısı önündeki koli sarsıntı sonrasında kaldırıldı; engel depremden önce kenara alınmalıydı.");
            }
            else
            {
                res.ImprovementAreas.Add("Çıkış kapısı önündeki koli gibi engeller deprem öncesinde kenara kaldırılmalı.");
            }

            if (res.ExposedToDangerZone)
            {
                res.ImprovementAreas.Add("Sarsıntı sırasında pencere veya sabitlenmemiş devrilebilir eşya yakınında korunmasız kalındı.");
            }

            if (res.EarthquakeKitCollected)
            {
                res.CorrectBehaviors.Add("Deprem çantasını inceleyip tahliye için hazırladın.");
            }

            if (res.EvacuationCompleted)
            {
                res.CorrectBehaviors.Add("Sarsıntı sona erdikten sonra ana çıkış kapısından güvenli tahliyeyi tamamladın.");
            }
        }
    }
}
