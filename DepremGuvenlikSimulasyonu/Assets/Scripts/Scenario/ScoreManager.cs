using System;
using System.Collections.Generic;
using UnityEngine;
using DepremSimulasyonu.Dialogue;
using DepremSimulasyonu.Earthquake;
using DepremSimulasyonu.Interaction;

namespace DepremSimulasyonu.Scenario
{
    /// <summary>
    /// 2. Deneyim için 0–100 puanlık güvenlik puanlama yöneticisi.
    /// Kural tablosu:
    /// - Gardırobu sabitleme: +25
    /// - Monitörü sabitleme: +20
    /// - Çıkış engelini kaldırma: +20
    /// - Doğru Çök-Kapan-Tutun davranışı (yeterli süre): +25
    /// - İki farklı geçerli güvenlik sorusu: +5 x 2 = +10
    /// - Tehlikeli alanda korunmasız kalma (tek seferlik ceza): -15
    /// </summary>
    public class ScoreManager : MonoBehaviour
    {
        public const int PointsWardrobe = 25;
        public const int PointsMonitor = 20;
        public const int PointsExitObstacle = 20;
        public const int PointsDropCoverHold = 25;
        public const int PointsPerValidQuestion = 5;
        public const int MaxScoredQuestions = 2;
        public const int PenaltyDangerZone = -15;

        public const float RequiredProtectionSeconds = 6.0f;
        public const float DangerPenaltyThresholdSeconds = 4.0f;

        public event Action<int> OnScoreChanged;

        private bool isScoringEnabled;
        private int rawScore;
        private int currentScore;

        private readonly HashSet<string> awardedTaskIds = new HashSet<string>();
        private readonly HashSet<string> scoredQuestionKeys = new HashSet<string>();

        private bool subscribedStatic;
        private bool subscribedDialogue;
        private bool subscribedEarthquake;

        public bool IsScoringEnabled => isScoringEnabled;
        public int CurrentScore => currentScore;
        public bool IsWardrobeSecured => awardedTaskIds.Contains("task_wardrobe");
        public bool IsMonitorSecured => awardedTaskIds.Contains("task_monitor");
        public bool IsExitObstacleCleared => awardedTaskIds.Contains("task_exit_obstacle");
        public bool IsDropCoverHoldAwarded => awardedTaskIds.Contains("task_drop_cover_hold");
        public bool IsDangerPenaltyApplied => awardedTaskIds.Contains("penalty_danger_zone");
        public int ValidQuestionCount => scoredQuestionKeys.Count;

        public int CompletedCoreTaskCount
        {
            get
            {
                int count = 0;
                if (IsWardrobeSecured) count++;
                if (IsMonitorSecured) count++;
                if (IsExitObstacleCleared) count++;
                if (IsDropCoverHoldAwarded) count++;
                if (ValidQuestionCount >= MaxScoredQuestions) count++;
                return count;
            }
        }

        private void OnEnable()
        {
            SubscribeEvents();
        }

        private void Start()
        {
            SubscribeEvents();
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
        }

        public void SetScoringEnabled(bool enabled)
        {
            isScoringEnabled = enabled;
            if (enabled)
            {
                SubscribeEvents();
            }
            NotifyScoreChanged();
        }

        public void ResetScore()
        {
            rawScore = 0;
            currentScore = 0;
            awardedTaskIds.Clear();
            scoredQuestionKeys.Clear();
            NotifyScoreChanged();
        }

        /// <summary>
        /// Sarsıntı sona erdiğinde SafeZoneManager verilerine göre Çök-Kapan-Tutun (+25)
        /// ve tehlikeli alan cezasını (-15) tek seferlik olarak değerlendirir.
        /// </summary>
        public void EvaluateShakingBehaviorOnce()
        {
            if (!isScoringEnabled)
            {
                return;
            }

            SafeZoneManager szm = SafeZoneManager.Instance;
            if (szm == null)
            {
                return;
            }

            bool achievedValidProtection = szm.ProtectedSecondsDuringShaking >= RequiredProtectionSeconds;
            if (achievedValidProtection)
            {
                TryAwardOnce("task_drop_cover_hold", PointsDropCoverHold);
            }

            if (!achievedValidProtection && szm.DangerSecondsDuringShaking >= DangerPenaltyThresholdSeconds)
            {
                TryAwardOnce("penalty_danger_zone", PenaltyDangerZone);
            }
        }

        private void SubscribeEvents()
        {
            if (!subscribedStatic)
            {
                SecurableObject.OnObjectSecured += HandleObjectSecured;
                ExitObstacleInteractable.OnObstacleCleared += HandleObstacleCleared;
                subscribedStatic = true;
            }

            if (!subscribedDialogue && DialogueManager.Instance != null)
            {
                DialogueManager.Instance.OnEducationalInteractionCompleted += HandleEducationalQuestionCompleted;
                subscribedDialogue = true;
            }

            if (!subscribedEarthquake && EarthquakeManager.Instance != null)
            {
                EarthquakeManager.Instance.OnEarthquakeEnded += HandleEarthquakeEnded;
                subscribedEarthquake = true;
            }
        }

        private void UnsubscribeEvents()
        {
            if (subscribedStatic)
            {
                SecurableObject.OnObjectSecured -= HandleObjectSecured;
                ExitObstacleInteractable.OnObstacleCleared -= HandleObstacleCleared;
                subscribedStatic = false;
            }

            if (subscribedDialogue)
            {
                if (DialogueManager.Instance != null)
                {
                    DialogueManager.Instance.OnEducationalInteractionCompleted -= HandleEducationalQuestionCompleted;
                }
                subscribedDialogue = false;
            }

            if (subscribedEarthquake)
            {
                if (EarthquakeManager.Instance != null)
                {
                    EarthquakeManager.Instance.OnEarthquakeEnded -= HandleEarthquakeEnded;
                }
                subscribedEarthquake = false;
            }
        }

        private void HandleObjectSecured(SecurableObject obj)
        {
            if (!isScoringEnabled || obj == null)
            {
                return;
            }

            string objName = obj.gameObject.name;
            if (string.Equals(objName, "Wardrobe_Bedroom", StringComparison.Ordinal))
            {
                TryAwardOnce("task_wardrobe", PointsWardrobe);
            }
            else if (string.Equals(objName, "Monitor_Bedroom", StringComparison.Ordinal))
            {
                TryAwardOnce("task_monitor", PointsMonitor);
            }
            else
            {
                // Diğer sabitlenen eşyalar da HUD'da sabitlenen eşya sayısını güncellemek için bildirim tetikler
                NotifyScoreChanged();
            }
        }

        private void HandleObstacleCleared(ExitObstacleInteractable obstacle)
        {
            if (!isScoringEnabled)
            {
                return;
            }

            TryAwardOnce("task_exit_obstacle", PointsExitObstacle);
        }

        private void HandleEducationalQuestionCompleted(string uniqueQuestionKey)
        {
            if (!isScoringEnabled || string.IsNullOrEmpty(uniqueQuestionKey))
            {
                return;
            }

            if (scoredQuestionKeys.Count >= MaxScoredQuestions)
            {
                return;
            }

            if (scoredQuestionKeys.Add(uniqueQuestionKey))
            {
                ApplyDelta(PointsPerValidQuestion);
            }
        }

        private void HandleEarthquakeEnded()
        {
            EvaluateShakingBehaviorOnce();
        }

        private void TryAwardOnce(string taskId, int delta)
        {
            if (awardedTaskIds.Add(taskId))
            {
                ApplyDelta(delta);
            }
        }

        private void ApplyDelta(int delta)
        {
            rawScore += delta;
            currentScore = Mathf.Clamp(rawScore, 0, 100);
            NotifyScoreChanged();
        }

        private void NotifyScoreChanged()
        {
            if (OnScoreChanged != null)
            {
                OnScoreChanged(currentScore);
            }
        }
    }
}
