using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace AtLightsEnd
{
    /// <summary>One controller per scene, normally attached to the gameplay camera.</summary>
    [DisallowMultipleComponent]
    public sealed class ObjectInspectionController : MonoBehaviour
    {
        private const string PresentationLayer = "Item Inspection";
        private const float ClipPadding = 0.1f;

        [SerializeField] private Camera inspectionCamera;
        [SerializeField, Min(0.1f)] private float interactionRange = 20f;
        [Tooltip("Include scenery too, so walls block clicks on hidden props.")]
        [SerializeField] private LayerMask raycastLayers = ~0;
        [SerializeField, Min(0.1f)] private float minimumInspectionDistance = 1f;
        [SerializeField, Range(0.1f, 0.9f)] private float screenFill = 0.65f;
        [SerializeField, Min(0.01f)] private float rotationDegreesPerPixel = 0.25f;
        [Tooltip("Optional movement/look scripts to pause during inspection. Do not include this controller.")]
        [SerializeField] private Behaviour[] pauseDuringInspection = new Behaviour[0];

        public InspectableObject CurrentObject { get; private set; }
        public bool IsInspecting => CurrentObject != null;
        internal InspectableObject PickupBeingInspected => !inventoryPreview && CurrentObject != null &&
            CurrentObject.TryGetComponent(out InventoryPickup pickup) && pickup.CountsForProgress && !pickup.IsCollected
            ? CurrentObject : null;

        private Transform originalParent;
        private Vector3 originalLocalPosition, originalLocalScale;
        private Quaternion originalLocalRotation;
        private int originalSibling;
        private Transform inspectionRig;
        private PhoneInspection inspectedPhone;
        private Camera presentationCamera;
        private float inspectionRadius;
        private float inspectionDistance;
        private int presentationMask;
        private int originalPresentationMask;
        private Quaternion previousCameraRotation;
        private Vector2 previousPointer;
        private bool dragging;
        private bool inventoryPreview;
        private System.Action returnToInventory;
        private CursorLockMode previousCursorLock;
        private bool previousCursorVisible;
        private readonly List<BodyState> bodies = new List<BodyState>();
        private readonly List<Behaviour> pausedBehaviours = new List<Behaviour>();
        private readonly List<(GameObject Object, int Layer)> originalLayers = new List<(GameObject, int)>();

        private struct BodyState
        {
            public Rigidbody Body;
            public bool Kinematic, DetectCollisions;
            public Vector3 Velocity, AngularVelocity;
        }

        private void Awake()
        {
            if (inspectionCamera == null) inspectionCamera = GetComponent<Camera>();
            if (inspectionCamera == null) inspectionCamera = Camera.main;
            if (inspectionCamera == null)
            {
                Debug.LogError("Object inspection needs a Camera assigned in the Inspector.", this);
                enabled = false;
            }
        }

        private void Update()
        {
            if (inspectionRig != null && CurrentObject == null) EndInspection();
            if (inspectionCamera == null) { EndInspection(); return; }
            if (inspectedPhone != null && inspectedPhone.HandleInput())
            {
                dragging = false;
                return;
            }
            ReadInput(out Vector2 pointer, out bool pressed, out bool held, out bool bag);
            ProcessInput(pointer, pressed, held, bag);
        }

        private void ProcessInput(Vector2 pointer, bool pressed, bool held, bool bag)
        {
            if (PlayerSession.BlocksWorldInput) { dragging = false; return; }
            // Screen-space navigation must never click through to a scene prop.
            if (pressed && IsPointerOverUI(pointer)) pressed = false;
            if (IsInspecting)
            {
                if (bag) { FinishInspection(true); return; }
                if (pressed) { dragging = true; previousPointer = pointer; }
                if (!held) dragging = false;
                if (dragging && CurrentObject.AllowRotation)
                {
                    Vector2 delta = pointer - previousPointer;
                    inspectionRig.Rotate(inspectionCamera.transform.up, -delta.x * rotationDegreesPerPixel, Space.World);
                    inspectionRig.Rotate(inspectionCamera.transform.right, delta.y * rotationDegreesPerPixel, Space.World);
                }
                previousPointer = pointer;
                return;
            }

            if (!pressed || !inspectionCamera.pixelRect.Contains(pointer)) return;
            Ray ray = CreateInteractionRay(pointer, out float range);
            // Only the nearest surface counts: hidden props cannot be clicked through walls.
            if (Physics.Raycast(ray, out RaycastHit hit, range, raycastLayers, QueryTriggerInteraction.Ignore))
            {
                InventoryPickup pickup = hit.collider.GetComponentInParent<InventoryPickup>();
                if (pickup != null)
                {
                    if (PlayerSession.IsNight) BeginInspection(pickup.GetComponent<InspectableObject>());
                    return;
                }
                InspectableObject target = hit.collider.GetComponentInParent<InspectableObject>();
                if (target != null && target.isActiveAndEnabled) BeginInspection(target);
            }
        }

        private Ray CreateInteractionRay(Vector2 pointer, out float range)
        {
            Ray ray = inspectionCamera.ScreenPointToRay(pointer);
            range = interactionRange;
            if (!inspectionCamera.orthographic)
                return new Ray(inspectionCamera.transform.position, ray.direction);

            // Orthographic room cameras can render visible props behind the camera origin.
            // Start at the rendered near plane and keep the range measured from the camera.
            float endDepth = Mathf.Min(interactionRange, inspectionCamera.farClipPlane);
            range = Mathf.Max(0f, endDepth - inspectionCamera.nearClipPlane);
            return ray;
        }

        private void LateUpdate()
        {
            if (inspectionRig == null || inspectionCamera == null) return;
            Transform view = inspectionCamera.transform;
            if (presentationCamera != null) UpdatePresentationFraming();
            inspectionRig.position = view.position + view.forward * inspectionDistance;
            inspectionRig.rotation = view.rotation * Quaternion.Inverse(previousCameraRotation) * inspectionRig.rotation;
            previousCameraRotation = view.rotation;
        }

        private static bool IsPointerOverUI(Vector2 pointer)
        {
            var eventSystem = UnityEngine.EventSystems.EventSystem.current;
            if (eventSystem == null) return false;
            var data = new UnityEngine.EventSystems.PointerEventData(eventSystem) { position = pointer };
            var hits = new List<UnityEngine.EventSystems.RaycastResult>();
            eventSystem.RaycastAll(data, hits);
            return hits.Exists(hit => hit.module is UnityEngine.UI.GraphicRaycaster);
        }

        public void BeginInspection(InspectableObject target)
        {
            if (PlayerSession.BlocksWorldInput || !isActiveAndEnabled || target == null || !target.isActiveAndEnabled || IsInspecting || inspectionCamera == null) return;
            // Moving an ancestor of the camera would move the camera itself.
            if (inspectionCamera.transform.IsChildOf(target.transform)) return;
            CurrentObject = target;
            Transform prop = target.transform;
            originalParent = prop.parent;
            originalSibling = prop.GetSiblingIndex();
            originalLocalPosition = prop.localPosition;
            originalLocalRotation = prop.localRotation;
            originalLocalScale = prop.localScale;
            previousCursorLock = Cursor.lockState;
            previousCursorVisible = Cursor.visible;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            foreach (Behaviour behaviour in pauseDuringInspection)
            {
                if (behaviour == null || behaviour == this || behaviour is Camera || !behaviour.enabled) continue;
                pausedBehaviours.Add(behaviour);
                behaviour.enabled = false;
            }
            foreach (Rigidbody body in target.GetComponentsInChildren<Rigidbody>(true))
            {
                bodies.Add(new BodyState { Body = body, Kinematic = body.isKinematic,
                    DetectCollisions = body.detectCollisions,
                    Velocity = body.isKinematic ? Vector3.zero : body.linearVelocity,
                    AngularVelocity = body.isKinematic ? Vector3.zero : body.angularVelocity });
                body.isKinematic = true;
                body.detectCollisions = false;
            }

            Bounds bounds = target.GetBounds();
            Vector3 pivot = target.GetPivot();
            inspectionRadius = Mathf.Max(0.05f, bounds.extents.magnitude + Vector3.Distance(bounds.center, pivot));
            inspectionRig = new GameObject("Object Inspection Pivot (Runtime)").transform;
            inspectionRig.position = pivot;
            prop.SetParent(inspectionRig, true);
            if (PlayerSession.IsNight) BeginPresentation(prop);
            if (presentationCamera != null) UpdatePresentationFraming();
            else FitInRoomCamera();

            inspectionRig.position = inspectionCamera.transform.position + inspectionCamera.transform.forward * inspectionDistance;
            // Follow camera pose without inheriting its scale (which can even contain zero).
            previousCameraRotation = inspectionCamera.transform.rotation;
            dragging = false; // The click that selects a prop must not also rotate it.
            if (target.TryGetComponent(out inspectedPhone) && inspectedPhone.isActiveAndEnabled)
                inspectedPhone.BeginInspection();
            else
                inspectedPhone = null;
            target.OnInspectionStarted.Invoke();
        }

        private void FitInRoomCamera()
        {
            float radius = inspectionRadius;
            float distance = Mathf.Max(minimumInspectionDistance, radius + inspectionCamera.nearClipPlane + ClipPadding);
            if (inspectionCamera.orthographic)
            {
                float available = inspectionCamera.orthographicSize * Mathf.Min(1f, inspectionCamera.aspect) * screenFill;
                // Moving closer does not enlarge objects in an orthographic camera.
                inspectionRig.localScale = Vector3.one * (available / radius);
                distance = Mathf.Max(distance, available + Mathf.Max(0f, inspectionCamera.nearClipPlane) + ClipPadding);
            }
            else
            {
                distance = Mathf.Max(distance, PerspectiveFitDistance());
            }
            inspectionDistance = distance;
        }

        private float PerspectiveFitDistance()
        {
            float halfVertical = inspectionCamera.fieldOfView * Mathf.Deg2Rad * 0.5f;
            float halfHorizontal = Mathf.Atan(Mathf.Tan(halfVertical) * inspectionCamera.aspect);
            float halfAngle = Mathf.Atan(Mathf.Tan(Mathf.Min(halfVertical, halfHorizontal)) * screenFill);
            return inspectionRadius / Mathf.Sin(halfAngle);
        }

        private void BeginPresentation(Transform prop)
        {
            int layer = LayerMask.NameToLayer(PresentationLayer);
            if (layer < 0)
            {
                Debug.LogError($"The {PresentationLayer} layer is missing from Project Settings.", this);
                return;
            }

            foreach (var child in prop.GetComponentsInChildren<Transform>(true))
            {
                originalLayers.Add((child.gameObject, child.gameObject.layer));
                child.gameObject.layer = layer;
            }

            presentationMask = 1 << layer;
            originalPresentationMask = inspectionCamera.cullingMask & presentationMask;
            inspectionCamera.cullingMask &= ~presentationMask;
            presentationCamera = new GameObject("Item Inspection Camera (Runtime)").AddComponent<Camera>();
            presentationCamera.CopyFrom(inspectionCamera);
            presentationCamera.cullingMask = presentationMask;
            presentationCamera.useOcclusionCulling = false;
            // Keep the room's colors and discard its depth before drawing the item.
            presentationCamera.clearFlags = CameraClearFlags.Depth;
            presentationCamera.depth = inspectionCamera.depth + 1f;
            presentationCamera.nearClipPlane = ClipPadding;
        }

        private void UpdatePresentationFraming()
        {
            Transform view = inspectionCamera.transform;
            presentationCamera.transform.SetPositionAndRotation(view.position, view.rotation);
            presentationCamera.rect = inspectionCamera.rect;
            presentationCamera.aspect = inspectionCamera.aspect;
            presentationCamera.orthographic = inspectionCamera.orthographic;
            float visibleRadius = inspectionRadius;
            if (inspectionCamera.orthographic)
            {
                presentationCamera.orthographicSize = inspectionCamera.orthographicSize;
                visibleRadius = inspectionCamera.orthographicSize * Mathf.Min(1f, inspectionCamera.aspect) * screenFill;
                inspectionRig.localScale = Vector3.one * (visibleRadius / inspectionRadius);
            }
            else
            {
                presentationCamera.fieldOfView = inspectionCamera.fieldOfView;
                inspectionRig.localScale = Vector3.one;
            }

            inspectionDistance = Mathf.Max(minimumInspectionDistance, visibleRadius + 2f * ClipPadding);
            if (!inspectionCamera.orthographic)
                inspectionDistance = Mathf.Max(inspectionDistance, PerspectiveFitDistance());
            presentationCamera.farClipPlane = inspectionDistance + visibleRadius + ClipPadding;
        }

        private void EndPresentation()
        {
            if (presentationCamera != null)
            {
                presentationCamera.enabled = false;
                Destroy(presentationCamera.gameObject);
                presentationCamera = null;
            }
            if (inspectionCamera != null && presentationMask != 0)
                inspectionCamera.cullingMask = (inspectionCamera.cullingMask & ~presentationMask) | originalPresentationMask;
            presentationMask = 0;
            foreach (var entry in originalLayers)
                if (entry.Object != null) entry.Object.layer = entry.Layer;
            originalLayers.Clear();
        }

        public bool BeginInventoryInspection(InventoryItem item, System.Action onReturn)
        {
            if (!PlayerSession.IsNight || PlayerSession.BlocksWorldInput || IsInspecting ||
                item == null || item.inspectionPrefab == null || !isActiveAndEnabled) return false;
            var preview = Instantiate(item.inspectionPrefab);
            preview.name = item.displayName + " (Inventory Preview)";
            BeginInspection(preview);
            if (CurrentObject != preview) { Destroy(preview.gameObject); return false; }
            inventoryPreview = true;
            returnToInventory = onReturn;
            return true;
        }

        public void EndInspection() => FinishInspection(false);

        private void FinishInspection(bool confirmed)
        {
            if (inspectionRig == null && CurrentObject == null) return;
            InspectableObject target = CurrentObject;
            bool preview = inventoryPreview;
            var onReturn = returnToInventory;
            inventoryPreview = false;
            returnToInventory = null;
            CurrentObject = null;
            dragging = false;
            if (inspectedPhone != null) inspectedPhone.EndInspection();
            inspectedPhone = null;
            EndPresentation();
            if (target != null)
            {
                Transform prop = target.transform;
                prop.SetParent(originalParent, false);
                prop.localPosition = originalLocalPosition;
                prop.localRotation = originalLocalRotation;
                prop.localScale = originalLocalScale;
                prop.SetSiblingIndex(originalSibling);
            }
            foreach (BodyState state in bodies)
            {
                if (state.Body == null) continue;
                state.Body.isKinematic = state.Kinematic;
                state.Body.detectCollisions = state.DetectCollisions;
                if (!state.Kinematic)
                {
                    state.Body.linearVelocity = state.Velocity;
                    state.Body.angularVelocity = state.AngularVelocity;
                }
            }
            bodies.Clear();
            foreach (Behaviour behaviour in pausedBehaviours)
                if (behaviour != null) behaviour.enabled = true;
            pausedBehaviours.Clear();
            Cursor.lockState = previousCursorLock;
            Cursor.visible = previousCursorVisible;
            if (inspectionRig != null) Destroy(inspectionRig.gameObject);
            inspectionRig = null;
            if (target != null) target.OnInspectionEnded.Invoke();
            if (preview)
            {
                if (target != null) Destroy(target.gameObject);
                if (confirmed)
                {
                    GameAudio.PlayBag();
                    onReturn?.Invoke();
                }
            }
            else if (confirmed && target != null && PlayerSession.IsNight)
            {
                var pickup = target.GetComponent<InventoryPickup>();
                if (pickup != null) pickup.TryCollect();
            }
        }

        private void OnDisable() => EndInspection();

        private static void ReadInput(out Vector2 pointer, out bool pressed, out bool held, out bool bag)
        {
#if ENABLE_INPUT_SYSTEM
            Mouse mouse = Mouse.current;
            pointer = mouse != null ? mouse.position.ReadValue() : Vector2.zero;
            pressed = mouse != null && mouse.leftButton.wasPressedThisFrame;
            held = mouse != null && mouse.leftButton.isPressed;
            bag = Keyboard.current != null && Keyboard.current.iKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            pointer = Input.mousePosition;
            pressed = Input.GetMouseButtonDown(0);
            held = Input.GetMouseButton(0);
            bag = Input.GetKeyDown(KeyCode.I);
#else
            pointer = Vector2.zero;
            pressed = held = bag = false;
#endif
        }
    }
}
