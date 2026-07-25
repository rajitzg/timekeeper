using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

public class LevelDrawer : MonoBehaviour
{
    [SerializeField] Camera drawCamera;
    [SerializeField] float minPointSpacing = 0.08f;

    PlayerControls playerControls;
    LineRenderer activeStroke;
    Vector3 lastPoint;
    bool drawing;
    readonly List<RaycastResult> uiRaycastHits = new();

    void Awake()
    {
        var handler = GetComponent<PlayerHandler>();
        if (handler == null)
        {
            Debug.LogError("LevelDrawer requires PlayerHandler on the same GameObject.", this);
            enabled = false;
            return;
        }

        playerControls = handler.Controls;
        if (drawCamera == null)
            drawCamera = Camera.main;
    }

    void OnDisable()
    {
        FinishStroke();
    }

    void Update()
    {
        if (playerControls == null || LevelDrawingManager.Instance == null || Mouse.current == null)
            return;

        if (drawCamera == null)
            drawCamera = Camera.main;
        if (drawCamera == null)
            return;

        var draw = playerControls.Player.Draw;
        bool overUi = IsPointerOverUI();

        if (draw.WasPressedThisFrame() && !overUi)
            StartStroke();

        if (!drawing)
            return;

        if (!draw.IsPressed() || overUi)
        {
            FinishStroke();
            return;
        }

        AppendPointIfNeeded();
    }

    void StartStroke()
    {
        Vector3 world = MouseToWorld();
        activeStroke = LevelDrawingManager.Instance.BeginStroke(world);
        lastPoint = world;
        drawing = true;
    }

    void AppendPointIfNeeded()
    {
        if (activeStroke == null)
            return;

        Vector3 world = MouseToWorld();
        if ((world - lastPoint).sqrMagnitude < minPointSpacing * minPointSpacing)
            return;

        int count = activeStroke.positionCount;
        activeStroke.positionCount = count + 1;
        activeStroke.SetPosition(count, world);
        lastPoint = world;
    }

    void FinishStroke()
    {
        if (!drawing)
            return;

        drawing = false;
        activeStroke = null;
        LevelDrawingManager.Instance?.EndStroke();
    }

    Vector3 MouseToWorld()
    {
        Vector2 screen = Mouse.current.position.ReadValue();
        float z = Mathf.Abs(drawCamera.transform.position.z);
        Vector3 world = drawCamera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, z));
        world.z = 0f;
        return world;
    }

    bool IsPointerOverUI()
    {
        if (EventSystem.current == null || Mouse.current == null)
            return false;

        // IsPointerOverGameObject() is unreliable with InputSystemUIInputModule.
        var eventData = new PointerEventData(EventSystem.current)
        {
            position = Mouse.current.position.ReadValue()
        };
        uiRaycastHits.Clear();
        EventSystem.current.RaycastAll(eventData, uiRaycastHits);
        return uiRaycastHits.Count > 0;
    }
}
