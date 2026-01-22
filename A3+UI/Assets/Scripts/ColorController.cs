using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UIPlugin;

public class ColorController : MonoBehaviour
{
    [Header("Model Source")]
    public ModelManager modelManager;

    [Header("Input Source (UDP Receiver)")]
    public UdpHandReceiver handReceiver;

    // ========= UI (Runtime Auto Bind) =========
    [Header("HSV UI (Runtime Auto Bind)")]
    public RawImage svSquare;
    public RawImage hueBar;
    public RectTransform svCursor;
    public RectTransform hueCursor;

    [Header("Auto Bind Runtime UI (Recommended for UI Auto)")]
    public bool autoBindRuntimeUI = true;

    [Tooltip("用 StepController 作为 UI 根锚点（最稳）")]
    public StepController stepController;

    [Tooltip("这些名字要和 stepColorPanel 下面的对象名一致")]
    public string svRawImageName = "SV_RawImage";
    public string hueRawImageName = "Hue_RawImage";
    public string svCursorName = "SV_Cursor";
    public string hueCursorName = "Hue_Cursor";

    [Tooltip("自动绑定重试间隔")]
    public float autoBindInterval = 0.25f;

    private int _boundUIRootId = 0;
    private float _nextBindTime = 0f;

    // ========= Texture =========
    [Header("Texture Resolution")]
    public int svResolution = 256;
    public int hueResolution = 512;

    private Texture2D _svTex;
    private Texture2D _hueTex;
    private float _lastHueForSV = -1f;

    // ========= Default / Reset Color =========
    [Header("Startup / Reset Color")]
    public bool forceNeutralGrayOnStart = true;
    public Color neutralGray = new Color(0.5f, 0.5f, 0.5f, 1f);

    [Header("Current HSV (debug)")]
    [Range(0f, 1f)] public float hue01 = 0f;
    [Range(0f, 1f)] public float sat01 = 0f;
    [Range(0f, 1f)] public float val01 = 0.5f;

    [Header("Current Color (debug)")]
    public Color currentColor = Color.white;

    [Header("Mapping")]
    public bool invertV = false;

    // （保留）原始颜色缓存，如你后续要恢复“模型原色”可用
    private Color[] originalColors;

    void Start()
    {
        // ✅ Auto UI 情况：Receiver 可能晚出现，先尝试找一次（不改变逻辑，只增强稳定性）
        if (handReceiver == null)
            handReceiver = FindObjectOfType<UdpHandReceiver>(true);

        // 1) 先确定默认颜色（中性灰）
        if (forceNeutralGrayOnStart)
        {
            currentColor = neutralGray;
            Color.RGBToHSV(currentColor, out hue01, out sat01, out val01);
        }
        else
        {
            currentColor = Color.HSVToRGB(hue01, sat01, val01);
        }

        // 2) 贴图生成：不依赖 UI 是否绑定成功（关键）
        EnsureHueTextureBuilt();
        EnsureSVTextureBuilt(force: true);

        // 3) AutoBind UI（UI Auto 克隆时非常关键）
        if (autoBindRuntimeUI)
        {
            TryAutoBindRuntimeUI(force: true);
            PushTexturesToUIIfReady();
            UpdateCursors();
        }

        // 4) 初始化模型颜色
        CacheOriginalColors();
        ApplyColorToCurrentModel();
    }

    void Update()
    {
        // ✅ 注意：我们仍然不在 Update() 里自动读取 Receiver 来改颜色
        // 颜色更新只由 InteractionManager 在 ColorSelection 阶段调用 UpdateFromMediapipe() 完成
        // 这样不会因为你在 Shape/Material/Light 阶段把 Hue 当通用 slider 而误改颜色。

        if (!autoBindRuntimeUI) return;

        if (Time.time >= _nextBindTime)
        {
            _nextBindTime = Time.time + autoBindInterval;

            // ✅ Auto UI：Receiver/StepController 可能运行时出现，补一次自动绑定
            if (handReceiver == null)
                handReceiver = FindObjectOfType<UdpHandReceiver>(true);

            // 绑定丢失/尚未绑定 -> 重绑
            if (svSquare == null || hueBar == null ||
                svSquare.gameObject == null || hueBar.gameObject == null)
            {
                TryAutoBindRuntimeUI(force: true);
                PushTexturesToUIIfReady();
                UpdateCursors();
            }
        }
    }

    // =====================================================
    // 外部调用：从 Receiver 更新 HSV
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

    // ✅ InteractionManager 当前会调用这个（ColorSelection Preview 时每帧喂入）
    public void UpdateFromMediapipe(float h01, float s01, float v01, bool invertV = false)
    {
        h01 = Mathf.Clamp01(h01);
        s01 = Mathf.Clamp01(s01);
        v01 = Mathf.Clamp01(invertV ? (1f - v01) : v01);

        UpdateHSV(h01, s01, v01);
    }

    public void UpdateHSV(float h01, float s01, float v01)
    {
        hue01 = Mathf.Clamp01(h01);
        sat01 = Mathf.Clamp01(s01);
        val01 = Mathf.Clamp01(v01);

        // Hue 变化 -> 重绘 SV
        if (Mathf.Abs(hue01 - _lastHueForSV) > 0.001f)
            EnsureSVTextureBuilt(force: true);

        currentColor = Color.HSVToRGB(hue01, sat01, val01);

        ApplyColorToCurrentModel();
        PushTexturesToUIIfReady();
        UpdateCursors();
    }

    public void OnModelSwitched()
    {
        CacheOriginalColors();

        // 切模型也回到中性灰（你的策略）
        currentColor = neutralGray;
        Color.RGBToHSV(currentColor, out hue01, out sat01, out val01);

        EnsureSVTextureBuilt(force: true);
        ApplyColorToCurrentModel();

        PushTexturesToUIIfReady();
        UpdateCursors();
    }

    // ✅ 必须存在：InteractionManager 会调用
    public void ResetColor()
    {
        currentColor = neutralGray;
        Color.RGBToHSV(currentColor, out hue01, out sat01, out val01);

        EnsureSVTextureBuilt(force: true);
        ApplyColorToCurrentModel();

        PushTexturesToUIIfReady();
        UpdateCursors();

        Debug.Log("[ColorController] ResetColor -> Neutral Gray");
    }

    // =====================================================
    // Texture Build (IMPORTANT: do NOT depend on UI refs)
    // =====================================================
    private void EnsureHueTextureBuilt()
    {
        if (_hueTex != null && _hueTex.width == hueResolution) return;

        _hueTex = new Texture2D(hueResolution, 1, TextureFormat.RGBA32, false);
        _hueTex.wrapMode = TextureWrapMode.Clamp;
        _hueTex.filterMode = FilterMode.Bilinear;

        for (int x = 0; x < hueResolution; x++)
        {
            float h = (float)x / (hueResolution - 1);
            _hueTex.SetPixel(x, 0, Color.HSVToRGB(h, 1f, 1f));
        }
        _hueTex.Apply();
    }

    private void EnsureSVTextureBuilt(bool force)
    {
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
    }

    private void PushTexturesToUIIfReady()
    {
        if (hueBar != null)
        {
            EnsureHueTextureBuilt();
            hueBar.texture = _hueTex;
        }

        if (svSquare != null)
        {
            if (_svTex == null) EnsureSVTextureBuilt(force: true);
            svSquare.texture = _svTex;
        }
    }

    // =====================================================
    // Apply Color to Model
    // =====================================================
    private void ApplyColorToCurrentModel()
    {
        if (modelManager == null || modelManager.models == null || modelManager.models.Count == 0)
            return;

        int idx = modelManager.currentIndex;
        if (idx < 0 || idx >= modelManager.models.Count) return;

        GameObject current = modelManager.models[idx];
        if (current == null) return;

        Renderer r = current.GetComponentInChildren<Renderer>(true);
        if (r == null)
        {
            Debug.LogWarning("[ColorController] Renderer not found on current model.");
            return;
        }

        Material mat = Application.isPlaying ? r.material : r.sharedMaterial;
        if (mat == null) return;

        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", currentColor);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", currentColor);
    }

    // =====================================================
    // Cursors
    // =====================================================
    private void UpdateCursors()
    {
        if (svSquare != null && svCursor != null)
        {
            RectTransform rt = svSquare.rectTransform;
            Vector2 size = rt.rect.size;

            // 注意：这里光标显示的是当前 val01
            // 如果你 UI 的 V 轴视觉上是“上亮下暗”，但你的输入是相反，可在 IM 调用 UpdateFromMediapipe 时 invertV=true
            float x = Mathf.Lerp(-size.x * 0.5f, size.x * 0.5f, sat01);
            float y = Mathf.Lerp(-size.y * 0.5f, size.y * 0.5f, val01);
            svCursor.anchoredPosition = new Vector2(x, y);
        }

        if (hueBar != null && hueCursor != null)
        {
            RectTransform rt = hueBar.rectTransform;
            Vector2 size = rt.rect.size;

            float x = Mathf.Lerp(-size.x * 0.5f, size.x * 0.5f, hue01);
            hueCursor.anchoredPosition = new Vector2(x, 0f);
        }
    }

    // =====================================================
    // Auto Bind Runtime UI
    // =====================================================
    private void TryAutoBindRuntimeUI(bool force)
    {
        if (stepController == null)
        {
#if UNITY_2023_1_OR_NEWER
            stepController = Object.FindFirstObjectByType<StepController>(FindObjectsInactive.Include);
#else
            stepController = FindObjectOfType<StepController>(true);
#endif
            if (stepController == null) return;
        }

        GameObject colorPanel = stepController.stepColorPanel;
        if (colorPanel == null) return;

        int rootId = colorPanel.GetInstanceID();
        if (!force && _boundUIRootId == rootId && svSquare != null && hueBar != null) return;

        svSquare = FindRawImageByName(colorPanel.transform, svRawImageName);
        hueBar = FindRawImageByName(colorPanel.transform, hueRawImageName);
        svCursor = FindRectByName(colorPanel.transform, svCursorName);
        hueCursor = FindRectByName(colorPanel.transform, hueCursorName);

        if (svSquare != null || hueBar != null)
        {
            _boundUIRootId = rootId;
            Debug.Log($"[ColorController] Runtime UI bound -> panel={colorPanel.name}, sv={(svSquare != null)}, hue={(hueBar != null)}");
        }
        else
        {
            Debug.LogWarning($"[ColorController] Runtime UI bind failed under {colorPanel.name}. " +
                             $"Check names: SV={svRawImageName}, Hue={hueRawImageName}");
        }
    }

    private RawImage FindRawImageByName(Transform root, string name)
    {
        if (root == null || string.IsNullOrEmpty(name)) return null;
        var raws = root.GetComponentsInChildren<RawImage>(true);
        foreach (var r in raws)
            if (r != null && r.name == name) return r;
        return null;
    }

    private RectTransform FindRectByName(Transform root, string name)
    {
        if (root == null || string.IsNullOrEmpty(name)) return null;
        var rects = root.GetComponentsInChildren<RectTransform>(true);
        foreach (var rt in rects)
            if (rt != null && rt.name == name) return rt;
        return null;
    }

    // =====================================================
    // Original color cache (optional)
    // =====================================================
    private void CacheOriginalColors()
    {
        if (modelManager == null || modelManager.models == null) return;

        int count = modelManager.models.Count;
        originalColors = new Color[count];

        for (int i = 0; i < count; i++)
        {
            GameObject obj = modelManager.models[i];
            if (obj == null) { originalColors[i] = Color.white; continue; }

            Renderer r = obj.GetComponentInChildren<Renderer>(true);
            if (r != null && r.sharedMaterial != null)
                originalColors[i] = r.sharedMaterial.color;
            else
                originalColors[i] = Color.white;
        }
    }
}
