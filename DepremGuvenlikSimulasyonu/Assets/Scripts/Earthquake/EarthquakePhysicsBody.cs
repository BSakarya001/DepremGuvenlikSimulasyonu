using UnityEngine;
using DepremSimulasyonu.Interaction;

namespace DepremSimulasyonu.Earthquake
{
    /// <summary>
    /// Deprem sırasındaki fiziksel tepki profili.
    /// Her nesne boyutuna, kütlesine ve konumuna göre doğal ve çeşitlendirilmiş tepki verir.
    /// </summary>
    public enum EarthquakeMotionMode
    {
        /// <summary>Yüksek/ağır mobilyalar (gardırop, kitaplık, TV, buzdolabı, üst dolap): yatay sarsıntı + devrilme torku.</summary>
        ToppleFurniture = 0,

        /// <summary>Hafif zemin mobilyaları (sandalye, sehpa): ağırlıklı yatay kayma ve hafif sallanma/eğilme.</summary>
        SlideAndTilt = 1,

        /// <summary>Masa/raf/tezgâh üstü küçük eşyalar (lamba, kitap, bardak, tabak, tencere, çanta): titreşim, kayma ve kenardan düşme.</summary>
        TabletopProp = 2,

        /// <summary>Duvara asılı çerçeveli nesneler (tablolar, ayna): önce sallanma/eğilme, sabitlenmemişse duvardan ayrılıp düşme.</summary>
        WallHanging = 3
    }

    /// <summary>
    /// Deprem sırasında kontrollü devrilme, kayma veya düşme davranışı gösteren mobilya ve küçük eşyalar.
    /// Hazırlık aşamasında isKinematic = true kalır; sabitlenmiş nesneler veya alınmış deprem çantası hareket etmez.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class EarthquakePhysicsBody : MonoBehaviour
    {
        [Header("Fizik Davranış Ayarları")]
        [SerializeField] private string bodyDisplayName = "Eşya";
        [SerializeField] private EarthquakeMotionMode motionMode = EarthquakeMotionMode.ToppleFurniture;
        [SerializeField] private bool isSmallProp = false;
        [SerializeField] private Vector3 pushDirectionWorld = new Vector3(0f, 0f, -1f);
        [SerializeField] private float activationDelaySeconds = 1.5f;
        [SerializeField] private float horizontalAcceleration = 2.4f;
        [SerializeField] private float toppleTorqueFactor = 1.35f;
        [SerializeField] private float oscillationFrequency = 5.2f;
        [SerializeField] private float maxLinearSpeed = 3.0f;
        [SerializeField] private float maxAngularSpeed = 4.4f;
        [SerializeField] private float impactSoundThreshold = 0.75f;
        [SerializeField] private float dangerRadiusMeters = 1.45f;

        [Header("Temas Gölgesi (Opsiyonel Kardeş/Alt Nesne)")]
        [SerializeField] private MeshRenderer linkedContactShadow;

        private Rigidbody cachedRigidbody;
        private SecurableObject securableObject;
        private EarthquakeKitInteractable kitInteractable;
        private MeshRenderer[] childContactShadows;

        private Vector3 initialLocalPosition;
        private Quaternion initialLocalRotation;
        private bool initialTransformCached;
        private bool hasActivatedThisQuake;
        private bool hasMovedOrToppled;
        private bool hasToppledOrFallen;
        private bool shadowsHidden;
        private float lastImpactSoundTime = -10f;
        private float lateralPhaseOffset;
        private float directionYawOffsetRad;

        public string BodyDisplayName => bodyDisplayName;
        public EarthquakeMotionMode MotionMode => motionMode;
        public bool IsSmallProp => isSmallProp;
        public float DangerRadiusMeters => dangerRadiusMeters;
        public bool HasMovedOrToppled => hasMovedOrToppled;
        public bool HasToppledOrFallen => hasToppledOrFallen;
        public bool IsSecured => securableObject != null && securableObject.IsSecured;
        public bool IsUnsecuredFurnitureRisk => !isSmallProp && motionMode != EarthquakeMotionMode.SlideAndTilt && !IsSecured;
        public bool IsActiveDynamic => cachedRigidbody != null && !cachedRigidbody.isKinematic;

        private void Awake()
        {
            CacheReferences();
            CacheInitialTransform();
            CacheContactShadows();
            SetKinematicSafe(true);

            int seed = ComputeStableNameHash(gameObject.name);
            lateralPhaseOffset = (seed % 97) * 0.0648f;
            directionYawOffsetRad = (((seed / 7) % 11) - 5) * 0.055f; // +-~15 derece doğal ve iki deneyimde tutarlı yön çeşitliliği
        }

        private static int ComputeStableNameHash(string name)
        {
            if (string.IsNullOrEmpty(name)) return 17;
            int hash = 23;
            for (int i = 0; i < name.Length; i++)
            {
                hash = hash * 31 + name[i];
            }
            return Mathf.Abs(hash);
        }

        private void CacheReferences()
        {
            if (cachedRigidbody == null)
            {
                cachedRigidbody = GetComponent<Rigidbody>();
            }
            if (securableObject == null)
            {
                securableObject = GetComponent<SecurableObject>();
            }
            if (kitInteractable == null)
            {
                kitInteractable = GetComponent<EarthquakeKitInteractable>();
            }
        }

        private void CacheInitialTransform()
        {
            if (!initialTransformCached)
            {
                initialLocalPosition = transform.localPosition;
                initialLocalRotation = transform.localRotation;
                initialTransformCached = true;
            }
        }

        private void CacheContactShadows()
        {
            MeshRenderer[] all = GetComponentsInChildren<MeshRenderer>(true);
            int count = 0;
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].gameObject.name.StartsWith("ContactShadow_", System.StringComparison.Ordinal))
                {
                    count++;
                }
            }

            if (count > 0)
            {
                childContactShadows = new MeshRenderer[count];
                int idx = 0;
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i] != null && all[i].gameObject.name.StartsWith("ContactShadow_", System.StringComparison.Ordinal))
                    {
                        childContactShadows[idx++] = all[i];
                    }
                }
            }
        }

        public void ConfigurePhysicsBody(
            string displayName,
            bool smallProp,
            Vector3 worldPushDir,
            float delaySeconds,
            float horizAccel,
            float torqueFactor,
            float dangerRadius)
        {
            EarthquakeMotionMode inferredMode = smallProp
                ? EarthquakeMotionMode.TabletopProp
                : EarthquakeMotionMode.ToppleFurniture;

            ConfigurePhysicsBodyAdvanced(
                displayName,
                inferredMode,
                smallProp,
                worldPushDir,
                delaySeconds,
                horizAccel,
                torqueFactor,
                smallProp ? 6.4f : 4.8f,
                smallProp ? 2.8f : 3.0f,
                dangerRadius,
                null);
        }

        public void ConfigurePhysicsBodyAdvanced(
            string displayName,
            EarthquakeMotionMode mode,
            bool smallProp,
            Vector3 worldPushDir,
            float delaySeconds,
            float horizAccel,
            float torqueFactor,
            float oscFreq,
            float maxSpeed,
            float dangerRadius,
            MeshRenderer externalContactShadow)
        {
            bodyDisplayName = displayName;
            motionMode = mode;
            isSmallProp = smallProp;
            pushDirectionWorld = worldPushDir.sqrMagnitude > 0.001f ? worldPushDir.normalized : Vector3.back;
            activationDelaySeconds = Mathf.Max(0.15f, delaySeconds);
            horizontalAcceleration = Mathf.Max(0.2f, horizAccel);
            toppleTorqueFactor = Mathf.Max(0f, torqueFactor);
            oscillationFrequency = Mathf.Clamp(oscFreq, 2.5f, 9.0f);
            maxLinearSpeed = Mathf.Clamp(maxSpeed, 1.4f, 3.4f);
            dangerRadiusMeters = Mathf.Max(0.4f, dangerRadius);

            if (externalContactShadow != null)
            {
                linkedContactShadow = externalContactShadow;
            }

            CacheReferences();
            if (cachedRigidbody != null)
            {
                cachedRigidbody.isKinematic = true;
                cachedRigidbody.useGravity = true;
                cachedRigidbody.interpolation = RigidbodyInterpolation.Interpolate;

                // Küçük ve duvardan düşen nesnelerde zemin/tezgâh geçişini önlemek için hafif ContinuousSpeculative kullan
                cachedRigidbody.collisionDetectionMode =
                    (mode == EarthquakeMotionMode.TabletopProp || mode == EarthquakeMotionMode.WallHanging)
                        ? CollisionDetectionMode.ContinuousSpeculative
                        : CollisionDetectionMode.Discrete;
            }
        }

        /// <summary>
        /// EarthquakeManager.FixedUpdate tarafından yalnızca Shaking aşamasında çağrılır.
        /// </summary>
        public void TickEarthquakePhysics(float elapsedShakeTime, float intensity, float fixedDt)
        {
            if (cachedRigidbody == null)
            {
                return;
            }

            // Alınmış deprem çantası fizik nedeniyle asla yeniden aktifleşmez veya görünmez
            if (kitInteractable != null && kitInteractable.Collected)
            {
                if (!cachedRigidbody.isKinematic)
                {
                    SetKinematicSafe(true);
                }
                return;
            }

            // Sabitlenmiş mobilyalar/tablolar/ayna sarsıntı boyunca kesinlikle kinematik kalır ve devrilmez.
            if (IsSecured)
            {
                if (!cachedRigidbody.isKinematic)
                {
                    SetKinematicSafe(true);
                }
                return;
            }

            if (elapsedShakeTime < activationDelaySeconds || intensity <= 0.05f)
            {
                return;
            }

            if (!hasActivatedThisQuake)
            {
                hasActivatedThisQuake = true;
                cachedRigidbody.isKinematic = false;
                cachedRigidbody.useGravity = true;
                cachedRigidbody.WakeUp();

                // Duvar tabloları ve ayna duvardan ayrılırken küçük bir öne bırakma itkisi alır
                if (motionMode == EarthquakeMotionMode.WallHanging)
                {
                    Vector3 baseDir = GetJitteredPushDirection();
                    cachedRigidbody.AddForce(baseDir * (0.45f * intensity), ForceMode.VelocityChange);
                    cachedRigidbody.AddTorque(Vector3.Cross(Vector3.up, baseDir) * (0.65f * cachedRigidbody.mass), ForceMode.Impulse);
                }
            }

            if (cachedRigidbody.isKinematic)
            {
                return;
            }

            Vector3 dir = GetJitteredPushDirection();
            Vector3 perp = Vector3.Cross(Vector3.up, dir).normalized;

            float wave1 = Mathf.Sin(elapsedShakeTime * oscillationFrequency + lateralPhaseOffset);
            float wave2 = Mathf.Cos(elapsedShakeTime * (oscillationFrequency * 0.63f) + lateralPhaseOffset * 1.7f);

            switch (motionMode)
            {
                case EarthquakeMotionMode.ToppleFurniture:
                {
                    Vector3 accel = (dir * (0.70f + 0.35f * Mathf.Abs(wave1)) + perp * (wave2 * 0.42f))
                                    * (horizontalAcceleration * intensity);
                    cachedRigidbody.AddForce(accel, ForceMode.Acceleration);

                    if (toppleTorqueFactor > 0.01f && Vector3.Dot(transform.up, Vector3.up) > 0.35f)
                    {
                        Vector3 torqueAxis = Vector3.Cross(Vector3.up, dir).normalized;
                        float torqueMag = toppleTorqueFactor * intensity * cachedRigidbody.mass;
                        cachedRigidbody.AddTorque(torqueAxis * torqueMag, ForceMode.Force);
                    }
                    break;
                }

                case EarthquakeMotionMode.SlideAndTilt:
                {
                    // Çift yönlü sismik kayma + hafif devrilme eğilimi (her nesne zorla takla atmaz)
                    Vector3 accel = (dir * (0.32f + 0.78f * wave1) + perp * (wave2 * 0.65f))
                                    * (horizontalAcceleration * intensity);
                    cachedRigidbody.AddForce(accel, ForceMode.Acceleration);

                    if (toppleTorqueFactor > 0.01f && Vector3.Dot(transform.up, Vector3.up) > 0.55f)
                    {
                        Vector3 torqueAxis = Vector3.Cross(Vector3.up, dir).normalized;
                        float torqueMag = toppleTorqueFactor * wave1 * intensity * cachedRigidbody.mass;
                        cachedRigidbody.AddTorque(torqueAxis * torqueMag, ForceMode.Force);
                    }
                    break;
                }

                case EarthquakeMotionMode.TabletopProp:
                {
                    // Masa/raf/tezgâh üstü küçük eşyalar: canlı titreşim + kenara doğru kayma + hafif devrilme torku
                    Vector3 accel = (dir * (0.52f + 0.62f * Mathf.Abs(wave1)) + perp * (wave2 * 0.58f))
                                    * (horizontalAcceleration * intensity);
                    cachedRigidbody.AddForce(accel, ForceMode.Acceleration);

                    if (toppleTorqueFactor > 0.01f && Vector3.Dot(transform.up, Vector3.up) > 0.40f)
                    {
                        Vector3 torqueAxis = Vector3.Cross(Vector3.up, dir).normalized;
                        float torqueMag = toppleTorqueFactor * (0.65f + 0.45f * wave1) * intensity * cachedRigidbody.mass;
                        cachedRigidbody.AddTorque(torqueAxis * torqueMag, ForceMode.Force);
                    }
                    break;
                }

                case EarthquakeMotionMode.WallHanging:
                {
                    // Duvardan ayrılan tablo/ayna doğal yerçekimiyle düşerken hafif sismik salınım alır
                    Vector3 accel = (dir * 0.35f + perp * (wave1 * 0.30f)) * (horizontalAcceleration * 0.45f * intensity);
                    cachedRigidbody.AddForce(accel, ForceMode.Acceleration);
                    break;
                }
            }

            // Hız sınırlandırması: havaya fırlama, duvar veya zemin geçişini önler
            Vector3 vel = cachedRigidbody.velocity;
            if (vel.y > 1.2f)
            {
                vel.y = 1.2f;
                cachedRigidbody.velocity = vel;
            }
            if (vel.sqrMagnitude > maxLinearSpeed * maxLinearSpeed)
            {
                cachedRigidbody.velocity = vel.normalized * maxLinearSpeed;
            }

            if (cachedRigidbody.angularVelocity.sqrMagnitude > maxAngularSpeed * maxAngularSpeed)
            {
                cachedRigidbody.angularVelocity = cachedRigidbody.angularVelocity.normalized * maxAngularSpeed;
            }

            Vector3 deltaPos = transform.localPosition - initialLocalPosition;
            float posDeltaSqr = deltaPos.sqrMagnitude;
            float upDot = Vector3.Dot(transform.up, Vector3.up);

            if (!hasMovedOrToppled)
            {
                if (posDeltaSqr > 0.0004f || upDot < 0.996f)
                {
                    hasMovedOrToppled = true;
                    SetContactShadowsVisible(false);
                }
            }

            if (!hasToppledOrFallen)
            {
                bool fallenVertically = deltaPos.y < -0.14f;
                bool tiltedSeverely = upDot < 0.82f;
                bool displacedFar = posDeltaSqr > 0.16f && (isSmallProp || motionMode == EarthquakeMotionMode.WallHanging);
                if (fallenVertically || tiltedSeverely || displacedFar)
                {
                    hasToppledOrFallen = true;
                }
            }
        }

        public void OnEarthquakeEnded()
        {
            if (cachedRigidbody != null && !cachedRigidbody.isKinematic)
            {
                cachedRigidbody.velocity *= 0.30f;
                cachedRigidbody.angularVelocity *= 0.30f;
            }
        }

        public void ResetBody()
        {
            CacheReferences();
            CacheInitialTransform();
            SetKinematicSafe(true);
            transform.localPosition = initialLocalPosition;
            transform.localRotation = initialLocalRotation;
            hasActivatedThisQuake = false;
            hasMovedOrToppled = false;
            hasToppledOrFallen = false;
            lastImpactSoundTime = -10f;
            SetContactShadowsVisible(true);
            Physics.SyncTransforms();
        }

        private Vector3 GetJitteredPushDirection()
        {
            Vector3 baseDir = pushDirectionWorld.sqrMagnitude > 0.001f ? pushDirectionWorld.normalized : Vector3.back;
            float cos = Mathf.Cos(directionYawOffsetRad);
            float sin = Mathf.Sin(directionYawOffsetRad);
            return new Vector3(baseDir.x * cos - baseDir.z * sin, 0f, baseDir.x * sin + baseDir.z * cos).normalized;
        }

        private void SetContactShadowsVisible(bool visible)
        {
            if (shadowsHidden == !visible)
            {
                return;
            }
            shadowsHidden = !visible;

            if (linkedContactShadow != null)
            {
                linkedContactShadow.enabled = visible;
            }

            if (childContactShadows != null)
            {
                for (int i = 0; i < childContactShadows.Length; i++)
                {
                    if (childContactShadows[i] != null)
                    {
                        childContactShadows[i].enabled = visible;
                    }
                }
            }
        }

        private void SetKinematicSafe(bool kinematic)
        {
            if (cachedRigidbody == null)
            {
                return;
            }

            if (kinematic && !cachedRigidbody.isKinematic)
            {
                cachedRigidbody.velocity = Vector3.zero;
                cachedRigidbody.angularVelocity = Vector3.zero;
            }

            cachedRigidbody.isKinematic = kinematic;
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (!IsActiveDynamic || EarthquakeManager.Instance == null)
            {
                return;
            }

            if (EarthquakeManager.Instance.CurrentPhase != EarthquakePhase.Shaking &&
                EarthquakeManager.Instance.CurrentPhase != EarthquakePhase.Evacuation)
            {
                return;
            }

            if (Time.time - lastImpactSoundTime < 0.32f)
            {
                return;
            }

            float relSpeed = collision.relativeVelocity.magnitude;
            if (relSpeed >= impactSoundThreshold)
            {
                lastImpactSoundTime = Time.time;
                float vol = Mathf.Clamp01((relSpeed - impactSoundThreshold) / 2.5f) * (isSmallProp ? 0.42f : 0.82f);
                Vector3 contactPoint = collision.contactCount > 0 ? collision.GetContact(0).point : transform.position;
                EarthquakeManager.Instance.PlayImpactThud(contactPoint, vol);
            }
        }
    }
}
