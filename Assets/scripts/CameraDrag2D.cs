using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;

public class CameraDrag2D : MonoBehaviour
{
    [Header("Drag")]
    public float dragSpeed = 1f;

    [Header("Bounds")]
    public bool useBounds = false;
    public float minX;
    public float maxX;
    public float minY;
    public float maxY;

    [Header("Zoom")]
    public float mouseZoomSpeed = 0.2f;   // Zoom factor per scroll step
    public float pinchZoomSpeed = 0.005f; // Zoom factor from pinch distance
    public float minZoom = 2f;
    public float maxZoom = 50f;

    [Header("Map")]
    public GridMapRenderer mapRenderer;   // Assign in Inspector

    [Header("Coordinate UI (slot 1 and slot 2)")]
    public InputField x1InputField;
    public InputField y1InputField;
    public InputField x2InputField;
    public InputField y2InputField;

    [Header("Click / Tap detection")]
    public float clickMaxTime = 0.2f;      // Max time to be considered a click
    public float clickMaxMovement = 5f;    // Max screen distance (pixels) to be a click

    // 0 -> fill (x1, y1), 1 -> fill (x2, y2)
    private int currentSlot = 0;

    // Stored coordinates for path calculation
    private int startX = -1;
    private int startY = -1;
    private int endX = -1;
    private int endY = -1;

    private Camera cam;
    private Vector3 lastWorldPos;
    private bool dragging = false;

    private bool pinching = false;
    private float lastPinchDistance = 0f;

    // Shared click state (used by mouse and touch tap)
    private bool pointerDown = false;
    private float pointerDownTime = 0f;
    private Vector2 pointerDownScreenPos;

    void Awake()
    {
        cam = GetComponent<Camera>();
    }

    void Update()
    {
#if UNITY_EDITOR || UNITY_STANDALONE
        HandleMouse();
#else
        HandleTouch();
#endif
    }

    // ---------------- MOUSE (PC) ----------------

    private void HandleMouse()
    {
        if (Mouse.current == null)
            return;

        var mouse = Mouse.current;
        Vector2 screenPos = mouse.position.ReadValue();

        // Left button pressed: start drag and click timing
        if (mouse.leftButton.wasPressedThisFrame)
        {
            lastWorldPos = cam.ScreenToWorldPoint(
                new Vector3(screenPos.x, screenPos.y, -cam.transform.position.z));
            dragging = true;

            pointerDown = true;
            pointerDownTime = Time.time;
            pointerDownScreenPos = screenPos;
        }
        // While left button held: drag camera
        else if (mouse.leftButton.isPressed && dragging)
        {
            Vector3 currentWorldPos = cam.ScreenToWorldPoint(
                new Vector3(screenPos.x, screenPos.y, -cam.transform.position.z));

            Vector3 delta = lastWorldPos - currentWorldPos;
            MoveCamera(delta);
        }
        // Left button released: stop drag and maybe treat as click
        else if (mouse.leftButton.wasReleasedThisFrame)
        {
            dragging = false;

            if (pointerDown)
            {
                float heldTime = Time.time - pointerDownTime;
                float moved = Vector2.Distance(screenPos, pointerDownScreenPos);

                bool isClick = (heldTime <= clickMaxTime && moved <= clickMaxMovement);

                if (isClick)
                {
                    HandleClick(screenPos);
                }

                pointerDown = false;
            }
        }

        // Mouse wheel zoom
        Vector2 scroll = mouse.scroll.ReadValue();
        if (Mathf.Abs(scroll.y) > 0.01f)
        {
            float direction = scroll.y > 0 ? 1f : -1f;
            float zoomDelta = direction * mouseZoomSpeed;
            Zoom(zoomDelta);
        }
    }

    // Handle a click / tap at a given screen position
    private void HandleClick(Vector2 screenPos)
    {
        if (mapRenderer == null)
            return;

        Ray ray = cam.ScreenPointToRay(screenPos);

        // Assume the map is on a plane at z = mapRenderer.transform.position.z
        Plane plane = new Plane(
            Vector3.forward,
            new Vector3(0f, 0f, mapRenderer.transform.position.z)
        );

        if (plane.Raycast(ray, out float enter))
        {
            Vector3 worldPos = ray.GetPoint(enter);

            if (mapRenderer.WorldToGrid(worldPos, out int gx, out int gy))
            {
                Debug.Log($"[MAP CLICK] Grid position = X:{gx}, Y:{gy}");

                if (currentSlot == 0)
                {
                    // Fill first pair (x1, y1)
                    if (x1InputField != null) x1InputField.text = gx.ToString();
                    if (y1InputField != null) y1InputField.text = gy.ToString();
                    startX = gx;
                    startY = gy;
                }
                else
                {
                    // Fill second pair (x2, y2)
                    if (x2InputField != null) x2InputField.text = gx.ToString();
                    if (y2InputField != null) y2InputField.text = gy.ToString();
                    endX = gx;
                    endY = gy;
                }

                // Next click goes to the other slot
                currentSlot = (currentSlot + 1) % 2;

                // If both start and end are valid, update path on map
                if (startX >= 0 && startY >= 0 && endX >= 0 && endY >= 0)
                {
                    mapRenderer.SetTargets(startX, startY, endX, endY);
                }
            }
        }
    }

    // ---------------- TOUCH (MOBILE) ----------------

    private void HandleTouch()
    {
        if (Touchscreen.current == null)
            return;

        var ts = Touchscreen.current;

        TouchControl t0 = null;
        TouchControl t1 = null;
        int count = 0;

        foreach (var t in ts.touches)
        {
            if (t.press.isPressed)
            {
                if (count == 0) t0 = t;
                else if (count == 1) t1 = t;
                count++;
                if (count >= 2) break;
            }
        }

        // Single-finger drag
        if (t0 != null)
        {
            Vector2 p0 = t0.position.ReadValue();

            if (t0.press.wasPressedThisFrame)
            {
                lastWorldPos = cam.ScreenToWorldPoint(
                    new Vector3(p0.x, p0.y, -cam.transform.position.z));
                dragging = true;
            }
            else if (t0.press.isPressed && dragging)
            {
                Vector3 currentWorldPos = cam.ScreenToWorldPoint(
                    new Vector3(p0.x, p0.y, -cam.transform.position.z));

                Vector3 delta = lastWorldPos - currentWorldPos;
                MoveCamera(delta);
            }
            else if (!t0.press.isPressed)
            {
                dragging = false;
            }
        }
        else
        {
            dragging = false;
        }

        // Two-finger pinch zoom
        if (t0 != null && t1 != null)
        {
            Vector2 p0 = t0.position.ReadValue();
            Vector2 p1 = t1.position.ReadValue();
            float distance = Vector2.Distance(p0, p1);

            if (!pinching)
            {
                pinching = true;
                lastPinchDistance = distance;
            }
            else
            {
                float delta = distance - lastPinchDistance;
                float zoomDelta = delta * pinchZoomSpeed;
                Zoom(zoomDelta);
                lastPinchDistance = distance;
            }
        }
        else
        {
            pinching = false;
        }

        // Tap detection on touch (single-finger)
        HandleTouchClick();
    }

    private void HandleTouchClick()
    {
        if (Touchscreen.current == null)
            return;

        var ts = Touchscreen.current;

        TouchControl tapTouch = null;
        int activeCount = 0;

        foreach (var t in ts.touches)
        {
            if (t.press.isPressed)
            {
                activeCount++;
                if (activeCount == 1)
                    tapTouch = t;
            }
        }

        // Only consider tap when exactly one finger is on screen
        if (activeCount != 1 || tapTouch == null)
            return;

        Vector2 pos = tapTouch.position.ReadValue();

        if (tapTouch.press.wasPressedThisFrame)
        {
            pointerDown = true;
            pointerDownTime = Time.time;
            pointerDownScreenPos = pos;
        }
        else if (tapTouch.press.wasReleasedThisFrame && pointerDown)
        {
            float held = Time.time - pointerDownTime;
            float moved = Vector2.Distance(pointerDownScreenPos, pos);

            bool isTap = (held <= clickMaxTime && moved <= clickMaxMovement);

            if (isTap)
            {
                HandleClick(pos);
            }

            pointerDown = false;
        }
    }

    // ---------------- COMMON HELPERS ----------------

    private void MoveCamera(Vector3 delta)
    {
        Vector3 newPos = transform.position + delta * dragSpeed;

        if (useBounds)
        {
            newPos.x = Mathf.Clamp(newPos.x, minX, maxX);
            newPos.y = Mathf.Clamp(newPos.y, minY, maxY);
        }

        newPos.z = transform.position.z;
        transform.position = newPos;
    }

    private void Zoom(float delta)
    {
        float factor = 1f - delta;
        factor = Mathf.Clamp(factor, 0.5f, 1.5f);

        if (cam.orthographic)
        {
            float size = cam.orthographicSize * factor;
            cam.orthographicSize = Mathf.Clamp(size, minZoom, maxZoom);
        }
        else
        {
            float fov = cam.fieldOfView * factor;
            cam.fieldOfView = Mathf.Clamp(fov, minZoom, maxZoom);
        }
    }
}
