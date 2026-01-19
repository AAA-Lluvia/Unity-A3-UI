using UnityEngine;
using UnityEngine.UI;

namespace UIPlugin
{
    public class ShapeButtonItem : MonoBehaviour
    {
        public Button button;
        public Image image;

        public void SetColor(Color color)
        {
            image.color = color;
        }
    }
}
