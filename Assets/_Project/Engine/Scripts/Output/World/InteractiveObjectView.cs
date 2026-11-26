using System;
using System.Collections.Generic;
using ArHunt.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace ArHunt
{
    /// <summary>
    /// Draws the touchable objects: the definition's prefab or a placeholder (scare: red cylinder, lure: green sphere),
    /// a model-sized or authored touch box on the object layer, and the shared touch animations driven by the object's
    /// state (cooldown = toppled / fruit on the ground for a few seconds, depleted = grey at the original size, blocked = hidden).
    /// The dropped fruit/food is not on the object layer: tapping it does nothing, so it never reads as a second object.
    /// </summary>
    public sealed class InteractiveObjectView : MonoBehaviour
    {
        /// <summary>Brief drop display for a touch that did not lure the mole; accepted lures keep food until they end.</summary>
        sealed class Item
        {
            public GameObject Root,
                Model,
                Fruit;
            public GameObject[] Stock = Array.Empty<GameObject>();
            public Vector3[] StockPositions = Array.Empty<Vector3>();
            public Quaternion[] StockRotations = Array.Empty<Quaternion>();
            public Quaternion FoodRestRotation;
            public InteractiveObjectDefinition Definition;
            public readonly ObjectAnimationClock Clock = new ObjectAnimationClock();
            public readonly ObjectFoodVisibility Food = new ObjectFoodVisibility();
            public Vector2 Position;
            public Vector3 BaseScale,
                BasePosition;
            public Quaternion BaseRotation;
            public float FoodLanding;
            public Transform MotionTarget;
            public Quaternion TargetRotation;
            public Renderer[] Renderers;
            public bool Faded;
        }

        public static Vector3 FoodArc(
            Vector3 start,
            Vector3 end,
            float age,
            float height,
            ObjectPresentationSettings settings
        )
        {
            float t = Mathf.Clamp01(age / Mathf.Max(.01f, settings.spillSeconds));
            // Constant horizontal velocity and constant downward acceleration: one continuous parabola.
            return Vector3.Lerp(start, end, t)
                + Vector3.up
                    * (
                        4
                        * Mathf.Max(settings.spillArcMinimumHeight, height * settings.spillArcHeightRatio)
                        * t
                        * (1 - t)
                    );
        }

        // Every depleted object keeps its silhouette and uses the same neutral grey.
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        // Created lazily: a Unity object in a field initialiser runs on the loading thread and throws, which left
        // every later field (items!) null (play-mode NullReferenceException 2026-10-31).
        MaterialPropertyBlock fadeBlock;

        void SetFaded(Item item, bool faded)
        {
            if (item.Faded == faded || item.Renderers == null)
                return;
            item.Faded = faded;
            fadeBlock = fadeBlock ?? new MaterialPropertyBlock();
            foreach (var r in item.Renderers)
            {
                if (!r)
                    continue;
                if (!faded)
                {
                    r.SetPropertyBlock(null);
                    continue;
                }
                r.GetPropertyBlock(fadeBlock);
                fadeBlock.SetColor(BaseColorId, item.Definition.presentation.depletedColor);
                fadeBlock.SetTexture("_BaseMap", Texture2D.whiteTexture);
                r.SetPropertyBlock(fadeBlock);
            }
        }

        readonly List<Item> items = new List<Item>();
        Material scareMaterial,
            lureMaterial,
            fruitMaterial,
            soilMaterial,
            waterMaterial;
        Texture2D soilTexture;
        public int Count => items.Count;
        Camera feedbackCamera;
        ObjectFeedbackLabel feedbackLabel;
        int feedbackIndex = -1;

        public void SetFeedbackCamera(Camera camera) => feedbackCamera = camera;

        public void ShowFeedback(int index, string message)
        {
            if (index < 0 || index >= items.Count || !items[index].Root.activeInHierarchy)
                return;
            if (feedbackLabel && feedbackIndex != index)
            {
                Destroy(feedbackLabel.gameObject);
                feedbackLabel = null;
            }
            if (!feedbackLabel)
                feedbackLabel = ObjectFeedbackLabel.Create(
                    items[index].Root.transform,
                    items[index].Definition.height,
                    feedbackCamera
                );
            feedbackIndex = index;
            feedbackLabel.Show(message);
        }

        public void Initialize()
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            scareMaterial = new Material(lit) { name = "Object placeholder scare" };
            scareMaterial.SetColor("_BaseColor", new Color(.85f, .25f, .2f));
            lureMaterial = new Material(lit) { name = "Object placeholder lure" };
            lureMaterial.SetColor("_BaseColor", new Color(.3f, .7f, .35f));
            fruitMaterial = new Material(lit) { name = "Object fruit" };
            fruitMaterial.SetColor("_BaseColor", new Color(.95f, .6f, .2f));
            soilTexture = new Texture2D(64, 64, TextureFormat.RGB24, false)
            {
                name = "Planter soil",
                wrapMode = TextureWrapMode.Repeat,
            };
            var random = new System.Random(811);
            var pixels = new Color[64 * 64];
            for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                float grain = (float)random.NextDouble() * .08f;
                pixels[y * 64 + x] = new Color(.20f + grain, .105f + grain * .6f, .045f + grain * .3f);
            }
            soilTexture.SetPixels(pixels);
            soilTexture.Apply();
            soilMaterial = new Material(lit) { name = "Planter soil lining" };
            soilMaterial.SetTexture("_BaseMap", soilTexture);
            soilMaterial.SetFloat("_Smoothness", 0);
            waterMaterial = new Material(lit) { name = "Bait bucket water" };
            waterMaterial.SetColor("_BaseColor", new Color(.12f, .25f, .24f));
            waterMaterial.SetFloat("_Smoothness", .45f);
        }

        public void Show(InteractiveObjectLayout layout, float lift, bool visible, FloorGrid ground = null)
        {
            Clear();
            if (layout == null || !visible)
                return;
            // A separate seeded stream keeps presentation stable without changing placement or gameplay randomness.
            var orientation = new System.Random(layout.Seed ^ 0x4F726965);
            for (int i = 0; i < layout.Objects.Count; i++)
            {
                float yaw = (float)orientation.NextDouble() * 360f;
                var placement = layout.Objects[i];
                var definition = layout.DefinitionOf(i);
                if (definition == null)
                    continue;
                var root = new GameObject($"Object {i} {definition.Id}");
                root.transform.SetParent(transform, false);
                float height = lift + (ground?.SurfaceHeight(placement.Position) ?? 0);
                root.transform.localPosition = new Vector3(placement.Position.x, height, placement.Position.y);
                // Rotate the parent: local ringing/toppling animations cannot overwrite this placement direction.
                root.transform.localRotation = Quaternion.Euler(0, yaw, 0);
                root.layer = TouchInputRouter.ObjectLayer;
                root.AddComponent<InteractiveObjectHandle>().Index = i;
                GameObject model;
                if (definition.prefab)
                {
                    model = Instantiate(definition.prefab, root.transform, false);
                }
                else
                {
                    bool scare = definition.effect == InteractiveEffect.Scare;
                    model = GameObject.CreatePrimitive(scare ? PrimitiveType.Cylinder : PrimitiveType.Sphere);
                    Destroy(model.GetComponent<Collider>());
                    model.transform.SetParent(root.transform, false);
                    float h = definition.height;
                    model.transform.localScale = scare
                        ? new Vector3(h * .45f, h * .5f, h * .45f)
                        : Vector3.one * h * .8f;
                    model.transform.localPosition = new Vector3(0, scare ? h * .5f : h * .4f, 0);
                    model.GetComponent<Renderer>().sharedMaterial = scare ? scareMaterial : lureMaterial;
                }
                foreach (var t in model.GetComponentsInChildren<Transform>(true))
                    t.gameObject.layer = TouchInputRouter.ObjectLayer;
                ObjectTouchBounds.Attach(root, model, definition);
                ContactShadow.AttachModel(root, transform, model, definition.presentation, height);
                // The fruit/food is its own model (the prefab is already at its real size, pivot on the ground, lying if the
                // catalogue says so) or a placeholder sphere. It stays on the default layer so the touch raycast ignores it.
                GameObject fruit;
                if (definition.fruitPrefab)
                {
                    fruit = Instantiate(definition.fruitPrefab, root.transform, false);
                }
                else
                {
                    fruit = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Destroy(fruit.GetComponent<Collider>());
                    fruit.transform.SetParent(root.transform, false);
                    fruit.transform.localScale = Vector3.one * definition.height * .25f;
                    fruit.GetComponent<Renderer>().sharedMaterial = fruitMaterial;
                }
                fruit.transform.localScale *= definition.foodScale;
                fruit.SetActive(false);
                Transform motionTarget = null;
                if (!string.IsNullOrEmpty(definition.motionTarget))
                    foreach (var t in model.GetComponentsInChildren<Transform>(true))
                        if (t.name == definition.motionTarget)
                        {
                            motionTarget = t;
                            break;
                        }
                var item = new Item
                {
                    Root = root,
                    Model = model,
                    Fruit = fruit,
                    Definition = definition,
                    Position = placement.Position,
                    BaseScale = model.transform.localScale,
                    BasePosition = model.transform.localPosition,
                    BaseRotation = model.transform.localRotation,
                    FoodLanding = VisualFootprint.FoodLandingDistance(definition),
                    MotionTarget = motionTarget,
                    TargetRotation = motionTarget ? motionTarget.localRotation : Quaternion.identity,
                    Renderers = model.GetComponentsInChildren<Renderer>(true),
                };
                if (definition.animation == InteractiveAnimation.SpillFood)
                {
                    var containerRotation = Quaternion.Euler(0, definition.containerYaw, 0);
                    fruit.transform.localRotation = containerRotation * fruit.transform.localRotation;
                    item.FoodRestRotation = fruit.transform.localRotation;
                    if (definition.containerFillHeight > 0)
                    {
                        // An opaque inset surface occludes the submerged/packed half of the food.
                        var fill = GameObject.CreatePrimitive(
                            definition.roundContainer ? PrimitiveType.Cylinder : PrimitiveType.Cube
                        );
                        fill.name = "Container lining";
                        Destroy(fill.GetComponent<Collider>());
                        fill.transform.SetParent(root.transform, false);
                        // Soil fills the box down to its base, hiding roots through the wooden slat gaps.
                        float thickness = definition.roundContainer
                            ? .012f
                            : Mathf.Max(.012f, definition.containerFillHeight - .015f);
                        fill.transform.localPosition = new Vector3(
                            0,
                            definition.containerFillHeight - thickness * .5f,
                            0
                        );
                        fill.transform.localScale = new Vector3(
                            definition.containerInteriorSize.x,
                            definition.roundContainer ? thickness * .5f : thickness,
                            definition.containerInteriorSize.y
                        );
                        fill.transform.localRotation = containerRotation;
                        fill.GetComponent<Renderer>().sharedMaterial = definition.roundContainer
                            ? waterMaterial
                            : soilMaterial;
                        fill.transform.SetParent(model.transform, true);
                    }
                    int count =
                        definition.usesPerRound > 0
                            ? Mathf.Min(
                                definition.usesPerRound,
                                Mathf.Max(1, definition.presentation.maximumVisibleStock)
                            )
                            : Mathf.Max(1, definition.presentation.maximumVisibleStock);
                    item.Stock = new GameObject[count];
                    item.StockPositions = new Vector3[count];
                    item.StockRotations = new Quaternion[count];
                    for (int stock = 0; stock < count; stock++)
                    {
                        var position =
                            containerRotation
                            * (
                                Vector3.up * definition.stockBaseHeight
                                + definition.stockSpacing * (stock - (count - 1) * .5f)
                            );
                        if (definition.stockPositions != null && stock < definition.stockPositions.Length)
                            position = definition.stockPositions[stock];
                        var rotation =
                            definition.stockEulerAngles != null && stock < definition.stockEulerAngles.Length
                                ? Quaternion.Euler(definition.stockEulerAngles[stock]) * item.FoodRestRotation
                                : item.FoodRestRotation;
                        item.StockPositions[stock] = position;
                        item.StockRotations[stock] = rotation;
                        var food = Instantiate(fruit, root.transform, false);
                        food.name = "Food in container " + (stock + 1);
                        food.transform.localPosition = position;
                        food.transform.localRotation = rotation;
                        food.transform.SetParent(model.transform, true);
                        food.SetActive(true);
                        item.Stock[stock] = food;
                    }
                }
                items.Add(item);
            }
        }

        /// <summary>
        /// Applies state and animation. Call every frame with the states of the same layout and the gameplay delta
        /// (0 while paused): the animation clock is the view's own, restarted by each new use, so it never depends on
        /// which engine clock the touch was stamped with. Inactive objects (filter) are hidden, collider included.
        /// </summary>
        public void Present(
            IReadOnlyList<InteractiveObjectState> states,
            float deltaSeconds,
            Func<int, bool> active = null,
            Vector2? lureSource = null
        )
        {
            for (int i = 0; i < items.Count && i < states.Count; i++)
            {
                var item = items[i];
                var state = states[i];
                var model = item.Model.transform;
                bool blocked = state.Status == InteractiveObjectStatus.Blocked,
                    depleted = state.Status == InteractiveObjectStatus.Depleted;
                bool visible = !blocked && (active == null || active(i));
                item.Root.SetActive(visible);
                if (!visible)
                    continue;
                float age = item.Clock.Update(state.Uses, deltaSeconds);
                bool resting = state.Status == InteractiveObjectStatus.Ready;
                model.localScale = item.BaseScale;
                model.localPosition = item.BasePosition;
                model.localRotation = item.BaseRotation;
                for (int stock = 0; stock < item.Stock.Length; stock++)
                {
                    int consumed =
                        item.Definition.usesPerRound > 0
                            ? Mathf.Max(0, item.Stock.Length - state.UsesLeft)
                            : state.Uses % item.Stock.Length;
                    item.Stock[stock].SetActive(stock >= consumed);
                }
                if (item.MotionTarget)
                    item.MotionTarget.localRotation = item.TargetRotation;
                SetFaded(item, depleted);
                var settings = item.Definition.presentation;
                switch (item.Definition.animation)
                {
                    case InteractiveAnimation.Ring:
                        // Damped swing around the top of the bell; always returns upright, even on its final use.
                        float ring =
                            state.Uses > 0 && age < settings.ringSeconds
                                ? ObjectPresentationSettings.Swing(
                                    age,
                                    settings.ringSeconds,
                                    settings.ringSpeed,
                                    settings.ringAngle,
                                    settings.swingDamping
                                )
                                : 0;
                        if (item.MotionTarget)
                        {
                            // Swing the hanging bell bone, not the wooden frame and its feet.
                            var axis = item.MotionTarget.parent.InverseTransformDirection(
                                model.TransformDirection(Vector3.forward)
                            );
                            item.MotionTarget.localRotation = Quaternion.AngleAxis(ring, axis) * item.TargetRotation;
                            break;
                        }
                        var rotation = Quaternion.Euler(0, 0, ring);
                        var pivot = Vector3.up * item.Definition.height;
                        model.localRotation = rotation * item.BaseRotation;
                        model.localPosition = item.BasePosition + pivot - rotation * pivot;
                        break;
                    case InteractiveAnimation.Wobble:
                        // Grounded props rock briefly and settle; they neither jump nor remain knocked over.
                        float wobble =
                            state.Uses > 0 && age < settings.wobbleSeconds
                                ? ObjectPresentationSettings.Swing(
                                    age,
                                    settings.wobbleSeconds,
                                    settings.wobbleSpeed,
                                    settings.wobbleAngle,
                                    settings.swingDamping
                                )
                                : 0;
                        model.localRotation = Quaternion.Euler(0, 0, wobble) * item.BaseRotation;
                        break;
                    case InteractiveAnimation.Topple:
                        // Falls over in 0.3 s and stays down while cooling; stands up again when ready.
                        float tilt = resting
                            ? 0
                            : Mathf.SmoothStep(
                                0,
                                settings.toppleAngle,
                                Mathf.Clamp01(age / Mathf.Max(.01f, settings.toppleSeconds))
                            );
                        model.localRotation = Quaternion.Euler(0, 0, tilt) * item.BaseRotation;
                        break;
                    case InteractiveAnimation.Jump:
                        // A real model's pivot is on the ground (0); the placeholder primitives are centred at mid-height.
                        float hop = state.Uses > 0 ? settings.JumpHeight(age, item.Definition.height) : 0;
                        float crouch = state.Uses > 0 ? settings.Crouch(age) : 0;
                        model.localScale = Vector3.Scale(item.BaseScale, Vector3.one + settings.crouchScale * crouch);
                        model.localPosition = item.BasePosition + Vector3.up * hop;
                        break;
                    case InteractiveAnimation.DropFruit:
                    case InteractiveAnimation.SpillFood:
                        // Keep food through travel and dwelling, independent of the object's cooldown or remaining uses.
                        float shake =
                            state.Uses > 0
                                ? ObjectPresentationSettings.Swing(
                                    age,
                                    settings.shakeSeconds,
                                    settings.shakeSpeed,
                                    settings.shakeAngle,
                                    1
                                )
                                : 0;
                        model.localRotation = Quaternion.Euler(0, 0, shake) * item.BaseRotation;
                        bool luring =
                            lureSource.HasValue && (lureSource.Value - item.Position).sqrMagnitude < .00000001f;
                        bool shown = item.Food.Update(state.Uses, age, luring, settings.foodVisibleSeconds);
                        item.Fruit.SetActive(shown);
                        if (shown)
                        {
                            float ground = item.Definition.fruitPrefab
                                ? 0
                                : item.Definition.height * .125f * item.Definition.foodScale;
                            float landing = item.FoodLanding;
                            bool spill = item.Definition.animation == InteractiveAnimation.SpillFood;
                            if (spill && item.Stock.Length > 0)
                            {
                                int launched = Mathf.Clamp(
                                    item.Stock.Length - state.UsesLeft - 1,
                                    0,
                                    item.Stock.Length - 1
                                );
                                if (item.Definition.usesPerRound == 0)
                                    launched = (state.Uses - 1) % item.Stock.Length;
                                item.Fruit.transform.localPosition = FoodArc(
                                    item.StockPositions[launched],
                                    new Vector3(landing, ground, 0),
                                    age,
                                    item.Definition.height,
                                    settings
                                );
                                item.Fruit.transform.localRotation = Quaternion.Slerp(
                                    item.StockRotations[launched],
                                    item.FoodRestRotation,
                                    Mathf.SmoothStep(0, 1, Mathf.Clamp01(age / Mathf.Max(.01f, settings.spillSeconds)))
                                );
                            }
                            else
                            {
                                float fall = Mathf.Clamp01(age / Mathf.Max(.01f, settings.dropSeconds));
                                item.Fruit.transform.localPosition = new Vector3(
                                    Mathf.Lerp(landing * settings.dropStartDistanceRatio, landing, fall),
                                    Mathf.Lerp(
                                        item.Definition.height * settings.dropStartHeightRatio,
                                        ground,
                                        fall * fall
                                    ),
                                    0
                                );
                            }
                        }
                        break;
                }
            }
        }

        /// <summary>New round: every animation starts over (states were reset, so Uses is 0 again).</summary>
        public void ResetClocks()
        {
            if (feedbackLabel)
                feedbackLabel.gameObject.SetActive(false);
            foreach (var item in items)
            {
                item.Clock.Reset();
                item.Food.Reset();
            }
        }

        public void Clear()
        {
            if (feedbackLabel)
                Destroy(feedbackLabel.gameObject);
            feedbackLabel = null;
            feedbackIndex = -1;
            foreach (var item in items)
                if (item.Root)
                    Destroy(item.Root);
            items.Clear();
        }

        void OnDestroy()
        {
            Clear();
            foreach (var m in new[] { scareMaterial, lureMaterial, fruitMaterial })
                if (m)
                    Destroy(m);
            if (soilMaterial)
                Destroy(soilMaterial);
            if (waterMaterial)
                Destroy(waterMaterial);
            if (soilTexture)
                Destroy(soilTexture);
        }
    }
}
