using System;
using UnityEngine;
using UIPlugin; // ✅ 引入 StepController 命名空间

public enum InteractionState
{
    BackgroundSelection,   // ✅ NEW: 第 0 阶段：HDRI 背景选择
    ShapeSelection,
    ColorSelection,
    MaterialRoughness,
    LightControl,
    Done
}

public enum StepLockPhase
{
    Preview,    // 预览：允许调节
    PreLocked,  // 右手 Pinch 进入预锁定
    FinalLocked // action 确认后视为最终锁定（这里我们用 action 事件推进）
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
    public StepController stepController; // ✅ 新增 StepController

    [Header("当前交互状态")]
    public InteractionState currentState = InteractionState.BackgroundSelection; // ✅ 默认从背景选择开始

    [Header("翻页冷却（切模型/切材质/切曝光旋转）")]
    public float modelSwitchCooldown = 0.35f;
    public float materialSwitchCooldown = 0.35f;
    public float lightModeSwitchCooldown = 0.35f;

    [Header("✅ 背景选择冷却（切 HDRI）")]
    public float hdriSwitchCooldown = 0.35f; // ✅ NEW

    [Header("反射探针（可选）")]
    public ReflectionProbe reflectionProbe;

    // 右手 phase（锁定仅由右手负责）
    private StepLockPhase rightPhase = StepLockPhase.Preview;

    // 左手上一帧 move（做边沿检测）
    private string prevLeftMove = "Still";
    private float lastModelSwitchTime = -999f;
    private float lastMaterialSwitchTime = -999f;
    private float lastLightModeSwitchTime = -999f;

    // ✅ NEW：HDRI 切换节流
    private float lastHdriSwitchTime = -999f;

    // action 边沿检测
    private string prevAction = "none";

    // LightControl：曝光/旋转选择
    private LightControlMode lightMode = LightControlMode.Exposure;

    // ✅ NEW：用于“状态变化 -> UI 同步”
    private InteractionState _prevStateForUI = (InteractionState)(-1);

    // ✅ NEW：Start 时尝试自动绑定（Auto UI 场景下 Inspector 引用容易失效）
    void Start()
    {
        TryAutoBindStepController(force: false);
    }

    void Update()
    {
        if (handReceiver == null) return;

        // HSV-only：latestStatus 只需要 move/gesture（不再有 cie/rgb）
        OneHandStatus left = (handReceiver.latestStatus != null) ? handReceiver.latestStatus.Left : null;
        OneHandStatus right = (handReceiver.latestStatus != null) ? handReceiver.latestStatus.Right : null;

        // slider：Shape/Material/Light 的控制量（0~1）
        float sliderValue01 = GetSlider01();

        // slider.locked：兼容保留（如果你 receiver 提供 latestSlider）
        bool sliderLocked = handReceiver.latestControlSliderLocked;

        // action：confirm_x / confirm_step / cancel_x / none
        string actionNow = GetAction();
        bool actionJust = IsActionJustHappened(actionNow);

        // “抓住滑条”：必须左手 grab/pinch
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

        // 反射探针（可选）
        UpdateReflectionProbeBasedOnInput(left, right);

        // 更新 prev
        prevLeftMove = left != null ? left.move : "Still";
        prevAction = string.IsNullOrEmpty(actionNow) ? "none" : actionNow;
    }

    // ✅ NEW：放在 LateUpdate，保证 Auto UI 本帧生成完毕后再同步
    void LateUpdate()
    {
        // Auto UI 可能会在运行时重建：如果引用丢了/失效，尝试重新绑定
        TryAutoBindStepController(force: false);

        // 只要状态变化，就强制同步 UI（避免漏调用/引用切换后不同步）
        if (stepController != null && _prevStateForUI != currentState)
        {
            stepController.SetStepByState(currentState);
            _prevStateForUI = currentState;
            Debug.Log($"[IM] UI synced -> {currentState}");
        }
    }

    // ✅ NEW：自动绑定 StepController（兼容 UI_Root(Auto)）
    void TryAutoBindStepController(bool force)
    {
        // 如果当前引用存在且可用，就不动
        if (!force && stepController != null && stepController.gameObject != null)
        {
            // 若引用对象处于激活层级，通常可用
            if (stepController.gameObject.activeInHierarchy) return;
            // 即使不在层级激活，也可能是对的；这里不强制替换，除非 force
            if (!force) return;
        }

        // 找到场景中任意 StepController（包含 inactive）
        StepController found = FindObjectOfType<StepController>(true);
        if (found != null)
        {
            stepController = found;
            // 立刻同步一次，避免等待下一次状态变化
            stepController.SetStepByState(currentState);
            _prevStateForUI = currentState;

            Debug.Log($"[IM] Auto-bound StepController -> {found.name} (root={found.transform.root.name})");
        }
    }

    // =========================================================
    // 0) BackgroundSelection：HDRI 背景选择（第一阶段）
    // =========================================================
    void HandleBackgroundSelection(
        OneHandStatus left,
        OneHandStatus right,
        string actionNow,
        bool actionJust)
    {
        if (lightController == null) return;

        // --- 右手锁定流程（与其他阶段一致） ---
        if (right != null)
        {
            if (rightPhase == StepLockPhase.PreLocked && IsFist(right))
            {
                lightController.ResetHDRIToInitial(forceRefresh: true);
                rightPhase = StepLockPhase.Preview;
                Debug.Log("【BG】右手 Fist：取消预锁定 + 恢复初始 HDRI");
                return;
            }

            if (rightPhase == StepLockPhase.Preview && IsPinch(right))
            {
                rightPhase = StepLockPhase.PreLocked;
                Debug.Log("【BG】右手 Pinch：进入预锁定");
                return;
            }

            if (rightPhase == StepLockPhase.PreLocked && actionJust && IsConfirmForStep(actionNow, InteractionState.BackgroundSelection))
            {
                rightPhase = StepLockPhase.Preview;
                currentState = InteractionState.ShapeSelection;
                Debug.Log($"【BG】收到 action={actionNow}：进入 ShapeSelection");

                if (stepController != null) stepController.SetStepByState(currentState);
                return;
            }
        }

        // --- 仅 Preview 才允许操作（与现有风格一致） ---
        if (rightPhase != StepLockPhase.Preview) return;

        // 左手翻页切 HDRI（OpenPalm/Other 才允许）
        if (left != null && (IsOpenPalm(left) || IsOther(left)))
        {
            TrySwitchHDRIByLeftRight(left);
        }
    }

    void TrySwitchHDRIByLeftRight(OneHandStatus left)
    {
        if (left == null || lightController == null) return;

        if (left.move != "Left" && left.move != "Right") return;
        if (prevLeftMove == left.move) return;
        if (Time.time - lastHdriSwitchTime < hdriSwitchCooldown) return;

        if (left.move == "Right") lightController.NextHDRI(forceRefresh: true);
        else lightController.PreviousHDRI(forceRefresh: true);

        lastHdriSwitchTime = Time.time;
        Debug.Log($"【BG】HDRI 切换：{(left.move == "Right" ? "Next" : "Prev")}  index={lightController.GetCurrentHDRIIndex()}");
    }

    // =========================================================
    // ① ShapeSelection：模型选择 + 形状调整
    // =========================================================
    void HandleShapeSelection(
        OneHandStatus left,
        OneHandStatus right,
        float slider01,
        bool leftGrab,
        bool sliderLocked,
        string actionNow,
        bool actionJust)
    {
        if (right != null)
        {
            if (rightPhase == StepLockPhase.PreLocked && IsFist(right))
            {
                modelManager?.ResetShape();
                rightPhase = StepLockPhase.Preview;
                Debug.Log("【Shape】右手 Fist：取消预锁定 + 重置形状");
                return;
            }

            if (rightPhase == StepLockPhase.Preview && IsPinch(right))
            {
                rightPhase = StepLockPhase.PreLocked;
                Debug.Log("【Shape】右手 Pinch：进入预锁定");
                return;
            }

            if (rightPhase == StepLockPhase.PreLocked && actionJust && IsConfirmForStep(actionNow, InteractionState.ShapeSelection))
            {
                rightPhase = StepLockPhase.Preview;
                currentState = InteractionState.ColorSelection;
                Debug.Log($"【Shape】收到 action={actionNow}：进入 ColorSelection");

                if (stepController != null) stepController.SetStepByState(currentState);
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

        if (left.move != "Left" && left.move != "Right") return;
        if (prevLeftMove == left.move) return;
        if (Time.time - lastModelSwitchTime < modelSwitchCooldown) return;

        if (left.move == "Right") modelManager.NextModel();
        else modelManager.PreviousModel();

        materialController?.OnModelSwitched();
        colorController?.OnModelSwitched();

        lastModelSwitchTime = Time.time;
    }

    // =========================================================
    // ② ColorSelection：HSV 颜色选择（最低闭环版本）
    // =========================================================
    void HandleColorSelection(OneHandStatus right, string actionNow, bool actionJust)
    {
        if (right != null)
        {
            if (rightPhase == StepLockPhase.PreLocked && IsFist(right))
            {
                colorController?.ResetColor();
                rightPhase = StepLockPhase.Preview;
                Debug.Log("【Color】右手 Fist：取消预锁定 + 重置颜色");
                return;
            }

            if (rightPhase == StepLockPhase.Preview && IsPinch(right))
            {
                rightPhase = StepLockPhase.PreLocked;
                Debug.Log("【Color】右手 Pinch：进入预锁定");
                return;
            }

            if (rightPhase == StepLockPhase.PreLocked && actionJust && IsConfirmForStep(actionNow, InteractionState.ColorSelection))
            {
                rightPhase = StepLockPhase.Preview;
                currentState = InteractionState.MaterialRoughness;
                Debug.Log($"【Color】收到 action={actionNow}：进入 MaterialRoughness");

                if (stepController != null) stepController.SetStepByState(currentState);
                return;
            }
        }

        // ✅ 最低闭环：Preview 时“无条件喂入 HSV”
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
    void HandleMaterial(
        OneHandStatus left,
        OneHandStatus right,
        float slider01,
        bool leftGrab,
        bool sliderLocked,
        string actionNow,
        bool actionJust)
    {
        if (materialController == null) return;

        if (right != null)
        {
            if (rightPhase == StepLockPhase.PreLocked && IsFist(right))
            {
                rightPhase = StepLockPhase.Preview;
                Debug.Log("【Material】右手 Fist：取消预锁定（保留当前材质/粗糙度）");
                return;
            }

            if (rightPhase == StepLockPhase.Preview && IsPinch(right))
            {
                rightPhase = StepLockPhase.PreLocked;
                Debug.Log("【Material】右手 Pinch：进入预锁定");
                return;
            }

            if (rightPhase == StepLockPhase.PreLocked && actionJust && IsConfirmForStep(actionNow, InteractionState.MaterialRoughness))
            {
                rightPhase = StepLockPhase.Preview;
                currentState = InteractionState.LightControl;
                Debug.Log($"【Material】收到 action={actionNow}：进入 LightControl");

                if (stepController != null) stepController.SetStepByState(currentState);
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

        if (left.move != "Left" && left.move != "Right") return;
        if (left.move == prevLeftMove) return;
        if (Time.time - lastMaterialSwitchTime < materialSwitchCooldown) return;

        if (left.move == "Right") materialController.NextMaterial();
        else materialController.PreviousMaterial();

        lastMaterialSwitchTime = Time.time;
    }

    // =========================================================
    // ④ LightControl：HDRI 环境光（曝光/旋转）
    // =========================================================
    void HandleLight(
        OneHandStatus left,
        OneHandStatus right,
        float slider01,
        bool leftGrab,
        bool sliderLocked,
        string actionNow,
        bool actionJust)
    {
        if (lightController == null) return;

        if (right != null)
        {
            if (rightPhase == StepLockPhase.PreLocked && IsFist(right))
            {
                rightPhase = StepLockPhase.Preview;
                Debug.Log("【Light】右手 Fist：取消预锁定（保留曝光/旋转数值）");
                return;
            }

            if (rightPhase == StepLockPhase.Preview && IsPinch(right))
            {
                rightPhase = StepLockPhase.PreLocked;
                Debug.Log("【Light】右手 Pinch：进入预锁定");
                return;
            }

            if (rightPhase == StepLockPhase.PreLocked && actionJust && IsConfirmForStep(actionNow, InteractionState.LightControl))
            {
                rightPhase = StepLockPhase.Preview;
                currentState = InteractionState.Done;
                Debug.Log($"【Light】收到 action={actionNow}：Done ✅");

                if (stepController != null) stepController.SetStepByState(currentState);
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

        if (left.move != "Left" && left.move != "Right") return;
        if (left.move == prevLeftMove) return;
        if (Time.time - lastLightModeSwitchTime < lightModeSwitchCooldown) return;

        lightMode = (lightMode == LightControlMode.Exposure) ? LightControlMode.Rotation : LightControlMode.Exposure;
        lastLightModeSwitchTime = Time.time;

        Debug.Log($"【Light】模式切换：{lightMode}");
    }

    // ===========================
    // 反射探针更新（可选）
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
    // Helpers：slider/action/gesture
    // ===========================
    float GetSlider01()
    {
        if (handReceiver == null) return 0f;
        return Mathf.Clamp01(handReceiver.latestControlSlider01);
    }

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

    // ===========================
    // action 映射：每个阶段用自己的 confirm 事件
    // ✅ 新增 BackgroundSelection 的映射
    // ===========================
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
}
