using UnityEngine;
using UnityEngine.InputSystem;

public class TownCameraController : MonoBehaviour
{
    private enum CameraView
    {
        HumanTown,
        AiTown,
    }

    [SerializeField]
    private Transform humanTown;

    [SerializeField]
    private Transform aiTown;

    [SerializeField]
    private float pitch = 55f;

    [SerializeField]
    private float yaw = 45f;

    [SerializeField]
    private float dragSpeed = 1.2f;

    [SerializeField]
    private float movementSmoothness = 5f;

    [SerializeField]
    private float zoomSmoothness = 8f;

    [SerializeField]
    private float panLimit = 190f;

    [SerializeField]
    private float cameraDistance = 60f;

    [SerializeField]
    private float townZoom = 15f;

    [SerializeField]
    private float zoomSpeed = 2f;

    [SerializeField]
    private float rotationSpeed = 0.25f;

    [SerializeField]
    private float minimumZoom = 8f;

    [SerializeField]
    private float maximumZoom = 20f;

    private Camera cameraComponent;
    private Vector3 panOffset;

    private float shakeRemaining;
    private float shakeDuration;
    private float shakeStrength;
    private bool dragging;

    public void Shake(float duration, float strength)
    {
        shakeDuration = Mathf.Max(0f, duration);
        shakeRemaining = shakeDuration;
        shakeStrength = Mathf.Max(0f, strength);
    }

    private Vector2 previousMousePosition;
    private CameraView currentView;

    public Vector3 FocusPosition => GetCurrentTown().position + panOffset;
    public Vector3 AiTownPosition => aiTown != null ? aiTown.position : new Vector3(120f, 0f, 0f);

    private void Start()
    {
        cameraComponent = GetComponent<Camera>();
        cameraComponent.orthographic = true;
        currentView = CameraView.HumanTown;

        SetCameraImmediately();
    }

    private void Update()
    {
        HandleCameraSwitchButtons();
        HandleZoom();
        HandleRotation();
        HandleMouseDrag();
        HandleKeyboardMovement();
        MoveCamera();
    }

    private void HandleRotation()
    {
        if (JackCityUI.IsPointerOverHud || IntegratedGameControls.IsPointerOverCasino || ResourceUIManager.IsPointerOverDashboard || CityFireEvent.IsPointerOverPanel)
            return;

        Mouse mouse = Mouse.current;
        if (mouse != null && mouse.rightButton.isPressed)
            yaw += mouse.delta.ReadValue().x * rotationSpeed;
    }

    private void HandleCameraSwitchButtons()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return;
        CameraView previousView = currentView;

        if (keyboard.digit1Key.wasPressedThisFrame)
        {
            currentView = CameraView.HumanTown;
        }
        else if (keyboard.digit2Key.wasPressedThisFrame)
        {
            currentView = CameraView.AiTown;
        }
        else if (keyboard.vKey.wasPressedThisFrame || (!JackCityUI.IsIntegratedHudActive && keyboard.tabKey.wasPressedThisFrame))
        {
            if (currentView == CameraView.HumanTown)
            {
                currentView = CameraView.AiTown;
            }
            else
            {
                currentView = CameraView.HumanTown;
            }
        }

        if (currentView != previousView)
        {
            panOffset = Vector3.zero;
            dragging = false;
        }
    }

    private void HandleMouseDrag()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null) return;

        Vector2 currentMousePosition = mouse.position.ReadValue();
        if (mouse.middleButton.wasPressedThisFrame)
        {
            dragging = true;
            previousMousePosition = currentMousePosition;
        }
        if (dragging && mouse.middleButton.isPressed)
        {
            Vector2 mouseDifference = currentMousePosition - previousMousePosition;
            Vector3 right = transform.right;
            right.y = 0f;
            right.Normalize();

            Vector3 forward = transform.forward;
            forward.y = 0f;
            forward.Normalize();

            float worldUnitsPerPixel = cameraComponent.orthographicSize * 2f / Screen.height;
            MoveFocus(
                (right * mouseDifference.x + forward * mouseDifference.y)
                * worldUnitsPerPixel
                * -dragSpeed
            );

            previousMousePosition = currentMousePosition;
        }
        if (mouse.middleButton.wasReleasedThisFrame)
        {
            dragging = false;
        }
    }

    private void HandleKeyboardMovement()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return;
        float x = (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f);
        float z = (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f);
        if (x == 0f && z == 0f) return;
        Vector3 right = Vector3.ProjectOnPlane(transform.right, Vector3.up).normalized;
        Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        MoveFocus(Vector3.ClampMagnitude(right * x + forward * z, 1f) * townZoom * Time.unscaledDeltaTime);
    }

    private void HandleZoom()
    {
        if (JackCityUI.IsPointerOverHud || IntegratedGameControls.IsPointerOverCasino || ResourceUIManager.IsPointerOverDashboard || CityFireEvent.IsPointerOverPanel)
            return;

        Mouse mouse = Mouse.current;
        if (mouse == null) return;

        float mouseWheel = mouse.scroll.ReadValue().y;

        if (mouseWheel == 0f)
            return;

        if (mouseWheel > 0f)
        {
            townZoom -= zoomSpeed;
        }
        else
        {
            townZoom += zoomSpeed;
        }

        townZoom = Mathf.Clamp(townZoom, minimumZoom, maximumZoom);
    }

    private void MoveCamera()
    {
        Quaternion cameraRotation = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 targetPosition =
            FocusPosition - cameraRotation * Vector3.forward * cameraDistance;

        if (shakeRemaining > 0f && shakeDuration > 0f)
        {
            shakeRemaining = Mathf.Max(0f, shakeRemaining - Time.unscaledDeltaTime);
            float envelope = Mathf.Sin(Mathf.PI * (1f - shakeRemaining / shakeDuration));
            float t = Time.unscaledTime * 18f;
            targetPosition += new Vector3(Mathf.PerlinNoise(t, 0f) - 0.5f, Mathf.PerlinNoise(0f, t) - 0.5f, 0f) * (shakeStrength * envelope);
        }
        transform.position = Vector3.Lerp(
            transform.position,
            targetPosition,
            1f - Mathf.Exp(-movementSmoothness * Time.unscaledDeltaTime)
        );

        transform.rotation = cameraRotation;

        cameraComponent.orthographicSize = Mathf.Lerp(
            cameraComponent.orthographicSize,
            townZoom,
            1f - Mathf.Exp(-zoomSmoothness * Time.unscaledDeltaTime)
        );
    }

    private void SetCameraImmediately()
    {
        Quaternion cameraRotation = Quaternion.Euler(pitch, yaw, 0f);
        transform.rotation = cameraRotation;
        transform.position =
            FocusPosition - cameraRotation * Vector3.forward * cameraDistance;
        cameraComponent.orthographicSize = townZoom;
    }

    public void MoveFocus(Vector3 movement)
    {
        panOffset += movement;
        ClampPanOffset();
    }

    public void FocusOnGround(Vector3 groundPosition)
    {
        Vector3 humanDistance = groundPosition - humanTown.position;
        Vector3 aiDistance = groundPosition - aiTown.position;

        humanDistance.y = 0f;
        aiDistance.y = 0f;

        if (humanDistance.sqrMagnitude <= aiDistance.sqrMagnitude)
        {
            currentView = CameraView.HumanTown;
        }
        else
        {
            currentView = CameraView.AiTown;
        }

        panOffset = groundPosition - GetCurrentTown().position;
        panOffset.y = 0f;

        ClampPanOffset();
        dragging = false;
    }

    private Transform GetCurrentTown()
    {
        if (currentView == CameraView.HumanTown)
        {
            return humanTown;
        }

        return aiTown;
    }

    private void ClampPanOffset()
    {
        var surface = FindAnyObjectByType<CityBuildSurface>();
        if (surface != null)
        {
            Bounds bounds = surface.Bounds;
            Vector3 town = GetCurrentTown().position;
            panOffset.x = Mathf.Clamp(panOffset.x, bounds.min.x - town.x, bounds.max.x - town.x);
            panOffset.z = Mathf.Clamp(panOffset.z, bounds.min.z - town.z, bounds.max.z - town.z);
        }
        else
        {
            panOffset.x = Mathf.Clamp(panOffset.x, -panLimit, panLimit);
            panOffset.z = Mathf.Clamp(panOffset.z, -panLimit, panLimit);
        }
    }
}
