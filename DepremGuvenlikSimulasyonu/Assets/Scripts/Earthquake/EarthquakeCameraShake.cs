using UnityEngine;

namespace DepremSimulasyonu.Earthquake
{
    /// <summary>
    /// Deprem sarsıntısı sırasında kameraya kontrollü ve akıcı yerel konum/rotasyon titreşimi uygular.
    /// LateUpdate içinde çalıştığı için PlayerController'ın fare bakışı ve çömelme göz yüksekliği ile
    /// çakışmaz, CharacterController'ı hareket ettirmez ve sarsıntı bitince sıfırlanır.
    /// </summary>
    public class EarthquakeCameraShake : MonoBehaviour
    {
        [Header("Sarsıntı Genlik Ayarları")]
        [SerializeField] private Vector3 maxPositionAmplitude = new Vector3(0.042f, 0.030f, 0.024f);
        [SerializeField] private Vector3 maxRotationAmplitude = new Vector3(1.5f, 1.1f, 2.0f);
        [SerializeField] private float noiseFrequency = 9.5f;
        [SerializeField] private float secondaryWaveFrequency = 3.2f;

        private float noiseTime;
        private bool isShakingActive;

        private void LateUpdate()
        {
            EarthquakeManager manager = EarthquakeManager.Instance;
            float intensity = (manager != null && manager.CurrentPhase == EarthquakePhase.Shaking)
                ? manager.CurrentIntensity
                : 0f;

            if (intensity <= 0.0001f)
            {
                isShakingActive = false;
                return;
            }

            isShakingActive = true;
            noiseTime += Time.deltaTime * noiseFrequency;

            float lowWave = Mathf.Sin(Time.time * secondaryWaveFrequency * Mathf.PI * 2f) * 0.25f;

            float nx = (Mathf.PerlinNoise(noiseTime, 11.3f) * 2f - 1f) + lowWave;
            float ny = (Mathf.PerlinNoise(27.7f, noiseTime) * 2f - 1f) * 0.85f;
            float nz = (Mathf.PerlinNoise(noiseTime * 0.8f, 43.1f) * 2f - 1f) * 0.75f;

            float rx = (Mathf.PerlinNoise(noiseTime * 0.9f, 71.5f) * 2f - 1f);
            float ry = (Mathf.PerlinNoise(89.2f, noiseTime * 0.85f) * 2f - 1f);
            float rz = (Mathf.PerlinNoise(noiseTime * 0.7f, 107.9f) * 2f - 1f) + lowWave * 0.6f;

            Vector3 posOffset = new Vector3(
                nx * maxPositionAmplitude.x * intensity,
                ny * maxPositionAmplitude.y * intensity,
                nz * maxPositionAmplitude.z * intensity
            );

            Quaternion rotOffset = Quaternion.Euler(
                rx * maxRotationAmplitude.x * intensity,
                ry * maxRotationAmplitude.y * intensity,
                rz * maxRotationAmplitude.z * intensity
            );

            // PlayerController.Update() her karede temel localPosition ve localRotation'ı kurar;
            // burada eklemeli (additive) olarak uygulanması sürüklenme (drift) oluşmasını önler.
            transform.localPosition += posOffset;
            transform.localRotation = transform.localRotation * rotOffset;
        }

        public bool IsShakingActive => isShakingActive;

        public void ResetShakeState()
        {
            noiseTime = 0f;
            isShakingActive = false;
        }
    }
}
