using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// HSV 可视化颜色控制器（HSV-only）
/// - 启动时把所有模型的“运行时显示颜色”统一设为中性灰（不再默认红色）
/// - Hue: UdpHandReceiver.latestHue01
/// - S/V: UdpHandReceiver.latestSat01 / latestVal01
/// - Shader 兼容 _BaseColor / _Color
/// - Renderer 使用 GetComponentInChildren
/// </summary>
public class ColorController : MonoBehaviour
{
    [Header("Model Source")]
    public ModelManager modelManager;

    [Header("Input Source (UDP Receiver)")]
    public UdpHandReceiver handReceiver;

    [Header("HSV UI (Optional)")]
    public RawImage svSquare;
    public RawImage hueBar;
    public RectTransform svCursor;
    public RectTransform hueCursor;

    [Header("Texture Resolution")]
    public int svResolution = 256;
    public int hueResolution = 512;

    [Header("Mapping")]
    public bool invertV = false;

    // =========================
    // ✅ 启动默认颜色：中性灰
    // =========================
    [Header("Startup Default Color")]
    [Tooltip("开启后：Play 启动时强制把当前模型显示为中性灰，并把 HSV 同步到该颜色。")]
    public bool forceNeutralGrayOnStart = true;

    [Tooltip("中性灰颜色（默认 50% 灰）。你可以改成更亮/更暗的灰。")]
    public Color neutralGray = new Color(0.5f, 0.5f, 0.5f, 1f);

    [Header("Current HSV (debug)")]
    [Range(0f, 1f)] public float hue01 = 0f;
    [Range(0f, 1f)] public float sat01 = 0f;   // ✅ 灰色饱和度应为 0
    [Range(0f, 1f)] public float val01 = 0.5f; // ✅ 灰色明度可配合 neutralGray

    [Header("Current Color (debug)")]
    public Color currentColor = Color.white;

    private Texture2D _svTex;
    private Texture2D _hueTex;

    private Color[] originalColors;
    private float _lastHueForSV = -1f;

    void Start()
    {
        CacheOriginalColors();

        // ✅ 先把“默认显示颜色”设为中性灰（不依赖 UDP，不会再红）
        if (forceNeutralGrayOnStart)
        {
            currentColor = neutralGray;

            // 把 HSV 同步到这个灰色（UI/调试一致）
            Color.RGBToHSV(currentColor, out hue01, out sat01, out val01);
        }
        else
        {
            // 保持 inspector 里的 HSV
            currentColor = Color.HSVToRGB(hue01, sat01, val01);
        }

        BuildHueTexture();
        BuildSVTexture(force: true);

        ApplyColorToCurrentModel();
        UpdateCursors();
    }

    // =====================================================
    // 外部调用：每帧从 Receiver 更新 HSV
    // =====================================================
    public void UpdateFromReceiver()
    {
        if (handReceiver == null) return;

        float h = Mathf.Clamp01(handReceiver.latestHue01);
        float s = Mathf.Clamp01(handReceiver.latestSat01);
        float v = Mathf.Clamp01(handReceiver.latestVal01);

        if (invertV) v = 1f - v;

        UpdateHSV(h, s, v);
    }

    public void UpdateFromMediapipe(float hue01, float sat01, float val01, bool invertV = false)
    {
        hue01 = Mathf.Clamp01(hue01);
        sat01 = Mathf.Clamp01(sat01);
        val01 = Mathf.Clamp01(invertV ? (1f - val01) : val01);

        UpdateHSV(hue01, sat01, val01);
    }

    public void UpdateHSV(float h01, float s01, float v01)
    {
        hue01 = Mathf.Clamp01(h01);
        sat01 = Mathf.Clamp01(s01);
        val01 = Mathf.Clamp01(v01);

        if (Mathf.Abs(hue01 - _lastHueForSV) > 0.001f)
            BuildSVTexture(force: true);

        currentColor = Color.HSVToRGB(hue01, sat01, val01);

        ApplyColorToCurrentModel();
        UpdateCursors();
    }

    public void OnModelSwitched()
    {
        CacheOriginalColors();

        // ✅ 你要求“所有模型启动都是中性灰”
        // 这里确保：切换到新模型时也立刻是灰（直到你进入 ColorSelection 用 UDP 覆盖）
        currentColor = neutralGray;
        Color.RGBToHSV(currentColor, out hue01, out sat01, out val01);

        BuildSVTexture(force: true);
        ApplyColorToCurrentModel();
        UpdateCursors();
    }

    public void ResetColor()
    {
        if (modelManager == null || modelManager.models == null || modelManager.models.Count == 0)
            return;

        int idx = modelManager.currentIndex;
        if (idx < 0 || idx >= modelManager.models.Count) return;

        GameObject current = modelManager.models[idx];
        if (current == null) return;

        Renderer r = current.GetComponentInChildren<Renderer>();
        if (r == null)
        {
            Debug.LogError("[Color] ResetColor: Renderer not found.");
            return;
        }

        // ✅ Reset 也回到中性灰（符合你“统一启动颜色”策略）
        currentColor = neutralGray;
        ApplyColorToRenderer(r, currentColor);

        Color.RGBToHSV(currentColor, out hue01, out sat01, out val01);
        BuildSVTexture(force: true);
        UpdateCursors();

        Debug.Log("[Color] 颜色已重置为中性灰");
    }

    // =========================
    // 贴图生成（可选）
    // =========================
    private void BuildHueTexture()
    {
        if (hueBar == null) return;

        if (_hueTex == null || _hueTex.width != hueResolution)
        {
            _hueTex = new Texture2D(hueResolution, 1, TextureFormat.RGBA32, false);
            _hueTex.wrapMode = TextureWrapMode.Clamp;
            _hueTex.filterMode = FilterMode.Bilinear;
        }

        for (int x = 0; x < hueResolution; x++)
        {
            float h = (float)x / (hueResolution - 1);
            _hueTex.SetPixel(x, 0, Color.HSVToRGB(h, 1f, 1f));
        }
        _hueTex.Apply();
        hueBar.texture = _hueTex;
    }

    private void BuildSVTexture(bool force)
    {
        if (svSquare == null) return;
        if (!force && Mathf.Abs(hue01 - _lastHueForSV) < 0.001f) return;

        _lastHueForSV = hue01;

        if (_svTex == null || _svTex.width != svResolution)
        {
            _svTex = new Texture2D(svResolution, svResolution, TextureFormat.RGBA32, false);
            _svTex.wrapMode = TextureWrapMode.Clamp;
            _svTex.filterMode = FilterMode.Bilinear;
        }

        for (int y = 0; y < svResolution; y++)
        {
            float v = (float)y / (svResolution - 1);
            for (int x = 0; x < svResolution; x++)
            {
                float s = (float)x / (svResolution - 1);
                _svTex.SetPixel(x, y, Color.HSVToRGB(hue01, s, v));
            }
        }
        _svTex.Apply();
        svSquare.texture = _svTex;
    }

    // =========================
    // ⭐ 核心：写颜色到 Renderer
    // =========================
    private void ApplyColorToCurrentModel()
    {
        if (modelManager == null || modelManager.models == null || modelManager.models.Count == 0)
            return;

        int idx = modelManager.currentIndex;
        if (idx < 0 || idx >= modelManager.models.Count) return;

        GameObject current = modelManager.models[idx];
        if (current == null) return;

        Renderer r = current.GetComponentInChildren<Renderer>();
        if (r == null)
        {
            Debug.LogWarning("[Color] ApplyColor: Renderer not found.");
            return;
        }

        ApplyColorToRenderer(r, currentColor);
    }

    private void ApplyColorToRenderer(Renderer r, Color color)
    {
        if (r == null) return;

        // 注意：Play 模式使用 r.material 会生成实例（Material (Instance)）
        // 这里属于“颜色控制”的职责：我们接受实例化，但只写颜色属性，避免改动其它参数。
        Material mat = Application.isPlaying ? r.material : r.sharedMaterial;
        if (mat == null) return;

        // ✅ URP/HDRP
        if (mat.HasProperty("_BaseColor"))
            mat.SetColor("_BaseColor", color);

        // ✅ Built-in Standard
        if (mat.HasProperty("_Color"))
            mat.SetColor("_Color", color);
    }

    // =========================
    // Cursor 更新（可选）
    // =========================
    private void UpdateCursors()
    {
        if (svSquare != null && svCursor != null)
        {
            RectTransform rt = svSquare.rectTransform;
            Vector2 size = rt.rect.size;
            svCursor.anchoredPosition = new Vector2(
                Mathf.Lerp(-size.x * 0.5f, size.x * 0.5f, sat01),
                Mathf.Lerp(-size.y * 0.5f, size.y * 0.5f, val01)
            );
        }

        if (hueBar != null && hueCursor != null)
        {
            RectTransform rt = hueBar.rectTransform;
            Vector2 size = rt.rect.size;
            hueCursor.anchoredPosition = new Vector2(
                Mathf.Lerp(-size.x * 0.5f, size.x * 0.5f, hue01), 0f
            );
        }
    }

    // =========================
    // 原始颜色缓存（保留）
    // =========================
    private void CacheOriginalColors()
    {
        if (modelManager == null || modelManager.models == null) return;

        int count = modelManager.models.Count;
        originalColors = new Color[count];

        for (int i = 0; i < count; i++)
        {
            GameObject obj = modelManager.models[i];
            if (obj == null)
            {
                originalColors[i] = Color.white;
                continue;
            }

            Renderer r = obj.GetComponentInChildren<Renderer>();
            if (r != null && r.sharedMaterial != null)
                originalColors[i] = r.sharedMaterial.color;
            else
                originalColors[i] = Color.white;
        }
    }
}
