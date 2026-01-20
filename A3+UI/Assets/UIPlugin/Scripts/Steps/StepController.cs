using UnityEngine;
using UnityEngine.UI;

namespace UIPlugin
{
    public class StepController : MonoBehaviour
    {
        public enum Step { Light=0, Shape=1, Color=2, Material=3, Orientation=4 }
        public Step currentStep = Step.Light;

        [Header("Step Panels")]
        public GameObject stepLightPanel;
        public GameObject stepShapePanel;
        public GameObject stepColorPanel;
        public GameObject stepMaterialPanel;
        public GameObject stepOrientationPanel;

        [Header("Top Tabs")]
        public Button lightTab, shapeTab, colorTab, materialTab, orientationTab;

        [Header("Tab Colors")]
        public Color normalColor = Color.gray;
        public Color activeColor = Color.white;

        [Header("Bottom Buttons")]
        public Button nextButton;

        void Start()
        {
            RefreshUI();
        }

        // ✅ 强类型：InteractionState -> Step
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
                    currentStep = Step.Light;        // ✅ 注意：这里是 Light，不是 Orientation
                    break;
                case InteractionState.Done:
                    currentStep = Step.Orientation;  // 你想 Done 停在最后一个也可以
                    break;
            }
            RefreshUI();
        }

        public void SetStep(int stepIndex)
        {
            currentStep = (Step)Mathf.Clamp(stepIndex, 0, 4);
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

        void RefreshUI()
        {
            // 1) 关所有
            stepLightPanel.SetActive(false);
            stepShapePanel.SetActive(false);
            stepColorPanel.SetActive(false);
            stepMaterialPanel.SetActive(false);
            stepOrientationPanel.SetActive(false);

            // 2) 开当前
            switch (currentStep)
            {
                case Step.Light: stepLightPanel.SetActive(true); break;
                case Step.Shape: stepShapePanel.SetActive(true); break;
                case Step.Color: stepColorPanel.SetActive(true); break;
                case Step.Material: stepMaterialPanel.SetActive(true); break;
                case Step.Orientation: stepOrientationPanel.SetActive(true); break;
            }

            // 3) 高亮
            SetTabColor(lightTab, currentStep == Step.Light);
            SetTabColor(shapeTab, currentStep == Step.Shape);
            SetTabColor(colorTab, currentStep == Step.Color);
            SetTabColor(materialTab, currentStep == Step.Material);
            SetTabColor(orientationTab, currentStep == Step.Orientation);

            // 4) Next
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
