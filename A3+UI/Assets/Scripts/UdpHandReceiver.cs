using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using UnityEngine;

/// <summary>
/// ====== Shared Data Models (V2 HSV-only) ======
/// 放在文件顶层，保证 InteractionManager / ColorController 都能直接引用 OneHandStatus / HandStatusMessage
/// </summary>

[Serializable]
public class OneHandStatus
{
    public string move;       // "Up/Down/Left/Right/Still"
    public string gesture;    // "grab/pinch/open_palm/other/fist/none" 或 legacy 名
}

[Serializable]
public class HandStatusMessage
{
    public OneHandStatus Left;
    public OneHandStatus Right;
}

[Serializable]
public class OneHandStatusV2
{
    public string direction;   // "Left/Right/Up/Down/Still"
    public string gesture;     // "grab/pinch/open_palm/other/fist/none"
    public float[] sv;         // [S, V] 0..1
}

[Serializable]
public class SliderStatus
{
    public float value;        // Hue 0..1
    public bool locked;        // optional
}

[Serializable]
public class HandStatusMessageV2
{
    public OneHandStatusV2 Left;
    public OneHandStatusV2 Right;
    public SliderStatus slider;
    public SliderStatus controlSlider;   // ✅ NEW
    public string action;
}

/// <summary>
/// V2 HSV-only Receiver:
/// - InteractionManager 读取 latestStatus.Left/Right(move/gesture)
/// - ColorController 读取 latestHue01 + latestSat01/latestVal01
/// - action 通过 latestAction 提供
///
/// ✅ 兼容：补回 latestSlider（旧 InteractionManager 仍可读 latestSlider.value/locked）
/// </summary>
public class UdpHandReceiver : MonoBehaviour
{
    [Header("UDP 设置")]
    public int listenPort = 5005;

    [Header("Gesture 兼容开关（可选）")]
    [Tooltip("如果你的 InteractionManager 只识别 Pinch/OpenPalm/Fist/Other/None，开启后会把 grab->Pinch, open_palm->OpenPalm 等。更干净做法是让 IM 同时识别 grab/open_palm。")]
    public bool mapGestureToLegacyNames = false;

    // ===========================
    // Latest Public Data
    // ===========================
    
    [Header("最新手部状态（V2 HSV-only）")]
    public HandStatusMessage latestStatus = new HandStatusMessage();

    [Header("HSV 输入（给 ColorController 直接使用）")]
    [Range(0f, 1f)] public float latestHue01 = 0f;   // slider.value
    [Range(0f, 1f)] public float latestSat01 = 1f;   // Left.sv[0]
    [Range(0f, 1f)] public float latestVal01 = 1f;   // Left.sv[1]
    public bool latestHueLocked = false;

    [Header("通用滑条（给 Shape/Material/Light 使用）")]
    [Range(0f, 1f)] public float latestControlSlider01 = 0f;
    public bool latestControlSliderLocked = false;


    [Header("action（V2）")]
    public string latestAction = "none";

    // ===========================
    // ✅ Compatibility: keep latestSlider for old InteractionManager code
    // ===========================
    [Header("兼容字段（旧 IM 读取 latestSlider.value/locked）")]
    public SliderStatus latestSlider = new SliderStatus(); // value/locked 映射自 latestHue01/latestHueLocked

    // ===========================
    // UDP internals
    // ===========================
    private UdpClient udpClient;
    private IPEndPoint remoteEndPoint;

    // thread-safe pending
    private readonly object _lock = new object();
    private HandStatusMessage _pendingStatus = null;
    private float? _pendingHue = null;
    private float? _pendingS = null;
    private float? _pendingV = null;
    private bool? _pendingHueLocked = null;
    private string _pendingAction = null;
    private float? _pendingControlSlider = null;
    private bool? _pendingControlSliderLocked = null;


    void Start()
    {
        // init defaults
        latestStatus.Left = NewDefaultHand();
        latestStatus.Right = NewDefaultHand();

        // init compat slider
        latestSlider.value = latestHue01;
        latestSlider.locked = latestHueLocked;

        try
        {
            udpClient = new UdpClient(listenPort);
            remoteEndPoint = new IPEndPoint(IPAddress.Any, 0);
            udpClient.BeginReceive(ReceiveCallback, null);
            Debug.Log("UDP 监听已启动（V2 HSV-only），端口 = " + listenPort);
        }
        catch (Exception e)
        {
            Debug.LogError("UDP 监听启动失败: " + e);
        }
    }

    void Update()
    {
        lock (_lock)
        {
            if (_pendingStatus != null)
            {
                latestStatus = _pendingStatus;
                _pendingStatus = null;
            }

            if (_pendingHue.HasValue) { latestHue01 = Mathf.Clamp01(_pendingHue.Value); _pendingHue = null; }
            if (_pendingS.HasValue) { latestSat01 = Mathf.Clamp01(_pendingS.Value); _pendingS = null; }
            if (_pendingV.HasValue) { latestVal01 = Mathf.Clamp01(_pendingV.Value); _pendingV = null; }
            if (_pendingHueLocked.HasValue) { latestHueLocked = _pendingHueLocked.Value; _pendingHueLocked = null; }

            if (_pendingControlSlider.HasValue) { latestControlSlider01 = Mathf.Clamp01(_pendingControlSlider.Value); _pendingControlSlider = null; }
            if (_pendingControlSliderLocked.HasValue) { latestControlSliderLocked = _pendingControlSliderLocked.Value; _pendingControlSliderLocked = null; }

            if (_pendingAction != null)
            {
                latestAction = _pendingAction;
                _pendingAction = null;
            }

            // ✅ 同步兼容字段：让旧 InteractionManager 仍可读 latestSlider
            latestSlider.value = latestHue01;
            latestSlider.locked = latestHueLocked;
        }
    }

    private void ReceiveCallback(IAsyncResult ar)
    {
        if (udpClient == null) return;

        try
        {
            byte[] bytes = udpClient.EndReceive(ar, ref remoteEndPoint);
            string json = Encoding.UTF8.GetString(bytes);
            if (string.IsNullOrEmpty(json)) return;

            ParseV2HSV(json);
        }
        catch (Exception e)
        {
            Debug.LogWarning("UDP 接收或 JSON 解析出错: " + e);
        }
        finally
        {
            if (udpClient != null)
                udpClient.BeginReceive(ReceiveCallback, null);
        }
    }

    // ===========================
    // Parse V2 HSV-only
    // Expected JSON:
    // {
    //  "Left":  {"direction":"...","gesture":"...","sv":[s,v]},
    //  "Right": {"direction":"...","gesture":"..."},
    //  "slider":{"value":0.58,"locked":false},
    //  "action":"confirm_color"
    // }
    // ===========================
    private void ParseV2HSV(string json)
    {
        HandStatusMessageV2 msg2 = JsonUtility.FromJson<HandStatusMessageV2>(json);
        if (msg2 == null)
        {
            Debug.LogWarning("V2 HSV JsonUtility.FromJson 返回 null，JSON = " + json);
            return;
        }

        HandStatusMessage mapped = new HandStatusMessage
        {
            Left = MapHand(msg2.Left),
            Right = MapHand(msg2.Right)
        };

        // Hue
        float hue = (msg2.slider != null) ? msg2.slider.value : latestHue01;
        bool hueLocked = (msg2.slider != null) ? msg2.slider.locked : latestHueLocked;

        float control = (msg2.controlSlider != null) ? msg2.controlSlider.value : latestControlSlider01;
        bool controlLocked = (msg2.controlSlider != null) ? msg2.controlSlider.locked : latestControlSliderLocked;

        // SV（如果 Left.sv 缺失，则保持上一帧，避免突然跳黑）
        float s = latestSat01;
        float v = latestVal01;
        if (msg2.Left != null && msg2.Left.sv != null && msg2.Left.sv.Length >= 2)
        {
            s = msg2.Left.sv[0];
            v = msg2.Left.sv[1];
        }

        string action = string.IsNullOrEmpty(msg2.action) ? "none" : msg2.action;

        lock (_lock)
        {
            _pendingStatus = mapped;
            _pendingHue = hue;
            _pendingS = s;
            _pendingV = v;
            _pendingHueLocked = hueLocked;
            _pendingAction = action;
            _pendingControlSlider = control;
            _pendingControlSliderLocked = controlLocked;

        }
    }

    private OneHandStatus MapHand(OneHandStatusV2 h2)
    {
        OneHandStatus h = NewDefaultHand();
        if (h2 == null) return h;

        h.move = string.IsNullOrEmpty(h2.direction) ? "Still" : h2.direction;

        // 默认：保留 V2 原样（grab/open_palm/...）
        string g = string.IsNullOrEmpty(h2.gesture) ? "none" : h2.gesture.Trim();

        if (mapGestureToLegacyNames)
            g = MapGestureToLegacy(g);

        h.gesture = g;

        SanitizeHand(h);
        return h;
    }

    private string MapGestureToLegacy(string g)
    {
        switch (g.ToLowerInvariant())
        {
            case "none": return "None";
            case "fist": return "Fist";
            case "pinch": return "Pinch";
            case "grab": return "Pinch";         // grab -> Pinch（兼容旧 IM）
            case "open_palm": return "OpenPalm";
            case "other": return "Other";
            default: return "Other";
        }
    }

    private void SanitizeHand(OneHandStatus h)
    {
        if (h == null) return;
        if (string.IsNullOrEmpty(h.move)) h.move = "Still";
        if (string.IsNullOrEmpty(h.gesture)) h.gesture = "none";
    }

    private OneHandStatus NewDefaultHand()
    {
        return new OneHandStatus
        {
            move = "Still",
            gesture = "none"
        };
    }

    void OnApplicationQuit()
    {
        if (udpClient != null)
        {
            udpClient.Close();
            udpClient = null;
        }
    }
}
