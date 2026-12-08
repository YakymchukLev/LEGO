using UnityEngine;

namespace LegoPuzzle.Runtime
{
    /// <summary>
    /// Fixed-angle strategy camera over the Menu city: pans on the ground plane only.
    /// Rotation / height / distance stay locked; focus point is clamped to BuildCity bounds.
    /// </summary>
    public class MenuCityCameraRig : MonoBehaviour
    {
        public const string CityRootName = "BuildCity";

        [Header("Strategy framing (matches Scene isometric look)")]
        [SerializeField] private float pitchDegrees = 52f;
        [SerializeField] private float yawDegrees = 45f;
        [SerializeField] private float distance = 88f;
        [SerializeField] private float heightBoost = 14f;
        [SerializeField] private float fieldOfView = 55f;
        [SerializeField] private float boundsPadding = 8f;
        [SerializeField] private float groundY = 0f;

        [Header("Pan feel")]
        [SerializeField] private float panSmooth = 18f;
        [SerializeField] private float panSensitivity = 1.8f;
        [SerializeField] private float zoomSmooth = 3.2f;

        private Camera cam;
        private Transform camTransform;
        private Vector3 focusPoint;
        private Vector3 targetFocus;
        private float currentDistance;
        private float targetDistance;
        private Bounds cityBounds;
        private bool hasBounds;
        private bool panEnabled;
        private bool dragging;
        private bool framingApplied;

        public bool IsPanEnabled => panEnabled;
        public bool IsDragging => dragging;
        public Vector3 FocusPoint => focusPoint;
        public bool HasBounds => hasBounds;

        public static MenuCityCameraRig EnsureOn(Camera camera)
        {
            if (camera == null) return null;
            var rig = camera.GetComponent<MenuCityCameraRig>();
            if (rig == null)
                rig = camera.gameObject.AddComponent<MenuCityCameraRig>();
            rig.Bind(camera);
            return rig;
        }

        public void Bind(Camera camera)
        {
            cam = camera;
            camTransform = camera != null ? camera.transform : null;
        }

        public void ApplyStrategyFraming(bool forceRecomputeBounds = false)
        {
            if (cam == null) cam = Camera.main;
            if (cam == null) return;
            camTransform = cam.transform;

            if (forceRecomputeBounds || !hasBounds)
                RebuildCityBounds();

            if (!framingApplied)
            {
                cam.orthographic = false;
                cam.fieldOfView = fieldOfView;
                framingApplied = true;
            }

            ApplyPoseImmediate();
        }

        /// <summary>
        /// Menu shot on the city center. Close enough that the map edge stays off-screen.
        /// </summary>
        public void ShowMenuOverview(bool instant)
        {
            RebuildCityBounds();
            ApplyStrategyFraming();
            Vector3 center = hasBounds ? cityBounds.center : focusPoint;
            center.y = groundY;
            targetFocus = ClampFocus(center);
            targetDistance = ComputeOverviewDistance();
            if (instant)
            {
                focusPoint = targetFocus;
                currentDistance = targetDistance;
                ApplyPoseImmediate();
            }
        }

        /// <summary>
        /// Dolly in to the saved explore focus. Distance eases from the overview shot.
        /// </summary>
        public void MoveToExploreFocus(Vector3 focus, bool instant)
        {
            RebuildCityBounds();
            ApplyStrategyFraming();
            focus.y = groundY;
            targetFocus = ClampFocus(focus);
            targetDistance = Mathf.Max(1f, distance);
            if (currentDistance < 1f)
                currentDistance = ComputeOverviewDistance();
            if (instant)
            {
                focusPoint = targetFocus;
                currentDistance = targetDistance;
                ApplyPoseImmediate();
            }
        }

        public void SetFocus(Vector3 focus, bool instant)
        {
            focus.y = groundY;
            focusPoint = ClampFocus(focus);
            targetFocus = focusPoint;
            if (instant)
                ApplyPoseImmediate();
        }

        public void SetFocusFromSaveOrDefault(bool hasSaved, float savedX, float savedZ)
        {
            RebuildCityBounds();
            if (hasSaved)
            {
                SetFocus(new Vector3(savedX, groundY, savedZ), instant: true);
            }
            else if (hasBounds)
            {
                SetFocus(cityBounds.center, instant: true);
            }
            else
            {
                SetFocus(EstimateFocusFromCurrentCamera(), instant: true);
            }

            ApplyStrategyFraming();
        }

        public void SetPanEnabled(bool enabled)
        {
            if (enabled)
            {
                if (cam == null)
                    Bind(GetComponent<Camera>() != null ? GetComponent<Camera>() : Camera.main);
                if (!framingApplied)
                    ApplyStrategyFraming();
            }

            panEnabled = enabled;
            if (!enabled)
                EndDrag();
        }

        public void BeginDrag(Vector2 screenPos)
        {
            if (!panEnabled || cam == null) return;
            dragging = true;
            targetFocus = focusPoint;
        }

        /// <summary>
        /// Grab-map pan: content follows the finger/mouse. Uses screen delta projected onto the ground.
        /// </summary>
        public void UpdateDrag(Vector2 screenPos, Vector2 screenDelta)
        {
            if (!panEnabled || !dragging || cam == null || camTransform == null) return;
            if (screenDelta.sqrMagnitude < 0.0001f) return;

            Vector3 right = camTransform.right;
            right.y = 0f;
            if (right.sqrMagnitude < 0.0001f) right = Vector3.right;
            right.Normalize();

            Vector3 fwd = camTransform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.0001f) fwd = Vector3.forward;
            fwd.Normalize();

            // Use framing distance (stable) rather than skewed boosted camera-to-focus length.
            float dist = Mathf.Max(1f, distance);
            float worldHeight = 2f * dist * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float metersPerPixel = worldHeight / Mathf.Max(1f, Screen.height) * panSensitivity;

            // Opposite to drag so the map feels grabbed.
            Vector3 move = (-right * screenDelta.x - fwd * screenDelta.y) * metersPerPixel;
            targetFocus = ClampFocus(targetFocus + move);
            focusPoint = targetFocus;
        }

        public void EndDrag()
        {
            dragging = false;
            focusPoint = targetFocus;
        }

        private void LateUpdate()
        {
            if (camTransform == null || !framingApplied) return;

            if (!dragging)
            {
                float blend = 1f - Mathf.Exp(-panSmooth * Time.unscaledDeltaTime);
                focusPoint = Vector3.Lerp(focusPoint, targetFocus, blend);
                float zoomBlend = 1f - Mathf.Exp(-zoomSmooth * Time.unscaledDeltaTime);
                if (currentDistance < 1f)
                    currentDistance = targetDistance > 1f ? targetDistance : distance;
                currentDistance = Mathf.Lerp(currentDistance, targetDistance > 1f ? targetDistance : distance, zoomBlend);
            }
            else
            {
                focusPoint = targetFocus;
                currentDistance = Mathf.Max(1f, distance);
            }

            ApplyPoseImmediate();
        }

        private void ApplyPoseImmediate()
        {
            if (camTransform == null) return;

            Quaternion rot = Quaternion.Euler(pitchDegrees, yawDegrees, 0f);
            float dist = currentDistance > 1f ? currentDistance : Mathf.Max(1f, distance);
            Vector3 pos = focusPoint - rot * Vector3.forward * dist;
            pos.y += heightBoost;
            camTransform.SetPositionAndRotation(pos, rot);
        }

        public void RebuildCityBounds()
        {
            hasBounds = false;
            GameObject city = GameObject.Find(CityRootName);
            if (city == null) return;

            Renderer[] renderers = city.GetComponentsInChildren<Renderer>(true);
            if (renderers == null || renderers.Length == 0) return;

            bool started = false;
            Bounds b = new Bounds(city.transform.position, Vector3.zero);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null || !r.enabled) continue;
                if (!started)
                {
                    b = r.bounds;
                    started = true;
                }
                else
                {
                    b.Encapsulate(r.bounds);
                }
            }

            if (!started) return;

            b.Expand(boundsPadding * 2f);
            cityBounds = b;
            hasBounds = true;
            groundY = b.min.y;
        }

        private Vector3 ClampFocus(Vector3 focus)
        {
            if (!hasBounds)
            {
                focus.y = groundY;
                return focus;
            }

            float minX = cityBounds.min.x;
            float maxX = cityBounds.max.x;
            float minZ = cityBounds.min.z;
            float maxZ = cityBounds.max.z;
            focus.x = Mathf.Clamp(focus.x, minX, maxX);
            focus.z = Mathf.Clamp(focus.z, minZ, maxZ);
            focus.y = groundY;
            return focus;
        }

        private float ComputeOverviewDistance()
        {
            // Closer than a full-city fit so the gray border stays outside the frame,
            // but still farther than the explore camera so the dolly reads.
            return Mathf.Max(1f, distance) * 1.55f;
        }

        private Vector3 EstimateFocusFromCurrentCamera()
        {
            if (cam == null) return Vector3.zero;
            Ray ray = new Ray(cam.transform.position, cam.transform.forward);
            var plane = new Plane(Vector3.up, new Vector3(0f, groundY, 0f));
            if (plane.Raycast(ray, out float enter))
                return ray.GetPoint(enter);
            return cam.transform.position + cam.transform.forward * distance;
        }
    }
}
