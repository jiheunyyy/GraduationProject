using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using ArHunt;
using ArHunt.Core;
using ArHunt.Editor;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class VerifyPortrait
{
    public static object Run() =>
        VerificationScope.Run(
            () => new VerificationScope(),
            scope =>
            {
                var checks = new List<string>();
                void Check(bool ok, string label)
                {
                    if (!ok)
                        throw new Exception(label);
                    checks.Add(label);
                }
                var previous = MonsterPortrait.Instance;
                scope.Defer(() => typeof(MonsterPortrait).GetProperty("Instance").SetValue(null, previous));
                var prefab = scope.Own(GameObject.CreatePrimitive(PrimitiveType.Cube));
                prefab.transform.localScale = new Vector3(2, 3, 4);
                var anchor = new GameObject("Face");
                anchor.transform.SetParent(prefab.transform, false);
                anchor.transform.localPosition = Vector3.up;
                var owner = scope.Own(new GameObject("Portrait verification"));
                var portrait = owner.AddComponent<MonsterPortrait>();
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;

                var framing = new MonsterPortraitSettings
                {
                    customFraming = true,
                    anchorPath = "Face",
                    localOffset = new Vector3(.1f, .2f, 0),
                    halfHeight = .25f,
                    distance = 6,
                    cameraEuler = new Vector3(10, 150, 0),
                };
                portrait.Initialize(prefab, framing);
                portrait.Use();
                var model = (Transform)typeof(MonsterPortrait).GetField("model", flags).GetValue(portrait);
                var camera = (Camera)typeof(MonsterPortrait).GetField("portraitCamera", flags).GetValue(portrait);
                void Tick() => typeof(MonsterPortrait).GetMethod("LateUpdate", flags).Invoke(portrait, null);
                Tick();
                Check(model.localScale == prefab.transform.localScale, "Original nonuniform scale preserved");
                var point = model.Find("Face").TransformPoint(framing.localOffset);
                Check(
                    Vector3.Distance(camera.WorldToViewportPoint(point), new Vector3(.5f, .5f, 6)) < .002f,
                    "Face anchor and offset centred at authored distance"
                );
                Check(
                    camera.orthographicSize == .25f && portrait.DisplaySpread == 1,
                    "Face framing uses authored size without UI enlargement"
                );
                Check(
                    Quaternion.Angle(camera.transform.rotation, Quaternion.Euler(framing.cameraEuler)) < .01f,
                    "Authored camera angle applied"
                );
                model.Find("Face").localPosition += Vector3.up;
                Tick();
                point = model.Find("Face").TransformPoint(framing.localOffset);
                Check(Mathf.Abs(camera.WorldToViewportPoint(point).y - .5f) < .001f, "Moving head anchor tracked");
                framing.halfHeight = 99;
                Tick();
                Check(camera.orthographicSize == .25f, "Portrait snapshots settings");
                portrait.Calm = true;
                portrait.Still = true;
                Tick();
                Check(model.localScale == prefab.transform.localScale, "Frozen portrait keeps original scale");
                bool bad = false;
                try
                {
                    new MonsterPortraitSettings { customFraming = true, anchorPath = "Missing" }.Validate(prefab);
                }
                catch (ArgumentException)
                {
                    bad = true;
                }
                Check(bad, "Invalid face anchor rejected");
                return new { passed = checks.Count, checks };
            }
        );
}
