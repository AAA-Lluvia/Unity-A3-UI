using UnityEngine;
using UnityEngine.UI;

namespace UIPlugin
{
    /// <summary>
    /// ✅ Unified StepController (方案A最终版)
    /// - 取代 StepPanelSwitcher + 老 StepController
    /// - 唯一真理源：负责所有 Step Panel 的显隐 + progressArea 显隐
    /// - 兼容 InteractionManager.SetStepByState(InteractionState)
    /// - 提供 Tab / Next / Last 按钮的公共函数
    /// </summary>
    public class StepController : MonoBehaviour
    {
        public enum Step { Light = 0, Shape = 1, Color = 2, Material = 3, Orientation = 4 }

        [Header("Step State")]
        public Step currentStep = Step.Light;

        [Header("Step Panels (MUST)")]
        public GameObject stepLightPanel;
        public GameObject stepShapePanel;
        public GameObject stepColorPanel;
        public GameObject stepMaterialPanel;
        public GameObject stepOrientationPanel;

        [Header("Global Areas (Optional)")]
        public GameObject progressArea;     // 来自旧 StepPanelSwitcher

        [Header("Top Tabs (Optional)")]
        public Button lightTab, shapeTab, colorTab, materialTab, orientationTab;

        [Header("Tab Colors")]
        public Color normalColor = Color.gray;
        public Color activeColor = Color.white;

        [Header("Bottom Buttons (Optional)")]
        public Button nextButton;
        public Button lastButton;

        [Header("Auto Bind (Optional)")]
        [Tooltip("若 UI 是运行时生成/Prefab替换导致引用丢失，可开启自动查找。")]
        public bool autoFindPanels = false;

        [Tooltip("Auto Find 时：用名字包含关键字匹配面板（例如 Step_Light_Panel）。")]
        public string lightPanelNameHint = "Step_Light";
        public string shapePanelNameHint = "Step_Shape";
        public string colorPanelNameHint = "Step_Color";
        public string materialPanelNameHint = "Step_Material";
        public string orientationPanelNameHint = "Step_Orientation";
        public string progressAreaNameHint = "ProgressArea";

        void Start()
        {
            if (autoFindPanels) AutoFindRefs();
            RefreshUI(forceLog: true);
        }

        void OnEnable()
        {
            // UI 如果被重新激活，确保状态正确
            if (autoFindPanels) AutoFindRefs();
            RefreshUI(forceLog: false);
        }

        // =========================
        // InteractionManager 调用
        // =========================
        public void SetStepByState(InteractionState state)
        {
            switch (state)
            {
                case InteractionState.BackgroundSelection:
                    currentStep = Step.Light;
                    break;
                case InteractionState.ShapeSelection:
                    currentStep = Step.Shape;
                    break;
                case InteractionState.ColorSelection:
                    currentStep = Step.Color;
                    break;
                case InteractionState.MaterialRoughness:
                    currentStep = Step.Material;
                    break;
                case InteractionState.LightControl:
                    // 你当前把 LightControl 也映射到 Light tab
                    currentStep = Step.Light;
                    break;
                case InteractionState.Done:
                    currentStep = Step.Orientation;
                    break;
                default:
                    currentStep = Step.Light;
                    break;
            }

            RefreshUI(forceLog: false);
        }

        // =========================
        // 给 Tab / Button 绑定用
        // =========================
        public void ShowLight() => SetStep((int)Step.Light);
        public void ShowShape() => SetStep((int)Step.Shape);
        public void ShowColor() => SetStep((int)Step.Color);
        public void ShowMaterial() => SetStep((int)Step.Material);
        public void ShowOrientation() => SetStep((int)Step.Orientation);

        public void SetStep(int stepIndex)
        {
            currentStep = (Step)Mathf.Clamp(stepIndex, 0, 4);
            RefreshUI(forceLog: false);
        }

        public void NextStep()
        {
            int next = (int)currentStep + 1;
            if (next <= (int)Step.Orientation)
            {
                currentStep = (Step)next;
                RefreshUI(forceLog: false);
            }
        }

        public void LastStep()
        {
            int last = (int)currentStep - 1;
            if (last >= 0)
            {
                currentStep = (Step)last;
                RefreshUI(forceLog: false);
            }
        }

        // =========================
        // 核心：刷新显隐 + Tab 高亮
        // =========================
        public void RefreshUI(bool forceLog)
        {
            if (!EnsurePanelRefs(forceLog))
                return;

            // 1) Hide All
            stepLightPanel.SetActive(false);
            stepShapePanel.SetActive(false);
            stepColorPanel.SetActive(false);
            stepMaterialPanel.SetActive(false);
            stepOrientationPanel.SetActive(false);

            // 2) Show Current
            switch (currentStep)
            {
                case Step.Light: stepLightPanel.SetActive(true); break;
                case Step.Shape: stepShapePanel.SetActive(true); break;
                case Step.Color: stepColorPanel.SetActive(true); break;
                case Step.Material: stepMaterialPanel.SetActive(true); break;
                case Step.Orientation: stepOrientationPanel.SetActive(true); break;
            }

            // 3) progressArea 逻辑（完全覆盖旧 StepPanelSwitcher）
            if (progressArea != null)
            {
                bool showProgress = (currentStep == Step.Color || currentStep == Step.Material || currentStep == Step.Orientation);
                progressArea.SetActive(showProgress);
            }

            // 4) Tab 高亮（可选）
            SetTabColor(lightTab, currentStep == Step.Light);
            SetTabColor(shapeTab, currentStep == Step.Shape);
            SetTabColor(colorTab, currentStep == Step.Color);
            SetTabColor(materialTab, currentStep == Step.Material);
            SetTabColor(orientationTab, currentStep == Step.Orientation);

            // 5) Next/Last 按钮显示（可选）
            if (nextButton != null)
                nextButton.gameObject.SetActive(currentStep != Step.Orientation);

            if (lastButton != null)
                lastButton.gameObject.SetActive(currentStep != Step.Light);
        }

        void SetTabColor(Button btn, bool active)
        {
            if (btn == null) return;
            var colors = btn.colors;
            colors.normalColor = active ? activeColor : normalColor;
            btn.colors = colors;
        }

        // =========================
        // 引用检查 / 自动查找
        // =========================
        bool EnsurePanelRefs(bool log)
        {
            if (autoFindPanels) AutoFindRefs();

            bool ok =
                stepLightPanel != null &&
                stepShapePanel != null &&
                stepColorPanel != null &&
                stepMaterialPanel != null &&
                stepOrientationPanel != null;

            if (!ok && log)
            {
                Debug.LogWarning(
                    "[StepController] Missing panel refs. " +
                    $"Light={(stepLightPanel != null)} " +
                    $"Shape={(stepShapePanel != null)} " +
                    $"Color={(stepColorPanel != null)} " +
                    $"Material={(stepMaterialPanel != null)} " +
                    $"Orientation={(stepOrientationPanel != null)}"
                );
            }
            return ok;
        }

        void AutoFindRefs()
        {
            // 只在缺失时才找，避免你手动绑定的被覆盖
            if (stepLightPanel == null) stepLightPanel = FindByNameHint(lightPanelNameHint);
            if (stepShapePanel == null) stepShapePanel = FindByNameHint(shapePanelNameHint);
            if (stepColorPanel == null) stepColorPanel = FindByNameHint(colorPanelNameHint);
            if (stepMaterialPanel == null) stepMaterialPanel = FindByNameHint(materialPanelNameHint);
            if (stepOrientationPanel == null) stepOrientationPanel = FindByNameHint(orientationPanelNameHint);
            if (progressArea == null && !string.IsNullOrEmpty(progressAreaNameHint))
                progressArea = FindByNameHint(progressAreaNameHint);
        }

        GameObject FindByNameHint(string hint)
        {
            if (string.IsNullOrEmpty(hint)) return null;

            Transform[] all = GameObject.FindObjectsOfType<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                var t = all[i];
                if (t == null) continue;
                if (t.name != null && t.name.Contains(hint))
                    return t.gameObject;
            }
            return null;
        }
    }
}
