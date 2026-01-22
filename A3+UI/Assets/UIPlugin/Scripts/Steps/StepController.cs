using UnityEngine;
using UnityEngine.UI;

namespace UIPlugin
{
    /// <summary>
    /// ✅ Unified StepController (最终稳定版)
    /// - 唯一 UI 步骤控制源
    /// - 控制所有 Step Panel 的显隐
    /// - 与 InteractionManager.SetStepByState 完全对齐
    /// </summary>
    public class StepController : MonoBehaviour
    {
        public enum Step
        {
            Light = 0,
            Shape = 1,
            Color = 2,
            Material = 3,
            Orientation = 4
        }

        // =========================
        // Step State
        // =========================
        [Header("Step State")]
        public Step currentStep = Step.Light;

        // =========================
        // Step Panels（必须绑定）
        // =========================
        [Header("Step Panels (MUST)")]
        public GameObject stepLightPanel;
        public GameObject stepShapePanel;
        public GameObject stepColorPanel;
        public GameObject stepMaterialPanel;
        public GameObject stepOrientationPanel;

        // =========================
        // Global Areas（可选）
        // =========================
        [Header("Global Areas (Optional)")]
        public GameObject progressArea;

        // =========================
        // Top Tabs（可选）
        // =========================
        [Header("Top Tabs (Optional)")]
        public Button lightTab;
        public Button shapeTab;
        public Button colorTab;
        public Button materialTab;
        public Button orientationTab;

        // =========================
        // Tab Colors
        // =========================
        [Header("Tab Colors")]
        public Color normalColor = Color.gray;
        public Color activeColor = Color.white;

        // =========================
        // Bottom Buttons（可选）
        // =========================
        [Header("Bottom Buttons (Optional)")]
        public Button nextButton;
        public Button lastButton;

        void Start()
        {
            RefreshUI(forceLog: true);
        }

        void OnEnable()
        {
            // UI 被重新激活时，确保状态正确
            RefreshUI(forceLog: false);
        }

        // =========================================================
        // InteractionManager → UI 的唯一入口
        // =========================================================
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

                // ✅ 关键修改点：LightControl 映射到 Orientation
                case InteractionState.LightControl:
                    currentStep = Step.Orientation;
                    break;

                // Done 仍然停在 Orientation
                case InteractionState.Done:
                    currentStep = Step.Orientation;
                    break;

                default:
                    currentStep = Step.Light;
                    break;
            }

            RefreshUI(forceLog: false);
        }

        // =========================================================
        // 给 Tab / Button 绑定用
        // =========================================================
        public void ShowLight()        => SetStep((int)Step.Light);
        public void ShowShape()        => SetStep((int)Step.Shape);
        public void ShowColor()        => SetStep((int)Step.Color);
        public void ShowMaterial()     => SetStep((int)Step.Material);
        public void ShowOrientation()  => SetStep((int)Step.Orientation);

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

        // =========================================================
        // 核心：刷新 UI 显隐 + Tab 高亮
        // =========================================================
        public void RefreshUI(bool forceLog)
        {
            if (!EnsurePanelRefs(forceLog))
                return;

            // 1️⃣ 关闭所有面板
            stepLightPanel.SetActive(false);
            stepShapePanel.SetActive(false);
            stepColorPanel.SetActive(false);
            stepMaterialPanel.SetActive(false);
            stepOrientationPanel.SetActive(false);

            // 2️⃣ 打开当前面板
            switch (currentStep)
            {
                case Step.Light:        stepLightPanel.SetActive(true); break;
                case Step.Shape:        stepShapePanel.SetActive(true); break;
                case Step.Color:        stepColorPanel.SetActive(true); break;
                case Step.Material:     stepMaterialPanel.SetActive(true); break;
                case Step.Orientation:  stepOrientationPanel.SetActive(true); break;
            }

            // 3️⃣ progressArea 显隐逻辑
            if (progressArea != null)
            {
                bool showProgress =
                    currentStep == Step.Color ||
                    currentStep == Step.Material ||
                    currentStep == Step.Orientation;

                progressArea.SetActive(showProgress);
            }

            // 4️⃣ Tab 高亮
            SetTabColor(lightTab,        currentStep == Step.Light);
            SetTabColor(shapeTab,        currentStep == Step.Shape);
            SetTabColor(colorTab,        currentStep == Step.Color);
            SetTabColor(materialTab,     currentStep == Step.Material);
            SetTabColor(orientationTab,  currentStep == Step.Orientation);

            // 5️⃣ Next / Last 按钮
            if (nextButton != null)
                nextButton.gameObject.SetActive(currentStep != Step.Orientation);

            if (lastButton != null)
                lastButton.gameObject.SetActive(currentStep != Step.Light);
        }

        // =========================================================
        // Helpers
        // =========================================================
        void SetTabColor(Button btn, bool active)
        {
            if (btn == null) return;
            var colors = btn.colors;
            colors.normalColor = active ? activeColor : normalColor;
            btn.colors = colors;
        }

        bool EnsurePanelRefs(bool log)
        {
            bool ok =
                stepLightPanel != null &&
                stepShapePanel != null &&
                stepColorPanel != null &&
                stepMaterialPanel != null &&
                stepOrientationPanel != null;

            if (!ok && log)
            {
                Debug.LogWarning(
                    "[StepController] Missing panel references. " +
                    $"Light={stepLightPanel != null}, " +
                    $"Shape={stepShapePanel != null}, " +
                    $"Color={stepColorPanel != null}, " +
                    $"Material={stepMaterialPanel != null}, " +
                    $"Orientation={stepOrientationPanel != null}"
                );
            }

            return ok;
        }
    }
}
