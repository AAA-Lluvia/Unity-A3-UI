using UnityEngine;
namespace UIPlugin
{
    public class StepPanelSwitcher : MonoBehaviour
    {
        public enum Step
        {
            Light,
            Shape,
            Color,
            Material,
            Orientation
        }

        [Header("Panels")]
        public GameObject lightPanel;
        public GameObject shapePanel;
        public GameObject colorPanel;
        public GameObject materialPanel;
        public GameObject orientationPanel;

        [Header("Global Areas")]
        public GameObject progressArea;

        [Header("Step State")]
        public Step currentStep = Step.Light;

        void Start()
        {
            SwitchToStep(currentStep);
        }

        void HideAll()
        {
            lightPanel.SetActive(false);
            shapePanel.SetActive(false);
            colorPanel.SetActive(false);
            materialPanel.SetActive(false);
            orientationPanel.SetActive(false);
        }

        // 🔹 核心切换函数（所有按钮最终都走这里）
        public void SwitchToStep(Step step)
        {
            currentStep = step;
            HideAll();

            switch (step)
            {
                case Step.Light:
                    lightPanel.SetActive(true);
                    progressArea.SetActive(false);
                    break;

                case Step.Shape:
                    shapePanel.SetActive(true);
                    progressArea.SetActive(false);
                    break;

                case Step.Color:
                    colorPanel.SetActive(true);
                    progressArea.SetActive(true);
                    break;

                case Step.Material:
                    materialPanel.SetActive(true);
                    progressArea.SetActive(true);
                    break;

                case Step.Orientation:
                    orientationPanel.SetActive(true);
                    progressArea.SetActive(true);
                    break;
            }
        }

        // ====== 给 Tab 用 ======
        public void ShowLight() => SwitchToStep(Step.Light);
        public void ShowShape() => SwitchToStep(Step.Shape);
        public void ShowColor() => SwitchToStep(Step.Color);
        public void ShowMaterial() => SwitchToStep(Step.Material);
        public void ShowOrientation() => SwitchToStep(Step.Orientation);

        // ====== 给 Last / Next 用 ======
        public void NextStep()
        {
            int next = (int)currentStep + 1;
            if (next <= (int)Step.Orientation)
            {
                SwitchToStep((Step)next);
            }
        }

        public void LastStep()
        {
            int last = (int)currentStep - 1;
            if (last >= 0)
            {
                SwitchToStep((Step)last);
            }
        }
    }
}