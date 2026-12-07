using UnityEngine;

namespace DepremSimulasyonu.Interaction
{
    /// <summary>
    /// Sahnedeki etkileşimli nesneler (kapılar, görev eşyaları, inceleme nesneleri) için temel MonoBehaviour sınıfı.
    /// </summary>
    public class InteractableObject : MonoBehaviour, IInteractable
    {
        [Header("Etkileşim Ayarları")]
        [SerializeField] protected string objectTitle = "Nesne";
        [SerializeField] protected string actionText = "İncele";
        [SerializeField] protected string inspectionFeedbackMessage = "";
        [SerializeField] protected bool isInteractable = true;

        private MeshRenderer[] _childContactShadowRenderers;
        private Vector3 _initialPosition;
        private bool _hasContactShadows;

        protected virtual void Awake()
        {
            _initialPosition = transform.position;
            MeshRenderer[] allRenderers = GetComponentsInChildren<MeshRenderer>(true);
            int shadowCount = 0;
            for (int i = 0; i < allRenderers.Length; i++)
            {
                if (allRenderers[i] != null && allRenderers[i].gameObject.name.StartsWith("ContactShadow_", System.StringComparison.Ordinal))
                {
                    shadowCount++;
                }
            }

            if (shadowCount > 0)
            {
                _childContactShadowRenderers = new MeshRenderer[shadowCount];
                int idx = 0;
                for (int i = 0; i < allRenderers.Length; i++)
                {
                    if (allRenderers[i] != null && allRenderers[i].gameObject.name.StartsWith("ContactShadow_", System.StringComparison.Ordinal))
                    {
                        _childContactShadowRenderers[idx++] = allRenderers[i];
                    }
                }
                _hasContactShadows = true;
            }
        }

        protected virtual void LateUpdate()
        {
            if (!_hasContactShadows) return;

            // Deprem sırasında gardırop gibi devrilebilir nesneler eğildiğinde (>~2.5°) veya yerinden kaydığında
            // zemin ve duvar temas gölgesi panellerinin havada veya eğik kalmasını önlemek için otomatik gizle.
            bool isUprightAndGrounded = (Vector3.Dot(transform.up, Vector3.up) >= 0.9990f) &&
                                        ((transform.position - _initialPosition).sqrMagnitude <= 0.0004f);

            for (int i = 0; i < _childContactShadowRenderers.Length; i++)
            {
                MeshRenderer mr = _childContactShadowRenderers[i];
                if (mr != null && mr.enabled != isUprightAndGrounded)
                {
                    mr.enabled = isUprightAndGrounded;
                }
            }
        }

        public virtual string GetInteractionPrompt()
        {
            if (!isInteractable)
            {
                return string.Empty;
            }
            return string.Format("[E] {0} - {1}", objectTitle, actionText);
        }

        public virtual bool CanInteract()
        {
            return isInteractable && gameObject.activeInHierarchy;
        }

        public virtual void Interact()
        {
            if (!CanInteract())
            {
                return;
            }

            if (!string.IsNullOrEmpty(inspectionFeedbackMessage) && InteractionManager.Instance != null)
            {
                InteractionManager.Instance.ShowFeedbackMessage(inspectionFeedbackMessage, 4.0f);
            }
        }
    }
}
