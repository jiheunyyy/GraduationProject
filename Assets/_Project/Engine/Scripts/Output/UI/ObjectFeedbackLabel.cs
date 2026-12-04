using UnityEngine;
using UnityEngine.UI;

namespace ArHunt
{
    /// <summary>
    /// A short, non-interactive world-space label above the touched object. A second line of the message (how many
    /// uses are left) is written smaller under the first. Under a product skin it takes the product's typeface and
    /// colours (a light plate with a dark rim and dark text) instead of the built-in dark plate.
    /// </summary>
    public sealed class ObjectFeedbackLabel : MonoBehaviour
    {
        // The plate behind the words when no product skin gives its own ink.
        static readonly Color PlainPlate = new Color(.10f, .14f, .12f, .92f);

        Camera viewer;
        Text label;
        double until;

        public static ObjectFeedbackLabel Create(Transform owner, float height, Camera camera)
        {
            var go = new GameObject("Object feedback", typeof(RectTransform), typeof(Canvas));
            go.transform.SetParent(owner, false);
            go.transform.localPosition = Vector3.up * (height + .10f);
            go.transform.localScale = Vector3.one * .0012f;
            var rect = go.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(400, 76);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = camera;
            bool skinned = CozyGui.Skin != null;
            var background = go.AddComponent<Image>();
            background.color = skinned ? CozyGui.Ink : PlainPlate;
            background.raycastTarget = false;
            if (skinned)
            {
                // The rim is the plate itself; the face sits inside it.
                var faceObject = new GameObject("Face", typeof(RectTransform), typeof(Image));
                faceObject.transform.SetParent(go.transform, false);
                var faceRect = faceObject.GetComponent<RectTransform>();
                faceRect.anchorMin = Vector2.zero;
                faceRect.anchorMax = Vector2.one;
                faceRect.offsetMin = new Vector2(5, 5);
                faceRect.offsetMax = new Vector2(-5, -5);
                var face = faceObject.GetComponent<Image>();
                face.color = CozyGui.Cream;
                face.raycastTarget = false;
            }
            var textObject = new GameObject("Message", typeof(RectTransform), typeof(Text));
            textObject.transform.SetParent(go.transform, false);
            var textRect = textObject.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(12, 4);
            textRect.offsetMax = new Vector2(-12, -4);
            var text = textObject.GetComponent<Text>();
            text.font = skinned && CozyGui.Typeface ? CozyGui.Typeface : Resources.Load<Font>(EngineResources.BodyFont);
            text.fontSize = 30;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = skinned ? CozyGui.Ink : Color.white;
            // Rich text only for the smaller second line; the messages are the game's own.
            text.supportRichText = true;
            text.raycastTarget = false;
            text.lineSpacing = 1.1f;
            var result = go.AddComponent<ObjectFeedbackLabel>();
            result.viewer = camera;
            result.label = text;
            go.SetActive(false);
            return result;
        }

        public void Show(string message)
        {
            int split = message.IndexOf('\n');
            label.text =
                split < 0
                    ? message
                    : message.Substring(0, split) + "\n<size=22>" + message.Substring(split + 1) + "</size>";
            // One line of the message's own size, and a smaller line for each one after it.
            int smaller = 0;
            foreach (char c in message)
                if (c == '\n')
                    smaller++;
            GetComponent<RectTransform>().sizeDelta = new Vector2(
                Mathf.Clamp(label.preferredWidth + 36, 220, 400),
                76 + 28 * smaller
            );
            until = Time.realtimeSinceStartupAsDouble + 2.5;
            gameObject.SetActive(true);
            FaceCamera();
        }

        void FaceCamera()
        {
            if (!viewer)
                viewer = Camera.main;
            if (viewer)
                transform.rotation = viewer.transform.rotation;
        }

        void LateUpdate()
        {
            if (Time.realtimeSinceStartupAsDouble >= until)
            {
                gameObject.SetActive(false);
                return;
            }
            FaceCamera();
        }
    }
}
