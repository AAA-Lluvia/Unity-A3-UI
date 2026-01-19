using UnityEngine;
using UnityEngine.UI;

namespace UIPlugin
{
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

        public Step currentStep = Step.Light;

        [Header("Step Panels")]
        public GameObject stepLightPanel;
        public GameObject stepShapePanel;
        public GameObject stepColorPanel;
        public GameObject stepMaterialPanel;
        public GameObject stepOrientationPanel;

        [Header("Top Tabs")]
        public Button lightTab;
        public Button shapeTab;
        public Button colorTab;
        public Button materialTab;
        public Button orientationTab;

        [Header("Tab Colors")]
        public Color normalColor = Color.gray;
        public Color activeColor = Color.white;

        [Header("Bottom Buttons")]
        // public Button lastButton;
        public Button nextButton;

        void Start()
        {
            RefreshUI();
        }

        // ===== 对外统一入口 =====
        public void SetStep(int stepIndex)
        {
            currentStep = (Step)stepIndex;
            RefreshUI();
        }

        // ===== 新增接口：根据 InteractionManager 的状态设置 Step =====
        public void SetStepByGesture(object interactionState)
        {
            if (interactionState == null) return;

            // 将 InteractionState 映射到 StepController.Step
            string stateName = interactionState.ToString();

            switch (stateName)
            {
                case "BackgroundSelection":
                    currentStep = Step.Light;
                    break;
                case "ShapeSelection":
                    currentStep = Step.Shape;
                    break;
                case "ColorSelection":
                    currentStep = Step.Color;
                    break;
                case "MaterialRoughness":
                    currentStep = Step.Material;
                    break;
                case "LightControl":
                    currentStep = Step.Orientation;
                    break;
                case "Done":
                    currentStep = Step.Orientation; // 最后阶段仍显示最后一个 Panel
                    break;
                default:
                    return;
            }

            RefreshUI();
        }

        public void NextStep()
        {
            if ((int)currentStep < 4)
            {
                currentStep++;
                RefreshUI();
            }
        }

        // ===== 核心刷新 =====
        void RefreshUI()
        {
            Debug.Log("RefreshUI: " + currentStep);

            // 1. 关闭所有 Panel
            stepLightPanel.SetActive(false);
            stepShapePanel.SetActive(false);
            stepColorPanel.SetActive(false);
            stepMaterialPanel.SetActive(false);
            stepOrientationPanel.SetActive(false);

            // 2. 打开当前 Panel
            switch (currentStep)
            {
                case Step.Light:
                    stepLightPanel.SetActive(true);
                    break;

                case Step.Shape:
                    stepShapePanel.SetActive(true);
                    break;

                case Step.Color:
                    stepColorPanel.SetActive(true);
                    break;

                case Step.Material:
                    stepMaterialPanel.SetActive(true);
                    break;

                case Step.Orientation:
                    stepOrientationPanel.SetActive(true);
                    break;
            }

            // 3. Tab 高亮
            SetTabColor(lightTab, currentStep == Step.Light);
            SetTabColor(shapeTab, currentStep == Step.Shape);
            SetTabColor(colorTab, currentStep == Step.Color);
            SetTabColor(materialTab, currentStep == Step.Material);
            SetTabColor(orientationTab, currentStep == Step.Orientation);

            // 4. Last / Next 显示控制
            // lastButton.gameObject.SetActive(currentStep != Step.Light);
            nextButton.gameObject.SetActive(currentStep != Step.Orientation);
        }

        void SetTabColor(Button btn, bool active)
        {
            var colors = btn.colors;
            colors.normalColor = active ? activeColor : normalColor;
            btn.colors = colors;
        }
    }
}
