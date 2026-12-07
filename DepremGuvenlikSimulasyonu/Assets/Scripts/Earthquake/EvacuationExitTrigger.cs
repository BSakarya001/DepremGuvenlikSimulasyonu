using UnityEngine;
using DepremSimulasyonu.Player;

namespace DepremSimulasyonu.Earthquake
{
    /// <summary>
    /// Ana çıkış kapısının dış eşiğinde bulunan tahliye tamamlama tetikleyicisi.
    /// Yalnızca Evacuation aşamasında oyuncu çıkış eşiğini geçtiğinde (hem OnTrigger hem de
    /// CharacterController için deterministik lokal OBB kontrolüyle) senaryoyu Completed durumuna geçirir.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class EvacuationExitTrigger : MonoBehaviour
    {
        private BoxCollider triggerCollider;
        private PlayerController cachedPlayer;

        private void Awake()
        {
            triggerCollider = GetComponent<BoxCollider>();
            if (triggerCollider != null)
            {
                triggerCollider.isTrigger = true;
            }

            // Ignore Raycast (Layer 2)
            if (gameObject.layer != 2)
            {
                gameObject.layer = 2;
            }
        }

        private void Start()
        {
            cachedPlayer = FindObjectOfType<PlayerController>();
        }

        private void Update()
        {
            EarthquakeManager manager = EarthquakeManager.Instance;
            if (manager == null || manager.CurrentPhase != EarthquakePhase.Evacuation)
            {
                return;
            }

            if (IsPlayerInsideTriggerBounds())
            {
                manager.CompleteEvacuation();
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            TryCompleteEvacuation(other);
        }

        private void OnTriggerStay(Collider other)
        {
            TryCompleteEvacuation(other);
        }

        private bool IsPlayerInsideTriggerBounds()
        {
            if (triggerCollider == null || !triggerCollider.enabled)
            {
                return false;
            }

            if (cachedPlayer == null)
            {
                cachedPlayer = FindObjectOfType<PlayerController>();
                if (cachedPlayer == null)
                {
                    return false;
                }
            }

            CharacterController cc = cachedPlayer.Controller;
            if (cc == null || !cc.enabled)
            {
                return false;
            }

            Vector3 capsuleWorldCenter = cachedPlayer.transform.TransformPoint(cc.center);
            Vector3 localPoint = transform.InverseTransformPoint(capsuleWorldCenter) - triggerCollider.center;
            Vector3 halfSize = triggerCollider.size * 0.5f;

            return Mathf.Abs(localPoint.x) <= halfSize.x &&
                   Mathf.Abs(localPoint.y) <= halfSize.y &&
                   Mathf.Abs(localPoint.z) <= halfSize.z;
        }

        private void TryCompleteEvacuation(Collider other)
        {
            if (other == null || EarthquakeManager.Instance == null)
            {
                return;
            }

            if (EarthquakeManager.Instance.CurrentPhase != EarthquakePhase.Evacuation)
            {
                return;
            }

            bool isPlayer = other.GetComponent<PlayerController>() != null ||
                            other.GetComponentInParent<PlayerController>() != null ||
                            other is CharacterController ||
                            other.CompareTag("Player");

            if (isPlayer)
            {
                EarthquakeManager.Instance.CompleteEvacuation();
            }
        }
    }
}
