using System;
using System.Collections.Generic;
using MoleHunt.Prototype.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace MoleHunt.Prototype
{
    /// <summary>
    /// Draws the touchable objects: the definition's prefab or a placeholder (scare: red cylinder, lure: green sphere),
    /// a generous sphere collider on the object layer, and the four shared touch animations driven by the object's
    /// state (cooldown = toppled / fruit on the ground for a few seconds, depleted = grey at the original size, blocked = hidden).
    /// The dropped fruit/food is not on the object layer: tapping it does nothing, so it never reads as a second object.
    /// </summary>
    public sealed class InteractiveObjectView : MonoBehaviour
    {
        /// <summary>Brief drop display for a touch that did not lure the mole; accepted lures keep food until they end.</summary>
        public const float FoodVisibleSeconds = 3f;
        sealed class Item { public GameObject Root, Model, Fruit; public InteractiveObjectDefinition Definition; public readonly ObjectAnimationClock Clock = new ObjectAnimationClock(); public readonly ObjectFoodVisibility Food = new ObjectFoodVisibility(); public Vector2 Position; public Vector3 BaseScale, BasePosition; public Quaternion BaseRotation; public Renderer[] Renderers; public bool Faded; }
        // Every depleted object keeps its silhouette and uses the same neutral grey.
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly Color FadedColor = new Color(.5f, .5f, .5f, 1);
        // Created lazily: a Unity object in a field initialiser runs on the loading thread and throws, which left
        // every later field (items!) null (play-mode NullReferenceException 2026-10-31).
        MaterialPropertyBlock fadeBlock;
        void SetFaded(Item item, bool faded)
        {
            if (item.Faded == faded || item.Renderers == null) return;
            item.Faded = faded;
            fadeBlock = fadeBlock ?? new MaterialPropertyBlock();
            foreach (var r in item.Renderers)
            {
                if (!r) continue;
                if (!faded) { r.SetPropertyBlock(null); continue; }
                r.GetPropertyBlock(fadeBlock); fadeBlock.SetColor(BaseColorId, FadedColor); fadeBlock.SetTexture("_BaseMap", Texture2D.whiteTexture); r.SetPropertyBlock(fadeBlock);
            }
        }
        readonly List<Item> items = new List<Item>();
        Material scareMaterial, lureMaterial, fruitMaterial;
        public int Count => items.Count;
        Camera feedbackCamera;
        ObjectFeedbackLabel feedbackLabel;
        int feedbackIndex = -1;
        public void SetFeedbackCamera(Camera camera) => feedbackCamera = camera;
        public void ShowFeedback(int index, string message)
        {
            if (index < 0 || index >= items.Count || !items[index].Root.activeInHierarchy) return;
            if (feedbackLabel && feedbackIndex != index) { Destroy(feedbackLabel.gameObject); feedbackLabel = null; }
            if (!feedbackLabel) feedbackLabel = ObjectFeedbackLabel.Create(items[index].Root.transform, items[index].Definition.height, feedbackCamera);
            feedbackIndex = index; feedbackLabel.Show(message);
        }

        public void Initialize()
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            scareMaterial = new Material(lit) { name = "Object placeholder scare" }; scareMaterial.SetColor("_BaseColor", new Color(.85f, .25f, .2f));
            lureMaterial = new Material(lit) { name = "Object placeholder lure" }; lureMaterial.SetColor("_BaseColor", new Color(.3f, .7f, .35f));
            fruitMaterial = new Material(lit) { name = "Object fruit" }; fruitMaterial.SetColor("_BaseColor", new Color(.95f, .6f, .2f));
        }

        public void Show(InteractiveObjectLayout layout, float lift, bool visible)
        {
            Clear();
            if (layout == null || !visible) return;
            // A separate seeded stream keeps presentation stable without changing placement or gameplay randomness.
            var orientation = new System.Random(layout.Seed ^ 0x4F726965);
            for (int i = 0; i < layout.Objects.Count; i++)
            {
                float yaw = (float)orientation.NextDouble() * 360f;
                var placement = layout.Objects[i]; var definition = layout.DefinitionOf(i); if (definition == null) continue;
                var root = new GameObject($"Object {i} {definition.Id}");
                root.transform.SetParent(transform, false);
                root.transform.localPosition = new Vector3(placement.Position.x, lift, placement.Position.y);
                // Rotate the parent: local ringing/toppling animations cannot overwrite this placement direction.
                root.transform.localRotation = Quaternion.Euler(0, yaw, 0);
                ContactShadow.Attach(root, transform, Mathf.Clamp(definition.height * .8f, .08f, .35f), lift);
                root.layer = TouchInputRouter.ObjectLayer;
                root.AddComponent<InteractiveObjectHandle>().Index = i;
                GameObject model;
                if (definition.prefab) { model = Instantiate(definition.prefab, root.transform, false); }
                else
                {
                    bool scare = definition.effect == InteractiveEffect.Scare;
                    model = GameObject.CreatePrimitive(scare ? PrimitiveType.Cylinder : PrimitiveType.Sphere);
                    Destroy(model.GetComponent<Collider>());
                    model.transform.SetParent(root.transform, false);
                    float h = definition.height;
                    model.transform.localScale = scare ? new Vector3(h * .45f, h * .5f, h * .45f) : Vector3.one * h * .8f;
                    model.transform.localPosition = new Vector3(0, scare ? h * .5f : h * .4f, 0);
                    model.GetComponent<Renderer>().sharedMaterial = scare ? scareMaterial : lureMaterial;
                }
                foreach (var t in model.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = TouchInputRouter.ObjectLayer;
                // Generous collider: 1.5× the model so a thumb hits it on a phone.
                var collider = root.AddComponent<SphereCollider>();
                collider.center = new Vector3(0, definition.height * .5f, 0); collider.radius = definition.height * .75f;
                // The fruit/food is its own model (the prefab is already at its real size, pivot on the ground, lying if the
                // catalogue says so) or a placeholder sphere. It stays on the default layer so the touch raycast ignores it.
                GameObject fruit;
                if (definition.fruitPrefab) { fruit = Instantiate(definition.fruitPrefab, root.transform, false); }
                else
                {
                    fruit = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Destroy(fruit.GetComponent<Collider>());
                    fruit.transform.SetParent(root.transform, false); fruit.transform.localScale = Vector3.one * definition.height * .25f;
                    fruit.GetComponent<Renderer>().sharedMaterial = fruitMaterial;
                }
                fruit.SetActive(false);
                items.Add(new Item { Root = root, Model = model, Fruit = fruit, Definition = definition, Position = placement.Position, BaseScale = model.transform.localScale, BasePosition = model.transform.localPosition, BaseRotation = model.transform.localRotation, Renderers = model.GetComponentsInChildren<Renderer>(true) });
            }
        }

        /// <summary>
        /// Applies state and animation. Call every frame with the states of the same layout and the gameplay delta
        /// (0 while paused): the animation clock is the view's own, restarted by each new use, so it never depends on
        /// which engine clock the touch was stamped with. Inactive objects (filter) are hidden, collider included.
        /// </summary>
        public void Present(IReadOnlyList<InteractiveObjectState> states, float deltaSeconds, Func<int, bool> active = null, Vector2? lureSource = null)
        {
            for (int i = 0; i < items.Count && i < states.Count; i++)
            {
                var item = items[i]; var state = states[i]; var model = item.Model.transform;
                bool blocked = state.Status == InteractiveObjectStatus.Blocked, depleted = state.Status == InteractiveObjectStatus.Depleted;
                bool visible = !blocked && (active == null || active(i));
                item.Root.SetActive(visible);
                if (!visible) continue;
                float age = item.Clock.Update(state.Uses, deltaSeconds); bool resting = state.Status == InteractiveObjectStatus.Ready;
                model.localScale = item.BaseScale;
                SetFaded(item, depleted);
                switch (item.Definition.animation)
                {
                    case InteractiveAnimation.Ring:
                        // Damped swing around the top of the bell; always returns upright, even on its final use.
                        float ring = state.Uses > 0 && age < 1.2f ? Mathf.Sin(age * Mathf.PI * 6) * 18 * Mathf.Pow(1 - age / 1.2f, 2) : 0;
                        var rotation = Quaternion.Euler(0, 0, ring);
                        var pivot = Vector3.up * item.Definition.height;
                        model.localRotation = rotation * item.BaseRotation;
                        model.localPosition = item.BasePosition + pivot - rotation * pivot;
                        break;
                    case InteractiveAnimation.Topple:
                        // Falls over in 0.3 s and stays down while cooling; stands up again when ready.
                        float tilt = resting ? 0 : Mathf.SmoothStep(0, 80, Mathf.Clamp01(age / .3f));
                        model.localRotation = Quaternion.Euler(0, 0, tilt); break;
                    case InteractiveAnimation.Jump:
                        // A real model's pivot is on the ground (0); the placeholder primitives are centred at mid-height.
                        float hop = age < .5f ? Mathf.Sin(Mathf.Clamp01(age / .5f) * Mathf.PI) * item.Definition.height * .8f : 0;
                        float rest = item.Definition.prefab ? 0 : item.Definition.effect == InteractiveEffect.Scare ? item.Definition.height * .5f : item.Definition.height * .4f;
                        model.localPosition = new Vector3(0, rest + hop, 0); break;
                    case InteractiveAnimation.DropFruit:
                    case InteractiveAnimation.SpillFood:
                        // Keep food through travel and dwelling, independent of the object's cooldown or remaining uses.
                        float shake = age < .4f ? Mathf.Sin(age * 40) * 6 * (1 - age / .4f) : 0;
                        model.localRotation = Quaternion.Euler(0, 0, shake);
                        bool luring = lureSource.HasValue && (lureSource.Value - item.Position).sqrMagnitude < .00000001f;
                        bool shown = item.Food.Update(state.Uses, age, luring, FoodVisibleSeconds);
                        item.Fruit.SetActive(shown);
                        if (shown)
                        {
                            float fall = Mathf.Clamp01(age / .35f);
                            float ground = item.Definition.fruitPrefab ? 0 : item.Definition.height * .12f;   // a fruit model stands on its own pivot
                            item.Fruit.transform.localPosition = new Vector3(item.Definition.height * .4f, Mathf.Lerp(item.Definition.height * .9f, ground, fall * fall), item.Definition.height * .2f);
                        }
                        break;
                }
            }
        }

        /// <summary>New round: every animation starts over (states were reset, so Uses is 0 again).</summary>
        public void ResetClocks()
        {
            if (feedbackLabel) feedbackLabel.gameObject.SetActive(false);
            foreach (var item in items) { item.Clock.Reset(); item.Food.Reset(); }
        }

        public void Clear()
        {
            if (feedbackLabel) Destroy(feedbackLabel.gameObject);
            feedbackLabel = null; feedbackIndex = -1;
            foreach (var item in items) if (item.Root) Destroy(item.Root);
            items.Clear();
        }
        void OnDestroy()
        {
            Clear();
            foreach (var m in new[] { scareMaterial, lureMaterial, fruitMaterial }) if (m) Destroy(m);
        }
    }
}
