using System;
using UnityEngine;
using UIPlugin; // ✅ StepController

public enum InteractionState
{
    BackgroundSelection,
    ShapeSelection,
    ColorSelection,
    MaterialRoughness,
    LightControl,
    Done
}

public enum StepLockPhase
{
    Preview,
    PreLocked,
    FinalLocked
}

public enum LightControlMode
{
    Exposure,
    Rotation
}

public class InteractionManager : MonoBehaviour
{
    [Header("输入源 (HSV-only Receiver)")]
    public UdpHandReceiver handReceiver;

    [Header("子控制器")]
    public ModelManager modelManager;
    public ColorController colorController;
    public MaterialController materialController;
    public HdriLightController lightController;

    [Header("UI Step Controller")]
    public StepController stepController;

    [Header("当前交互状态")]
    public InteractionState currentState = InteractionState.BackgroundSelection;

    [Header("翻页冷却（切模型/切材质/切曝光旋转）")]
    public float modelSwitchCooldown = 0.35f;
    public float materialSwitchCooldown = 0.35f;
    public float lightModeSwitchCooldown = 0.35f;

    [Header("背景选择冷却（切 HDRI）")]
    public float hdriSwitchCooldown = 0.35f;

    [Header("反射探针（可选）")]
    public ReflectionProbe reflectionProbe;

    // ===========================
    // ✅ Left 翻页手感（MoveRepeatGate）
    // ===========================
    [Header("Left 翻页手感（更灵敏 + 可按住重复）")]
    public int moveStableFrames = 2;
    public float pageRepeatInterval = 0.35f;
    public float pageFirstDelay = 0.05f;

    // ✅ 单向循环翻页：忽略 Left/Right 方向差异，永远 Next
    [Header("单向循环翻页（忽略左右方向）")]
    public bool forceSingleDirectionPaging = true;

    private MoveRepeatGate _gateHDRI = new MoveRepeatGate();
    private MoveRepeatGate _gateModel = new MoveRepeatGate();
    private MoveRepeatGate _gateMaterial = new MoveRepeatGate();
    private MoveRepeatGate _gateLightMode = new MoveRepeatGate();

    // ===========================
    // ✅ 右手锁定纠错（防秒锁/抖动/无操作上锁）
    // ===========================
    [Header("右手锁定纠错")]
    [Tooltip("状态切换后忽略 pinch 的保护时间窗（秒）")]
    public float pinchIgnoreAfterStateChange = 0.35f;

    [Tooltip("手势需要稳定多少帧才认为有效（pinch/fist）")]
    public int gestureStableFrames = 3;

    [Tooltip("锁定事件冷却（秒），避免连续误触发")]
    public float lockCooldown = 0.25f;

    [Header("预锁定确认：双 Pinch 进入下一阶段")]
    [Tooltip("预锁定状态下：需要几次 Pinch（上升沿）才确认进入下一阶段")]
    public int prelockConfirmPinchNeeded = 2;

    [Tooltip("两次 Pinch 最大间隔（秒），超过则计数清零")]
    public float prelockDoublePinchTimeout = 1.2f;

    // ===========================
    // 内部状态
    // ===========================
    private StepLockPhase rightPhase = StepLockPhase.Preview;

    private float lastModelSwitchTime = -999f;
    private float lastMaterialSwitchTime = -999f;
    private float lastLightModeSwitchTime = -999f;
    private float lastHdriSwitchTime = -999f;

    private string prevAction = "none"; // 兼容保留
    private LightControlMode lightMode = LightControlMode.Exposure;

    private InteractionState _prevStateForUI = (InteractionState)(-1);

    // --- 右手手势稳定统计 & 上升沿武装 ---
    private float _stateEnterTime = -999f;
    private float _lastPinchEdgeTime = -999f;

    private string _rStableGesture = "none";
    private int _rStableCount = 0;
    private bool _pinchArmed = false; // 必须先稳定非pinch后才允许触发 pinch edge

    // --- 预锁定双 pinch 计数 ---
    private int _prelockPinchCount = 0;
    private float _prelockFirstPinchTime = -999f;

    void Start()
    {
        TryAutoBindStepController(force: false);
        ResetAllMoveGates();

        _stateEnterTime = Time.time;
        ResetRightGestureStability();
        ResetPrelockConfirm();
    }

    void Update()
    {
        if (handReceiver == null) return;

        OneHandStatus left = (handReceiver.latestStatus != null) ? handReceiver.latestStatus.Left : null;
        OneHandStatus right = (handReceiver.latestStatus != null) ? handReceiver.latestStatus.Right : null;

        // ✅ 每帧更新右手稳定/上升沿武装（防秒锁核心）
        UpdateRightGestureStability(right);

        // =========================================================
        // ✅ 关键改动：Shape / Roughness / Light 的 slider 输入统一改用 latestHue01
        // =========================================================
        float sliderValue01 = GetHueSlider01(); // ← 原本是 latestControlSlider01
        bool sliderLocked = GetHueSliderLocked(); // ← 原本是 latestControlSliderLocked

        string actionNow = GetAction();               // 兼容保留
        bool actionJust = IsActionJustHappened(actionNow);

        bool leftGrab = IsLeftGrabGesture(left);

        switch (currentState)
        {
            case InteractionState.BackgroundSelection:
                HandleBackgroundSelection(left, right, actionNow, actionJust);
                break;

            case InteractionState.ShapeSelection:
                HandleShapeSelection(left, right, sliderValue01, leftGrab, sliderLocked, actionNow, actionJust);
                break;

            case InteractionState.ColorSelection:
                HandleColorSelection(right, actionNow, actionJust);
                break;

            case InteractionState.MaterialRoughness:
                HandleMaterial(left, right, sliderValue01, leftGrab, sliderLocked, actionNow, actionJust);
                break;

            case InteractionState.LightControl:
                HandleLight(left, right, sliderValue01, leftGrab, sliderLocked, actionNow, actionJust);
                break;

            case InteractionState.Done:
                break;
        }

        UpdateReflectionProbeBasedOnInput(left, right);

        prevAction = string.IsNullOrEmpty(actionNow) ? "none" : actionNow;
    }

    void LateUpdate()
    {
        TryAutoBindStepController(force: false);

        if (stepController != null && _prevStateForUI != currentState)
        {
            stepController.SetStepByState(currentState);
            _prevStateForUI = currentState;
            Debug.Log($"[IM] UI synced -> {currentState}");
        }
    }

    // =========================================================
    // ✅ 状态切换统一入口（保护窗+稳定统计重置）
    // =========================================================
    void SwitchState(InteractionState next)
    {
        currentState = next;

        if (stepController != null) stepController.SetStepByState(currentState);

        ResetAllMoveGates();

        rightPhase = StepLockPhase.Preview;
        _stateEnterTime = Time.time;

        ResetRightGestureStability();
        ResetPrelockConfirm();
    }

    void ResetAllMoveGates()
    {
        _gateHDRI.Reset();
        _gateModel.Reset();
        _gateMaterial.Reset();
        _gateLightMode.Reset();
    }

    void ResetRightGestureStability()
    {
        _rStableGesture = "none";
        _rStableCount = 0;
        _pinchArmed = false;
        _lastPinchEdgeTime = -999f;
    }

    void ResetPrelockConfirm()
    {
        _prelockPinchCount = 0;
        _prelockFirstPinchTime = -999f;
    }

    // =========================================================
    // 0) BackgroundSelection：HDRI 背景选择
    // =========================================================
    void HandleBackgroundSelection(OneHandStatus left, OneHandStatus right, string actionNow, bool actionJust)
    {
        if (lightController == null) return;

        if (right != null)
        {
            if (rightPhase == StepLockPhase.PreLocked && IsFistStable())
            {
                lightController.ResetHDRIToInitial(forceRefresh: true);
                rightPhase = StepLockPhase.Preview;
                ResetPrelockConfirm();
                Debug.Log("【BG】Fist(稳定>=3帧)：取消预锁定 + 恢复初始 HDRI");
                return;
            }

            if (rightPhase == StepLockPhase.Preview && CanEnterPreLockByPinch())
            {
                rightPhase = StepLockPhase.PreLocked;
                ResetPrelockConfirm();
                Debug.Log("【BG】Pinch(稳定+上升沿)：进入预锁定");
                return;
            }

            if (rightPhase == StepLockPhase.PreLocked && ConsumePrelockConfirmPinch())
            {
                Debug.Log("【BG】预锁定：双 Pinch 确认 → 进入 ShapeSelection");
                rightPhase = StepLockPhase.Preview;
                SwitchState(InteractionState.ShapeSelection);
                return;
            }
        }

        if (rightPhase != StepLockPhase.Preview) return;

        if (left != null && (IsOpenPalm(left) || IsOther(left)))
            TrySwitchHDRIByLeftRight(left);
    }

    void TrySwitchHDRIByLeftRight(OneHandStatus left)
    {
        if (left == null || lightController == null) return;

        _gateHDRI.UpdateMove(left.move);

        if (!_gateHDRI.ShouldFire(moveStableFrames, pageFirstDelay, pageRepeatInterval)) return;
        if (Time.time - lastHdriSwitchTime < hdriSwitchCooldown) return;

        // 单向循环：左右都 Next
        lightController.NextHDRI(forceRefresh: true);

        lastHdriSwitchTime = Time.time;
        _gateHDRI.MarkFired();
    }

    // =========================================================
    // ① ShapeSelection：模型选择 + 形状调整
    // =========================================================
    void HandleShapeSelection(OneHandStatus left, OneHandStatus right, float slider01, bool leftGrab, bool sliderLocked, string actionNow, bool actionJust)
    {
        if (right != null)
        {
            if (rightPhase == StepLockPhase.PreLocked && IsFistStable())
            {
                modelManager?.ResetShape();
                rightPhase = StepLockPhase.Preview;
                ResetPrelockConfirm();
                Debug.Log("【Shape】Fist(稳定>=3帧)：取消预锁定 + 重置形状");
                return;
            }

            if (rightPhase == StepLockPhase.Preview && CanEnterPreLockByPinch())
            {
                rightPhase = StepLockPhase.PreLocked;
                ResetPrelockConfirm();
                Debug.Log("【Shape】Pinch(稳定+上升沿)：进入预锁定");
                return;
            }

            if (rightPhase == StepLockPhase.PreLocked && ConsumePrelockConfirmPinch())
            {
                Debug.Log("【Shape】预锁定：双 Pinch 确认 → 进入 ColorSelection");
                rightPhase = StepLockPhase.Preview;
                SwitchState(InteractionState.ColorSelection);
                return;
            }
        }

        if (rightPhase != StepLockPhase.Preview) return;

        if (left != null && (IsOpenPalm(left) || IsOther(left)))
            TrySwitchModelByLeftRight(left);

        if (modelManager != null && leftGrab && !sliderLocked)
            modelManager.SetShapeNormalized01(slider01);
    }

    void TrySwitchModelByLeftRight(OneHandStatus left)
    {
        if (left == null || modelManager == null) return;

        _gateModel.UpdateMove(left.move);

        if (!_gateModel.ShouldFire(moveStableFrames, pageFirstDelay, pageRepeatInterval)) return;
        if (Time.time - lastModelSwitchTime < modelSwitchCooldown) return;

        modelManager.NextModel();

        materialController?.OnModelSwitched();
        colorController?.OnModelSwitched();

        lastModelSwitchTime = Time.time;
        _gateModel.MarkFired();
    }

    // =========================================================
    // ② ColorSelection：HSV 颜色选择
    // =========================================================
    void HandleColorSelection(OneHandStatus right, string actionNow, bool actionJust)
    {
        if (right != null)
        {
            if (rightPhase == StepLockPhase.PreLocked && IsFistStable())
            {
                colorController?.ResetColor();
                rightPhase = StepLockPhase.Preview;
                ResetPrelockConfirm();
                Debug.Log("【Color】Fist(稳定>=3帧)：取消预锁定 + 重置颜色");
                return;
            }

            if (rightPhase == StepLockPhase.Preview && CanEnterPreLockByPinch())
            {
                rightPhase = StepLockPhase.PreLocked;
                ResetPrelockConfirm();
                Debug.Log("【Color】Pinch(稳定+上升沿)：进入预锁定");
                return;
            }

            if (rightPhase == StepLockPhase.PreLocked && ConsumePrelockConfirmPinch())
            {
                Debug.Log("【Color】预锁定：双 Pinch 确认 → 进入 MaterialRoughness");
                rightPhase = StepLockPhase.Preview;
                SwitchState(InteractionState.MaterialRoughness);
                return;
            }
        }

        // Preview 时无条件喂 HSV（保持原逻辑）
        if (rightPhase == StepLockPhase.Preview && colorController != null && handReceiver != null)
        {
            colorController.UpdateFromMediapipe(
                handReceiver.latestHue01,
                handReceiver.latestSat01,
                handReceiver.latestVal01,
                invertV: false
            );
        }
    }

    // =========================================================
    // ③ MaterialRoughness：材质选择 + 粗糙度
    // =========================================================
    void HandleMaterial(OneHandStatus left, OneHandStatus right, float slider01, bool leftGrab, bool sliderLocked, string actionNow, bool actionJust)
    {
        if (materialController == null) return;

        if (right != null)
        {
            if (rightPhase == StepLockPhase.PreLocked && IsFistStable())
            {
                rightPhase = StepLockPhase.Preview;
                ResetPrelockConfirm();
                Debug.Log("【Material】Fist(稳定>=3帧)：取消预锁定（保留当前材质/粗糙度）");
                return;
            }

            if (rightPhase == StepLockPhase.Preview && CanEnterPreLockByPinch())
            {
                rightPhase = StepLockPhase.PreLocked;
                ResetPrelockConfirm();
                Debug.Log("【Material】Pinch(稳定+上升沿)：进入预锁定");
                return;
            }

            if (rightPhase == StepLockPhase.PreLocked && ConsumePrelockConfirmPinch())
            {
                Debug.Log("【Material】预锁定：双 Pinch 确认 → 进入 LightControl");
                rightPhase = StepLockPhase.Preview;
                SwitchState(InteractionState.LightControl);
                return;
            }
        }

        if (rightPhase != StepLockPhase.Preview) return;

        if (left != null && materialController.EnableMaterialSelection && (IsOpenPalm(left) || IsOther(left)))
            TrySwitchMaterialByLeftRight(left);

        if (leftGrab && !sliderLocked)
            materialController.SetRoughnessNormalized01(slider01);
    }

    void TrySwitchMaterialByLeftRight(OneHandStatus left)
    {
        if (left == null || materialController == null) return;
        if (!materialController.EnableMaterialSelection) return;

        _gateMaterial.UpdateMove(left.move);

        if (!_gateMaterial.ShouldFire(moveStableFrames, pageFirstDelay, pageRepeatInterval)) return;
        if (Time.time - lastMaterialSwitchTime < materialSwitchCooldown) return;

        materialController.NextMaterial();

        lastMaterialSwitchTime = Time.time;
        _gateMaterial.MarkFired();
    }

    // =========================================================
    // ④ LightControl：HDRI 环境光（曝光/旋转）
    // =========================================================
    void HandleLight(OneHandStatus left, OneHandStatus right, float slider01, bool leftGrab, bool sliderLocked, string actionNow, bool actionJust)
    {
        if (lightController == null) return;

        if (right != null)
        {
            if (rightPhase == StepLockPhase.PreLocked && IsFistStable())
            {
                rightPhase = StepLockPhase.Preview;
                ResetPrelockConfirm();
                Debug.Log("【Light】Fist(稳定>=3帧)：取消预锁定（保留曝光/旋转数值）");
                return;
            }

            if (rightPhase == StepLockPhase.Preview && CanEnterPreLockByPinch())
            {
                rightPhase = StepLockPhase.PreLocked;
                ResetPrelockConfirm();
                Debug.Log("【Light】Pinch(稳定+上升沿)：进入预锁定");
                return;
            }

            if (rightPhase == StepLockPhase.PreLocked && ConsumePrelockConfirmPinch())
            {
                Debug.Log("【Light】预锁定：双 Pinch 确认 → Done ✅");
                rightPhase = StepLockPhase.Preview;
                SwitchState(InteractionState.Done);
                return;
            }
        }

        if (rightPhase != StepLockPhase.Preview) return;

        if (left != null && (IsOpenPalm(left) || IsOther(left)))
            TrySwitchLightModeByLeftRight(left);

        if (leftGrab && !sliderLocked)
        {
            if (lightMode == LightControlMode.Exposure)
                lightController.SetExposureNormalized01(slider01);
            else
                lightController.SetRotationNormalized01(slider01);
        }
    }

    void TrySwitchLightModeByLeftRight(OneHandStatus left)
    {
        if (left == null) return;

        _gateLightMode.UpdateMove(left.move);

        if (!_gateLightMode.ShouldFire(moveStableFrames, pageFirstDelay, pageRepeatInterval)) return;
        if (Time.time - lastLightModeSwitchTime < lightModeSwitchCooldown) return;

        lightMode = (lightMode == LightControlMode.Exposure) ? LightControlMode.Rotation : LightControlMode.Exposure;

        lastLightModeSwitchTime = Time.time;
        _gateLightMode.MarkFired();
    }

    // ===========================
    // ReflectionProbe（可选）
    // ===========================
    void UpdateReflectionProbeBasedOnInput(OneHandStatus left, OneHandStatus right)
    {
        bool leftActive =
            left != null && (IsOpenPalm(left) || IsPinch(left) || IsFist(left) || EqualsIgnoreCase(left.gesture, "grab"));

        bool rightActive =
            right != null && (IsOpenPalm(right) || IsPinch(right) || IsFist(right));

        if (leftActive || rightActive)
        {
            if (Application.isPlaying && reflectionProbe != null)
                reflectionProbe.RenderProbe();
        }
    }

    // ===========================
    // ✅ 右手锁定纠错：稳定/上升沿/保护窗
    // ===========================
    void UpdateRightGestureStability(OneHandStatus right)
    {
        string g = (right != null && !string.IsNullOrEmpty(right.gesture)) ? right.gesture : "none";
        g = g.Trim();

        if (string.Equals(g, _rStableGesture, StringComparison.OrdinalIgnoreCase))
            _rStableCount++;
        else
        {
            _rStableGesture = g;
            _rStableCount = 1;
        }

        // 只要“稳定为非 pinch”，就重新武装 pinch edge
        if (_rStableCount >= gestureStableFrames && !string.Equals(_rStableGesture, "pinch", StringComparison.OrdinalIgnoreCase))
            _pinchArmed = true;
    }

    bool IsGestureStable(string target)
    {
        return _rStableCount >= gestureStableFrames &&
               string.Equals(_rStableGesture, target, StringComparison.OrdinalIgnoreCase);
    }

    bool IsFistStable()
    {
        return IsGestureStable("fist") || IsGestureStable("Fist");
    }

    bool CanEnterPreLockByPinch()
    {
        if (Time.time - _stateEnterTime < pinchIgnoreAfterStateChange) return false;
        if (Time.time - _lastPinchEdgeTime < lockCooldown) return false;

        bool pinchStable = IsGestureStable("pinch") || IsGestureStable("Pinch");
        if (!pinchStable) return false;

        if (!_pinchArmed) return false;

        _pinchArmed = false;
        _lastPinchEdgeTime = Time.time;
        return true;
    }

    bool ConsumePrelockConfirmPinch()
    {
        if (_prelockPinchCount > 0 && (Time.time - _prelockFirstPinchTime) > prelockDoublePinchTimeout)
        {
            _prelockPinchCount = 0;
            _prelockFirstPinchTime = -999f;
        }

        if (Time.time - _lastPinchEdgeTime < lockCooldown) return false;

        bool pinchStable = IsGestureStable("pinch") || IsGestureStable("Pinch");
        if (!pinchStable) return false;

        if (!_pinchArmed) return false;

        _pinchArmed = false;
        _lastPinchEdgeTime = Time.time;

        if (_prelockPinchCount == 0)
            _prelockFirstPinchTime = Time.time;

        _prelockPinchCount++;

        if (_prelockPinchCount >= Mathf.Max(1, prelockConfirmPinchNeeded))
        {
            ResetPrelockConfirm();
            return true;
        }

        return false;
    }

    // ===========================
    // ✅ 关键：Hue 作为通用滑条输入（Shape/Roughness/Light）
    // ===========================
    float GetHueSlider01()
    {
        if (handReceiver == null) return 0f;
        return Mathf.Clamp01(handReceiver.latestHue01);
    }

    bool GetHueSliderLocked()
    {
        if (handReceiver == null) return false;
        return handReceiver.latestHueLocked;
    }

    // ===========================
    // Helpers：action/gesture（保留）
    // ===========================
    string GetAction()
    {
        if (handReceiver == null) return "none";
        return string.IsNullOrEmpty(handReceiver.latestAction) ? "none" : handReceiver.latestAction;
    }

    bool IsActionJustHappened(string actionNow)
    {
        if (string.IsNullOrEmpty(actionNow)) actionNow = "none";
        if (actionNow == "none") return false;
        if (actionNow == prevAction) return false;
        return true;
    }

    bool IsLeftGrabGesture(OneHandStatus left)
    {
        if (left == null) return false;
        string g = left.gesture ?? "";
        return EqualsIgnoreCase(g, "grab") || EqualsIgnoreCase(g, "pinch") || EqualsIgnoreCase(g, "Pinch");
    }

    bool IsPinch(OneHandStatus hand)
    {
        if (hand == null) return false;
        return EqualsIgnoreCase(hand.gesture, "Pinch") || EqualsIgnoreCase(hand.gesture, "pinch");
    }

    bool IsFist(OneHandStatus hand)
    {
        if (hand == null) return false;
        return EqualsIgnoreCase(hand.gesture, "Fist") || EqualsIgnoreCase(hand.gesture, "fist");
    }

    bool IsOpenPalm(OneHandStatus hand)
    {
        if (hand == null) return false;
        return EqualsIgnoreCase(hand.gesture, "OpenPalm") || EqualsIgnoreCase(hand.gesture, "open_palm");
    }

    bool IsOther(OneHandStatus hand)
    {
        if (hand == null) return false;
        return EqualsIgnoreCase(hand.gesture, "Other") || EqualsIgnoreCase(hand.gesture, "other");
    }

    bool EqualsIgnoreCase(string a, string b)
    {
        return string.Equals(a ?? "", b ?? "", StringComparison.OrdinalIgnoreCase);
    }

    // 兼容保留：action 映射仍在（此版本跳转由“双Pinch”完成，但不删）
    bool IsConfirmForStep(string actionNow, InteractionState step)
    {
        if (string.IsNullOrEmpty(actionNow)) return false;
        actionNow = actionNow.Trim();

        if (step == InteractionState.BackgroundSelection)
        {
            if (EqualsIgnoreCase(actionNow, "confirm_bg")) return true;
            if (EqualsIgnoreCase(actionNow, "confirm_background")) return true;
        }
        else if (step == InteractionState.ShapeSelection)
        {
            if (EqualsIgnoreCase(actionNow, "confirm_shape")) return true;
        }
        else if (step == InteractionState.ColorSelection)
        {
            if (EqualsIgnoreCase(actionNow, "confirm_color")) return true;
        }
        else if (step == InteractionState.MaterialRoughness)
        {
            if (EqualsIgnoreCase(actionNow, "confirm_material")) return true;
        }
        else if (step == InteractionState.LightControl)
        {
            if (EqualsIgnoreCase(actionNow, "confirm_light")) return true;
        }

        if (EqualsIgnoreCase(actionNow, "confirm_step")) return true;
        if (EqualsIgnoreCase(actionNow, "confirm_progress")) return true;

        return false;
    }

    // =========================================================
    // ✅ MoveRepeatGate：更灵敏翻页 + 按住重复
    // =========================================================
    class MoveRepeatGate
    {
        public string stableMove = "Still";
        public int stableCount = 0;

        public string lastFiredMove = "Still";
        public float lastFireTime = -999f;
        public float enterTime = -999f;

        public void Reset()
        {
            stableMove = "Still";
            stableCount = 0;
            lastFiredMove = "Still";
            lastFireTime = -999f;
            enterTime = -999f;
        }

        public void UpdateMove(string move)
        {
            move = string.IsNullOrEmpty(move) ? "Still" : move;

            if (string.Equals(move, stableMove, StringComparison.OrdinalIgnoreCase))
            {
                stableCount++;
            }
            else
            {
                stableMove = move;
                stableCount = 1;
                enterTime = Time.time;
            }
        }

        public bool ShouldFire(int needStableFrames, float firstDelay, float repeatInterval)
        {
            if (stableCount < needStableFrames) return false;
            if (stableMove != "Left" && stableMove != "Right") return false;

            bool firstOk = (Time.time - enterTime) >= firstDelay && lastFiredMove != stableMove;
            bool repeatOk = lastFiredMove == stableMove && (Time.time - lastFireTime) >= repeatInterval;

            return firstOk || repeatOk;
        }

        public void MarkFired()
        {
            lastFiredMove = stableMove;
            lastFireTime = Time.time;
        }
    }

    // =========================================================
    // StepController 自动绑定
    // =========================================================
    void TryAutoBindStepController(bool force)
    {
        if (!force && stepController != null && stepController.gameObject != null)
        {
            if (stepController.gameObject.activeInHierarchy) return;
            if (!force) return;
        }

        StepController found = FindObjectOfType<StepController>(true);
        if (found != null)
        {
            stepController = found;
            stepController.SetStepByState(currentState);
            _prevStateForUI = currentState;

            Debug.Log($"[IM] Auto-bound StepController -> {found.name} (root={found.transform.root.name})");
        }
    }
}
