using UnityEngine;
using System.Collections.Generic;

namespace UIPlugin
{
    public class ShapeButtonHighlight : MonoBehaviour
    {
        public List<ShapeButtonItem> buttons;

        public Color normalColor = new Color(0.85f, 0.85f, 0.85f);
        public Color selectedColor = new Color(0.3f, 0.6f, 1f);

        void Start()
        {
            Select(0); // 默认第一个
        }

        public void Select(int index)
        {
            for (int i = 0; i < buttons.Count; i++)
            {
                buttons[i].SetColor(i == index ? selectedColor : normalColor);
            }
        }
    }
}
