using UnityEngine;
using UnityEngine.UI;

namespace MoleHunt.Prototype
{
    /// <summary>A short, non-interactive world-space label above the touched object.</summary>
    public sealed class ObjectFeedbackLabel : MonoBehaviour
    {
        Camera viewer;
        Text label;
        double until;

        public static ObjectFeedbackLabel Create(Transform owner, float height, Camera camera)
        {
            var go = new GameObject("Object feedback", typeof(RectTransform), typeof(Canvas));
            go.transform.SetParent(owner, false);
            go.transform.localPosition = Vector3.up * (height + .10f);
            go.transform.localScale = Vector3.one * .0012f;
            var rect = go.GetComponent<RectTransform>(); rect.sizeDelta = new Vector2(400, 76);
            var canvas = go.GetComponent<Canvas>(); canvas.renderMode = RenderMode.WorldSpace; canvas.worldCamera = camera;
            var background = go.AddComponent<Image>(); background.color = new Color(.10f,.14f,.12f,.92f); background.raycastTarget = false;
            var textObject = new GameObject("Message", typeof(RectTransform), typeof(Text));
            textObject.transform.SetParent(go.transform, false);
            var textRect = textObject.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero; textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(12, 4); textRect.offsetMax = new Vector2(-12, -4);
            var text = textObject.GetComponent<Text>(); text.font = Resources.Load<Font>("Fonts/NotoSansCJKkr-Regular");
            text.fontSize = 30; text.alignment = TextAnchor.MiddleCenter; text.color = Color.white;
            text.supportRichText = false; text.raycastTarget = false;
            var result = go.AddComponent<ObjectFeedbackLabel>(); result.viewer = camera; result.label = text;
            go.SetActive(false); return result;
        }
        public void Show(string message)
        {
            label.text = message;
            GetComponent<RectTransform>().sizeDelta = new Vector2(Mathf.Clamp(label.preferredWidth + 24, 220, 400), 76);
            until = Time.realtimeSinceStartupAsDouble + 2.5; gameObject.SetActive(true); FaceCamera();
        }
        void FaceCamera()
        {
            if (!viewer) viewer = Camera.main;
            if (viewer) transform.rotation = viewer.transform.rotation;
        }
        void LateUpdate()
        {
            if (Time.realtimeSinceStartupAsDouble >= until) { gameObject.SetActive(false); return; }
            FaceCamera();
        }
    }
}
