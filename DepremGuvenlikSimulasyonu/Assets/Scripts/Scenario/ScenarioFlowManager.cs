using System;
using UnityEngine;
using DepremSimulasyonu.Dialogue;
using DepremSimulasyonu.Earthquake;
using DepremSimulasyonu.Interaction;
using DepremSimulasyonu.Player;

namespace DepremSimulasyonu.Scenario
{
    /// <summary>
    /// İki aşamalı deprem deneyiminin merkezi akış yöneticisi:
    /// 1) Hazırlıksız Ev -> 1. Sonuç Ekranı -> 2) Bilinçli ve Hazırlıklı Ev (Puanlı) -> Nihai Karşılaştırma Ekranı.
    /// F7 tüm deneyimi sıfırlar; 1. deneyimden 2. deneyime geçişte 1. deneyimin sonuçları korunur.
    /// </summary>
    public class ScenarioFlowManager : MonoBehaviour
    {
        public static ScenarioFlowManager Instance { get; private set; }

        [Header("2. Deneyim Hazırlık Onayı Kısayolu")]
        [SerializeField] private KeyCode confirmPreparationKey = KeyCode.H;

        public event Action<ScenarioStage> OnStageChanged;

        private ScenarioStage currentStage = ScenarioStage.Experience1_Unprepared;
        private bool isPreparationConfirmedInStage2;
        private bool isTransitioningInternal;

        private EarthquakeExperienceResult firstExperienceResult;
        private EarthquakeExperienceResult secondExperienceResult;

        private ExperienceMetricsTracker metricsTracker;
        private ScoreManager scoreManager;
        private ScoreHudController scoreHud;
        private ComparisonResultController comparisonController;
        private EarthquakeHudController earthquakeHud;
        private PlayerController playerController;

        public ScenarioStage CurrentStage => currentStage;
        public bool IsPreparationConfirmedInStage2 => isPreparationConfirmedInStage2;
        public EarthquakeExperienceResult FirstExperienceResult => firstExperienceResult;
        public EarthquakeExperienceResult SecondExperienceResult => secondExperienceResult;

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
            SubscribeEvents();
            EnterFirstExperienceStage(false);
        }

        private void OnDestroy()
        {
            UnsubscribeEvents();
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            // 2. deneyim hazırlık aşamasında oyuncu [H] tuşuyla da "Hazırlığımı Tamamladım" onayı verebilir
            // (diyalog açıkken yanlışlıkla tetiklenmez)
            if (currentStage == ScenarioStage.Experience2_Prepared &&
                !isPreparationConfirmedInStage2 &&
                EarthquakeManager.Instance != null &&
                EarthquakeManager.Instance.CurrentPhase == EarthquakePhase.Preparation &&
                (DialogueManager.Instance == null || !DialogueManager.Instance.IsDialogueOpen) &&
                Input.GetKeyDown(confirmPreparationKey))
            {
                ConfirmPreparationCompleted();
            }
        }

        private void CacheReferences()
        {
            metricsTracker = GetComponent<ExperienceMetricsTracker>();
            scoreManager = GetComponent<ScoreManager>();
            scoreHud = GetComponent<ScoreHudController>();
            comparisonController = GetComponent<ComparisonResultController>();
            earthquakeHud = FindObjectOfType<EarthquakeHudController>();
            playerController = FindObjectOfType<PlayerController>();
        }

        private void SubscribeEvents()
        {
            if (EarthquakeManager.Instance != null)
            {
                EarthquakeManager.Instance.OnEvacuationCompleted += HandleEvacuationCompleted;
                EarthquakeManager.Instance.OnEarthquakeStarted += HandleEarthquakeStarted;
                EarthquakeManager.Instance.OnScenarioReset += HandleFullScenarioResetFromF7;
            }
        }

        private void UnsubscribeEvents()
        {
            if (EarthquakeManager.Instance != null)
            {
                EarthquakeManager.Instance.OnEvacuationCompleted -= HandleEvacuationCompleted;
                EarthquakeManager.Instance.OnEarthquakeStarted -= HandleEarthquakeStarted;
                EarthquakeManager.Instance.OnScenarioReset -= HandleFullScenarioResetFromF7;
            }
        }

        private void EnterFirstExperienceStage(bool resetWorld)
        {
            currentStage = ScenarioStage.Experience1_Unprepared;
            isPreparationConfirmedInStage2 = false;
            firstExperienceResult = null;
            secondExperienceResult = null;

            if (comparisonController != null) comparisonController.HideAllResultPanels();
            if (metricsTracker != null) metricsTracker.ResetLiveMetrics();

            // 1. Deneyim: konuşan nesneler, mobilya sabitleme ve puanlama devre dışı
            SecurableObject.IsSecuringEnabled = false;
            if (DialogueManager.Instance != null) DialogueManager.Instance.SetDialogueSystemEnabled(false);
            if (scoreManager != null)
            {
                scoreManager.ResetScore();
                scoreManager.SetScoringEnabled(false);
            }
            if (scoreHud != null) scoreHud.SetHudVisible(false);

            if (resetWorld && EarthquakeManager.Instance != null)
            {
                EarthquakeManager.Instance.ResetWorldOnly(true);
            }
            else if (EarthquakeManager.Instance != null)
            {
                EarthquakeManager.Instance.SetAutoStartEnabled(true, true);
            }

            if (playerController != null)
            {
                playerController.SetControlEnabled(true);
            }

            if (earthquakeHud != null)
            {
                earthquakeHud.SetStageContext(
                    "1/2 – HAZIRLIKSIZ DEPREM DENEYİMİ",
                    false,
                    "Odaları serbestçe gez. Önlem alınmamış evde deprem her an başlayabilir.");
            }

            if (OnStageChanged != null) OnStageChanged(currentStage);
        }

        /// <summary>
        /// 1. deneyim sonuç ekranındaki "İkinci Deneyime Geç" butonundan çağrılır.
        /// 1. deneyimin sonuçlarını koruyarak evi ve oyuncuyu sıfırlar, konuşan nesneleri ve puanlamayı açar.
        /// </summary>
        public void ProceedToSecondExperience()
        {
            if (currentStage != ScenarioStage.Experience1_Results || isTransitioningInternal)
            {
                return;
            }

            isTransitioningInternal = true;
            currentStage = ScenarioStage.Experience2_Prepared;
            isPreparationConfirmedInStage2 = false;
            secondExperienceResult = null;

            if (comparisonController != null) comparisonController.HideAllResultPanels();
            if (metricsTracker != null) metricsTracker.ResetLiveMetrics();

            // Mevcut sıfırlama mekanizmasıyla evi, eşyaları, kapıları ve oyuncuyu sıfırla (1. deneyim kaydı korunur)
            // 2. deneyimde oyuncu "Hazırlığımı Tamamladım" diyene kadar otomatik zamanlayıcı duraklatılır.
            if (EarthquakeManager.Instance != null)
            {
                EarthquakeManager.Instance.ResetWorldOnly(
                    false,
                    "2/2 Hazırlıklı Deneyim: Eşyalarla konuş [F], önlemleri al [E]. İkinci deprem sen [H] tuşuna basana kadar başlamaz.");
            }

            SecurableObject.IsSecuringEnabled = true;
            if (DialogueManager.Instance != null) DialogueManager.Instance.SetDialogueSystemEnabled(true);
            if (scoreManager != null)
            {
                scoreManager.ResetScore();
                scoreManager.SetScoringEnabled(true);
            }
            if (scoreHud != null)
            {
                scoreHud.SetHudVisible(true);
                scoreHud.SetPreparationConfirmedState(false);
                scoreHud.RefreshHud();
            }

            if (playerController != null)
            {
                playerController.SetControlEnabled(true);
            }

            if (earthquakeHud != null)
            {
                earthquakeHud.SetStageContext(
                    "2/2 – HAZIRLIKLI DEPREM DENEYİMİ",
                    true,
                    "Eşyalarla konuş [F], önlemleri al [E]. İkinci deprem [H] onayına kadar başlamaz.");
            }

            isTransitioningInternal = false;
            if (OnStageChanged != null) OnStageChanged(currentStage);
        }

        /// <summary>
        /// 2. deneyimde oyuncu hazırlığını tamamladığında otomatik deprem başlangıç zamanlayıcısını devreye alır.
        /// </summary>
        public void ConfirmPreparationCompleted()
        {
            if (currentStage != ScenarioStage.Experience2_Prepared || isPreparationConfirmedInStage2)
            {
                return;
            }

            if (EarthquakeManager.Instance == null || EarthquakeManager.Instance.CurrentPhase != EarthquakePhase.Preparation)
            {
                return;
            }

            isPreparationConfirmedInStage2 = true;
            EarthquakeManager.Instance.SetAutoStartEnabled(true, true);

            if (scoreHud != null)
            {
                scoreHud.SetPreparationConfirmedState(true);
                scoreHud.RefreshHud();
            }

            if (earthquakeHud != null)
            {
                earthquakeHud.SetStageContext(
                    "2/2 – HAZIRLIKLI DEPREM DENEYİMİ",
                    true,
                    "Hazırlık tamamlandı. Deprem her an başlayabilir.");
            }

            if (InteractionManager.Instance != null)
            {
                InteractionManager.Instance.ShowFeedbackMessage(
                    "Hazırlık tamamlandı. Deprem her an başlayabilir.",
                    5.5f);
            }
        }

        /// <summary>
        /// Karşılaştırma ekranındaki "Tekrar Oyna" butonundan çağrılır: iki deneyimi de tamamen sıfırlar.
        /// </summary>
        public void RestartFullSimulation()
        {
            if (EarthquakeManager.Instance != null)
            {
                EarthquakeManager.Instance.ResetScenario();
            }
            else
            {
                EnterFirstExperienceStage(false);
            }
        }

        private void HandleEarthquakeStarted()
        {
            if (currentStage == ScenarioStage.Experience2_Prepared)
            {
                isPreparationConfirmedInStage2 = true;
                if (scoreHud != null)
                {
                    scoreHud.SetPreparationConfirmedState(true);
                }
            }
        }

        private void HandleEvacuationCompleted()
        {
            if (currentStage == ScenarioStage.Experience1_Unprepared)
            {
                firstExperienceResult = metricsTracker != null
                    ? metricsTracker.CaptureResultSnapshot(1, null)
                    : new EarthquakeExperienceResult { ExperienceNumber = 1, EvacuationCompleted = true };

                currentStage = ScenarioStage.Experience1_Results;

                if (playerController != null) playerController.SetControlEnabled(false);
                if (comparisonController != null) comparisonController.ShowFirstExperienceSummary(firstExperienceResult);
                if (OnStageChanged != null) OnStageChanged(currentStage);
            }
            else if (currentStage == ScenarioStage.Experience2_Prepared)
            {
                if (scoreManager != null) scoreManager.EvaluateShakingBehaviorOnce();

                secondExperienceResult = metricsTracker != null
                    ? metricsTracker.CaptureResultSnapshot(2, scoreManager)
                    : new EarthquakeExperienceResult { ExperienceNumber = 2, EvacuationCompleted = true };

                currentStage = ScenarioStage.Experience2_Comparison;

                if (scoreHud != null) scoreHud.SetHudVisible(false);
                if (playerController != null) playerController.SetControlEnabled(false);
                if (comparisonController != null) comparisonController.ShowFinalComparison(firstExperienceResult, secondExperienceResult);
                if (OnStageChanged != null) OnStageChanged(currentStage);
            }
        }

        private void HandleFullScenarioResetFromF7()
        {
            if (isTransitioningInternal)
            {
                return;
            }

            // F7 tüm iki aşamalı deneyimi temiz biçimde 1. Deneyim başlangıcına döndürür
            EnterFirstExperienceStage(false);
        }
    }
}
