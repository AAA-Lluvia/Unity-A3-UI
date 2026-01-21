using UnityEngine;
using UnityEngine.UI;

namespace UIPlugin
{
    /// <summary>
    /// HSV UI 显示器（只读）
    /// - 不写模型
    /// - 不碰 Renderer / Material
    /// - 只显示 ColorController 里的 HSV
    /// </summary>
    public class HSVColorView : MonoBehaviour
    {
        [Header("HSV Source")]
        public ColorController colorController;

        [Header("UI")]
        public RawImage hueBar;
        public RawImage svSquare;
        public RectTransform hueCursor;
        public RectTransform svCursor;

        void LateUpdate()
        {
            if (colorController == null) return;

            UpdateCursors();
        }

        void UpdateCursors()
        {
            // Hue Cursor
            if (hueBar != null && hueCursor != null)
            {
                RectTransform rt = hueBar.rectTransform;
                float w = rt.rect.width;
                float x = Mathf.Lerp(-w * 0.5f, w * 0.5f, colorController.hue01);
                hueCursor.anchoredPosition = new Vector2(x, 0f);
            }

            // SV Cursor
            if (svSquare != null && svCursor != null)
            {
                RectTransform rt = svSquare.rectTransform;
                Vector2 size = rt.rect.size;

                float x = Mathf.Lerp(-size.x * 0.5f, size.x * 0.5f, colorController.sat01);
                float y = Mathf.Lerp(-size.y * 0.5f, size.y * 0.5f, colorController.val01);

                svCursor.anchoredPosition = new Vector2(x, y);
            }
        }
    }
}
