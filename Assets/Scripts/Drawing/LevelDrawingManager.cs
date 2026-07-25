using UnityEngine;

public class LevelDrawingManager : MonoBehaviour
{
    public static LevelDrawingManager Instance { get; private set; }

    [SerializeField] Color strokeColor = new Color(1f, 0.85f, 0.2f, 0.9f);
    [SerializeField] float strokeWidth = 0.08f;
    [SerializeField] Material strokeMaterial;

    LineRenderer activeStroke;
    Material runtimeMaterial;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }

        Instance = this;

        if (strokeMaterial == null)
        {
            var shader = Shader.Find("Sprites/Default");
            if (shader != null)
                runtimeMaterial = new Material(shader) { color = strokeColor };
        }
    }

    void OnEnable()
    {
        LevelGenerator.OnBeforeGenerate += Clear;
    }

    void OnDisable()
    {
        LevelGenerator.OnBeforeGenerate -= Clear;
    }

    void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
        if (runtimeMaterial != null)
            Destroy(runtimeMaterial);
    }

    public LineRenderer BeginStroke(Vector3 worldPosition)
    {
        var go = new GameObject("Stroke");
        go.transform.SetParent(transform, false);

        var line = go.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.alignment = LineAlignment.View;
        line.textureMode = LineTextureMode.Stretch;
        line.numCapVertices = 2;
        line.numCornerVertices = 2;
        line.startWidth = strokeWidth;
        line.endWidth = strokeWidth;
        line.startColor = strokeColor;
        line.endColor = strokeColor;
        line.sortingLayerName = "Drawings";
        line.sortingOrder = 0;
        line.positionCount = 1;
        line.SetPosition(0, worldPosition);

        Material mat = strokeMaterial != null ? strokeMaterial : runtimeMaterial;
        if (mat != null)
            line.sharedMaterial = mat;

        activeStroke = line;
        return line;
    }

    public void EndStroke()
    {
        activeStroke = null;
    }

    public void Clear()
    {
        activeStroke = null;
        for (int i = transform.childCount - 1; i >= 0; i--)
            Destroy(transform.GetChild(i).gameObject);
    }
}
