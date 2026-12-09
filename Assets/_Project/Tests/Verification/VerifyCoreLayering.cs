using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ArHunt;
using ArHunt.Core;
using UnityEditor;
using UnityEngine;

/// <summary>
/// The rules name nothing that is only shown or heard: no type of the Core assembly holds, takes, returns or uses in
/// a method a Unity asset or scene object (model, sound, texture, material, component). What a definition is shown
/// with belongs to the engine's asset types, and every definition asset of the games is one of those.
/// </summary>
public static class VerifyCoreLayering
{
    const BindingFlags Declared =
        BindingFlags.Public
        | BindingFlags.NonPublic
        | BindingFlags.Instance
        | BindingFlags.Static
        | BindingFlags.DeclaredOnly;

    public static object Core()
    {
        var checks = new List<string>();
        void Check(bool ok, string label)
        {
            if (!ok)
                throw new Exception(label);
            checks.Add(label);
        }
        Check(
            Presentation(typeof(GameObject))
                && Presentation(typeof(AudioClip))
                && Presentation(typeof(Texture2D))
                && Presentation(typeof(Material))
                && Presentation(typeof(MeshFilter))
                && !Presentation(typeof(BiomeDefinition))
                && !Presentation(typeof(Vector3))
                && Parts(typeof(Dictionary<string, GameObject[]>)).Contains(typeof(GameObject)),
            "The check tells scene and asset types from the rules' own, inside arrays and generic types too"
        );

        var core = typeof(BiomeDefinition).Assembly;
        var found = new SortedSet<string>();
        int types = 0,
            members = 0;
        foreach (var type in core.GetTypes())
        {
            types++;
            void See(Type used, string where)
            {
                members++;
                foreach (var part in Parts(used))
                    if (Presentation(part))
                        found.Add($"{type.FullName}.{where}: {part.Name}");
            }
            if (type.BaseType != null)
                See(type.BaseType, "(base)");
            foreach (var field in type.GetFields(Declared))
                See(field.FieldType, field.Name);
            foreach (var property in type.GetProperties(Declared))
                See(property.PropertyType, property.Name);
            foreach (var method in type.GetMethods(Declared).Cast<MethodBase>().Concat(type.GetConstructors(Declared)))
            {
                foreach (var parameter in method.GetParameters())
                    See(parameter.ParameterType, method.Name);
                if (method is MethodInfo returning)
                    See(returning.ReturnType, method.Name);
                var body = method.GetMethodBody();
                if (body != null)
                    foreach (var local in body.LocalVariables)
                        See(local.LocalType, method.Name);
            }
        }
        Check(core.GetName().Name == "ArHunt.Core" && types > 100 && members > 1000, "The Core assembly was read");
        Check(
            found.Count == 0,
            found.Count == 0
                ? "No Core type holds, takes, returns or uses a scene or asset type"
                : "Core names what is only shown or heard:\n" + string.Join("\n", found)
        );

        int biomes = 0,
            objects = 0;
        var plain = new List<string>();
        foreach (var guid in AssetDatabase.FindAssets("t:ScriptableObject", new[] { "Assets/_Project/Games" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var asset = AssetDatabase.LoadAssetAtPath<ScriptableObject>(path);
            if (asset is BiomeDefinition)
            {
                biomes++;
                if (!(asset is BiomeAsset))
                    plain.Add(path);
            }
            if (asset is InteractiveObjectDefinition)
            {
                objects++;
                if (!(asset is InteractiveObjectAsset))
                    plain.Add(path);
            }
        }
        Check(
            biomes > 0 && objects > 0 && plain.Count == 0,
            plain.Count == 0
                ? "Every biome and object asset of the games is the engine's asset type"
                : "Saved as the rules' bare definition, without what it is shown with:\n" + string.Join("\n", plain)
        );
        return new
        {
            passed = checks.Count,
            types,
            members,
            biomes,
            objects,
            checks,
        };
    }

    /// <summary>A Unity object that is not data: a scene object, a component or an imported asset.</summary>
    static bool Presentation(Type type) =>
        typeof(UnityEngine.Object).IsAssignableFrom(type)
        && type != typeof(UnityEngine.Object)
        && !typeof(ScriptableObject).IsAssignableFrom(type);

    /// <summary>The type and every type it is made of: an array's element, a generic type's arguments.</summary>
    static IEnumerable<Type> Parts(Type type)
    {
        if (type == null)
            yield break;
        if (type.HasElementType)
        {
            foreach (var part in Parts(type.GetElementType()))
                yield return part;
            yield break;
        }
        yield return type;
        if (type.IsGenericType)
            foreach (var argument in type.GetGenericArguments())
            foreach (var part in Parts(argument))
                yield return part;
    }
}
